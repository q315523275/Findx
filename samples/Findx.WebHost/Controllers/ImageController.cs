using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Findx.AspNetCore.Mvc;
using Findx.Imaging;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Findx.WebHost.Controllers;

/// <summary>
///     图片处理
/// </summary>
[Route("api/image")]
[Description("图片处理"), Tags("图片处理")]
public class ImageController : ApiControllerBase
{
    private readonly IImageProcessor _processor;
    private readonly IApplicationContext _app;

    /// <summary>
    /// Ctor
    /// </summary>
    /// <param name="processor"></param>
    /// <param name="app"></param>
    public ImageController(IImageProcessor processor, IApplicationContext app)
    {
        _processor = processor;
        _app = app;
    }

    private static FileContentResult ImageResult(byte[] imageByte)
    {
        // 处理结果的实际格式可能与请求格式不同（灰度/验证码等输出 PNG），按魔术字节返回正确 Content-Type
        var contentType = imageByte.Length > 3 && imageByte[0] == 0x89 && imageByte[1] == 0x50 ? "image/png"
            : imageByte.Length > 2 && imageByte[0] == 0xFF && imageByte[1] == 0xD8 ? "image/jpeg"
            : imageByte.Length > 11 && imageByte[8] == 0x57 && imageByte[9] == 0x45 ? "image/webp"
            : "application/octet-stream";
        return new FileContentResult(imageByte, contentType);
    }

    private Task<byte[]> ReadAllBytesAsync(string filePath)
    {
        // 安全警告：filePath 来自用户请求参数，MapPath 为宽松模式（绝对路径放行），
        // 生产环境必须自行校验输入（白名单目录/扩展名），否则构成任意文件读取漏洞
        return System.IO.File.ReadAllBytesAsync(_app.MapPath(filePath));
    }

    /// <summary>
    ///     缩放
    /// </summary>
    /// <param name="filePath"></param>
    /// <param name="width"></param>
    /// <param name="height"></param>
    /// <param name="mode"></param>
    /// <returns></returns>
    [HttpGet("resize")]
    [Description("图片缩放")]
    public async Task<IActionResult> ResizeAsync(string filePath, int width, int height, ImageResizeMode mode = ImageResizeMode.Crop)
    {
        var imageByte = await _processor.ResizeAsync(await ReadAllBytesAsync(filePath), new ImageResizeDto(width, height, mode));
        return ImageResult(imageByte);
    }

    /// <summary>
    ///     裁剪
    /// </summary>
    /// <param name="filePath"></param>
    /// <param name="y"></param>
    /// <param name="width"></param>
    /// <param name="height"></param>
    /// <param name="x"></param>
    /// <returns></returns>
    [HttpGet("crop")]
    [Description("图片裁剪")]
    public async Task<IActionResult> CropAsync(string filePath, int x, int y, int width, int height)
    {
        var imageByte = await _processor.CropAsync(await ReadAllBytesAsync(filePath), new ImageCropDto(x, y, width, height));
        return ImageResult(imageByte);
    }

    /// <summary>
    ///     压缩
    /// </summary>
    /// <param name="filePath"></param>
    /// <param name="quality"></param>
    /// <returns></returns>
    [HttpGet("compress")]
    [Description("图片压缩")]
    public async Task<IActionResult> CompressAsync(string filePath, int quality = 75)
    {
        var imageByte = await _processor.CompressAsync(await ReadAllBytesAsync(filePath), quality);
        return ImageResult(imageByte);
    }

    /// <summary>
    ///     黑白
    /// </summary>
    /// <param name="filePath"></param>
    /// <returns></returns>
    [HttpGet("gray")]
    [Description("黑白处理")]
    public async Task<IActionResult> Gray(string filePath)
    {
        var imageByte = await _processor.GrayAsync(await ReadAllBytesAsync(filePath));
        return ImageResult(imageByte);
    }

    /// <summary>
    ///     二值化
    /// </summary>
    /// <param name="filePath"></param>
    /// <param name="threshold"></param>
    /// <returns></returns>
    [HttpGet("binary")]
    [Description("图片二值化")]
    public async Task<IActionResult> Binary(string filePath, int threshold = 180)
    {
        var imageByte = await _processor.BinaryAsync(await ReadAllBytesAsync(filePath), threshold);
        return ImageResult(imageByte);
    }

    /// <summary>
    ///     图片水印
    /// </summary>
    /// <param name="filePath"></param>
    /// <param name="filePath2"></param>
    /// <param name="location"></param>
    /// <param name="opacity"></param>
    /// <returns></returns>
    [HttpGet("imageWatermark")]
    [Description("图片水印")]
    public async Task<IActionResult> ImageWatermark(string filePath, string filePath2, int location = 9, float opacity = 0.6f)
    {
        var imageByte = await _processor.ImageWatermarkAsync(await ReadAllBytesAsync(filePath), await ReadAllBytesAsync(filePath2), location, opacity);
        return ImageResult(imageByte);
    }

    /// <summary>
    ///     旋转
    /// </summary>
    /// <param name="filePath"></param>
    /// <param name="degrees"></param>
    /// <returns></returns>
    [HttpGet("rotate")]
    [Description("图片旋转")]
    public async Task<IActionResult> Rotate(string filePath, float degrees)
    {
        var imageByte = await _processor.RotateAsync(await ReadAllBytesAsync(filePath), degrees);
        return ImageResult(imageByte);
    }

    /// <summary>
    ///     水平翻转
    /// </summary>
    /// <param name="filePath"></param>
    /// <param name="mode"></param>
    /// <returns></returns>
    [HttpGet("flip")]
    [Description("水平翻转")]
    public async Task<IActionResult> Flip(string filePath, ImageFlipMode mode = ImageFlipMode.Horizontal)
    {
        var imageByte = await _processor.FlipAsync(await ReadAllBytesAsync(filePath), mode);
        return ImageResult(imageByte);
    }

    /// <summary>
    ///     添加图片
    /// </summary>
    /// <param name="filePath"></param>
    /// <param name="filePath2"></param>
    /// <param name="x"></param>
    /// <param name="y"></param>
    /// <param name="mode"></param>
    /// <param name="opacity"></param>
    /// <param name="width"></param>
    /// <param name="height"></param>
    /// <returns></returns>
    [HttpGet("mergeImage")]
    [Description("图片拼接")]
    public async Task<IActionResult> MergeImageAsync(string filePath, string filePath2, int x, int y, int width, int height, ImageResizeMode mode, float opacity = 0.75f)
    {
        var imageByte = await _processor.MergeImageAsync(await ReadAllBytesAsync(filePath), await ReadAllBytesAsync(filePath2), new MergeImageDto(x, y, width, height,resizeMode: mode, opacity: opacity));
        return ImageResult(imageByte);
    }

    /// <summary>
    ///     添加文字
    /// </summary>
    /// <param name="filePath"></param>
    /// <param name="text"></param>
    /// <param name="dto"></param>
    /// <returns></returns>
    [HttpPost("pressText")]
    [Description("添加文字")]
    public async Task<IActionResult> PressText([Required] string filePath, [Required] string text, [FromBody] DrawTextDto dto)
    {
        var imageByte = await _processor.DrawTextAsync(await ReadAllBytesAsync(filePath), text, dto);
        return ImageResult(imageByte);
    }

    /// <summary>
    ///     文字水印
    /// </summary>
    /// <param name="filePath"></param>
    /// <param name="text"></param>
    /// <param name="location"></param>
    /// <param name="fontSize"></param>
    /// <param name="fontFamily"></param>
    /// <returns></returns>
    [HttpGet("letterWatermark")]
    [Description("文字水印")]
    public async Task<IActionResult> LetterWatermark(string filePath, string text, int location = 5, int fontSize = 40, string fontFamily = "PingFang SC")
    {
        var dto = new DrawTextDto { FontSize = fontSize, FontColor = "#FFFFFF", FontFamily = fontFamily };
        var imageByte = await _processor.LetterWatermarkAsync(await ReadAllBytesAsync(filePath), text, location, dto);
        return ImageResult(imageByte);
    }

    /// <summary>
    ///     图片元数据
    /// </summary>
    /// <param name="filePath">图片路径（MapPath 解析，只读图头不解码像素）</param>
    /// <param name="metadataReader"></param>
    /// <returns></returns>
    [HttpGet("metadata")]
    [Description("图片元数据")]
    public async Task<IActionResult> MetadataAsync(string filePath, [FromServices] IImageMetadataReader metadataReader)
    {
        var imageByte = await ReadAllBytesAsync(filePath);

        return Ok(await metadataReader.ReadMetadataAsync(imageByte));
    }

    /// <summary>
    ///     图片验证码
    /// </summary>
    /// <param name="verifyCoder"></param>
    /// <param name="width"></param>
    /// <param name="height"></param>
    /// <returns></returns>
    [HttpGet("verifyCode")]
    [Description("图片验证码")]
    public async Task<IActionResult> VerifyCode([FromServices] IVerifyCoder verifyCoder, int width = 150,
        int height = 50)
    {
        var code = verifyCoder.GetCode(4, VerifyCodeType.NumberAndLetter);

        var imageByte = await verifyCoder.CreateImageAsync(code, width, height);

        return ImageResult(imageByte);
    }
}