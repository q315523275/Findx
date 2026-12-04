using System.Security.Claims;
using Findx.Data;
using Findx.DependencyInjection;
using Findx.Events;
using Findx.Extensions;
using Findx.Imaging;
using Findx.Module.EleAdminPlus.Shared.Const;
using Findx.Module.EleAdminPlus.Shared.Dtos.File;
using Findx.Module.EleAdminPlus.Shared.Events;
using Findx.Module.EleAdminPlus.Shared.Models;
using Findx.Module.EleAdminPlus.Shared.Options;
using Findx.Module.EleAdminPlus.Shared.ServiceDefaults;
using Findx.NewId;
using Findx.Setting;
using Findx.Storage;
using Findx.Utilities;

namespace Findx.Module.EleAdminPlus.ServiceDefaults;

/// <summary>
///     文件上传：体积校验、图片缩放压缩（更大则回退原图）、落库、结果组装
///     <para>与 HTTP 解耦：入参是流与元数据，表单解析、Base64 解码在控制器完成</para>
/// </summary>
public class FileUploadService : IFileUploadService, IScopeDependency
{
    private readonly IKeyGenerator<long> _keyGenerator;
    private readonly IRepository<SysFileInfo, long> _repo;
    private readonly IFileStore _fileStore;
    private readonly IEventBus _eventBus;
    private readonly IImageProcessor _imageProcessor;
    private readonly ImageOptions _imageOptions;
    private readonly FileUrlBuilder _urlBuilder;
    private readonly int _uploadMaxSizeMb;
    private readonly long _uploadMaxSizeBytes;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="keyGenerator"></param>
    /// <param name="repo"></param>
    /// <param name="fileStore"></param>
    /// <param name="eventBus"></param>
    /// <param name="imageProcessor"></param>
    /// <param name="urlBuilder"></param>
    /// <param name="settingProvider"></param>
    public FileUploadService(IKeyGenerator<long> keyGenerator, IRepository<SysFileInfo, long> repo, IFileStore fileStore, IEventBus eventBus
        , IImageProcessor imageProcessor, FileUrlBuilder urlBuilder, ISettingProvider settingProvider)
    {
        _keyGenerator = keyGenerator;
        _repo = repo;
        _fileStore = fileStore;
        _eventBus = eventBus;
        _imageProcessor = imageProcessor;
        _urlBuilder = urlBuilder;
        _imageOptions = settingProvider.GetObject<ImageOptions>("Findx:Storage:Image");

        //  上传体积上限按配置（MB），默认 50MB；模块层同步放宽 multipart / Kestrel 请求体上限
        _uploadMaxSizeMb = settingProvider.GetValue<int?>(FileStorageConst.UploadMaxSizeMbConfigKey) ?? FileStorageConst.DefaultUploadMaxSizeMb;
        if (_uploadMaxSizeMb <= 0)
            _uploadMaxSizeMb = FileStorageConst.DefaultUploadMaxSizeMb;
        _uploadMaxSizeBytes = _uploadMaxSizeMb * 1024L * 1024L;
    }

    /// <summary>
    ///     上传并落库
    /// </summary>
    /// <param name="source">内容流</param>
    /// <param name="size">已知字节数（-1 表示未知，跳过上限校验）</param>
    /// <param name="fileName">原始文件名</param>
    /// <param name="extension">扩展名（含点，允许为空）</param>
    /// <param name="contentType">内容类型</param>
    /// <param name="fileType">业务文件类型</param>
    /// <param name="fileTypeId">业务文件类型 Id</param>
    /// <param name="fileTypeName">业务文件类型名称</param>
    /// <param name="user">当前用户身份</param>
    /// <param name="requestScheme">当前请求协议</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<CommonResult> UploadAsync(Stream source, long size, string fileName, string extension, string contentType, int fileType
        , long? fileTypeId, string fileTypeName, ClaimsPrincipal user, string requestScheme, CancellationToken cancellationToken = default)
    {
        if (source == null)
            return CommonResult.Fail("4401", "请选择文件!");

        if (size > _uploadMaxSizeBytes)
            return CommonResult.Fail("4401", $"选择的文件已超过{_uploadMaxSizeMb}M限制!");

        //  组装写入参数（存储键由 IFileStore 统一生成，调用方不参与路径拼接）
        var id = _keyGenerator.Create();
        var options = new FilePutOptions { Group = FileStorageConst.UploadGroup, Extension = extension, PublicName = fileName, ContentType = contentType };

        var stored = await PutContentAsync(source, options, cancellationToken);
        if (!stored.IsSuccess)
            return CommonResult.Fail("storage.put.error", $"文件保存失败：{stored.Error}");

        var result = await SaveRecordAsync(id, stored, fileName, contentType, extension, fileType, fileTypeId, fileTypeName, user, requestScheme, cancellationToken);
        return CommonResult.Success(result);
    }

    /// <summary>
    ///     落库并组装对外结果
    /// </summary>
    private async Task<FileUploadResult> SaveRecordAsync(long id, StoredFile stored, string name, string contentType, string extension, int fileType
        , long? fileTypeId, string fileTypeName, ClaimsPrincipal user, string requestScheme, CancellationToken cancellationToken)
    {
        var model = new SysFileInfo
        {
            Id = id,
            Name = name,
            Size = stored.Size,
            Length = stored.Size / 1024,
            Path = stored.Key,
            ContentType = contentType,
            Extension = extension,
            FileType = fileType,
            FileTypeId = fileTypeId,
            FileTypeName = fileTypeName
        };

        model.CheckCreationAudited<SysFileInfo, long>(user);
        model.CheckOrg<SysFileInfo, long>(user);

        await _repo.InsertAsync(model, cancellationToken);
        await _eventBus.PublishAsync(new FileUploadedEvent(model, _urlBuilder.Endpoint("preview", model.Path, requestScheme)), cancellationToken);

        return new FileUploadResult
        {
            FileId = model.Id,
            Id = model.Id,
            Name = model.Name,
            FileName = model.Name,
            Path = model.Path,
            Size = model.Size,
            Url = _urlBuilder.Endpoint("preview", model.Path, requestScheme),
            DownloadUrl = _urlBuilder.Record(model.Id, true, requestScheme),
            Thumbnail = FileUtility.IsImage(extension) ? _urlBuilder.Endpoint("thumbnail", model.Path, requestScheme) : null
        };
    }

    /// <summary>
    ///     预处理内容并写入存储（图片按配置缩放/压缩，结果更大则回退原图）
    /// </summary>
    private async Task<StoredFile> PutContentAsync(Stream source, FilePutOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var extension = options.Extension ?? string.Empty;
            var needProcessImage = _imageOptions != null && (_imageOptions.Compress || _imageOptions.ScaleSize);
            if (!FileUtility.IsImage(extension) || !needProcessImage)
                return await _fileStore.PutAsync(source, options, cancellationToken);

            //  先落一份原始字节：处理结果比原图还大时（噪声/已高度压缩的图很常见）回退原图，避免"压缩"反而把文件撑大
            using var sourceHandle = Pool.MemoryStream.Get(out var original);
            await source.CopyToAsync(original, cancellationToken);
            original.Position = 0;

            using var outputHandle = Pool.MemoryStream.Get(out var ms);

            //  尺寸缩放
            if (_imageOptions.ScaleSize)
            {
                await using var resized = await _imageProcessor.ResizeAsync(original, new ImageResizeDto(_imageOptions.ScaleMaxWidth, 0, _imageOptions.ResizeMode), cancellationToken);
                await resized.CopyToAsync(ms, cancellationToken);
                ms.Position = 0;
                original.Position = 0;
            }

            //  质量压缩
            if (_imageOptions.Compress)
            {
                await using var compressed = await _imageProcessor.CompressAsync(ms.Length > 0 ? ms : original, _imageOptions.CompressQuality, cancellationToken);
                ms.Position = 0;
                ms.SetLength(0);
                await compressed.CopyToAsync(ms, cancellationToken);
                ms.Position = 0;
            }

            var chosen = ms.Length > 0 && ms.Length < original.Length ? ms : original;
            chosen.Position = 0;
            return await _fileStore.PutAsync(chosen, options, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            //  图片解码失败等异常统一收敛为写入失败，由业务回错误码，不再冒泡成 500
            return new StoredFile { Error = ex.Message, Extension = options?.Extension, PublicName = options?.PublicName };
        }
    }
}
