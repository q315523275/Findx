namespace Findx.Module.EleAdminPlus.Shared.Const;

/// <summary>
///     文件存储常量
/// </summary>
public static class FileStorageConst
{
    /// <summary>
    ///     上传体积上限配置键（单位 MB）
    /// </summary>
    public const string UploadMaxSizeMbConfigKey = "Findx:Storage:Upload:MaxSizeMb";

    /// <summary>
    ///     默认上传体积上限（MB）
    /// </summary>
    public const int DefaultUploadMaxSizeMb = 50;

    /// <summary>
    ///     上传文件统一落库的存储组
    /// </summary>
    public const string UploadGroup = "storage/default";
}
