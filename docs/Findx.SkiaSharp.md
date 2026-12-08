# Findx.SkiaSharp

SkiaSharp 组件，基于 `SkiaSharp` 实现与 `Findx.ImageSharp` **等价的图片处理能力**，对外仍然使用 `Findx.Imaging` 中的 `IImageProcessor` / `IVerifyCoder` 接口，业务代码零改动即可切换实现。包括尺寸调整、裁剪、压缩、灰度化、二值化、旋转、翻转、图片合并、绘制文本、图片水印、文字水印以及验证码生成。

> Nuget 包引用

```
Findx.SkiaSharp
```

目标框架：`net6.0` / `net8.0` / `net10.0`，底层依赖 `SkiaSharp 3.119.4`。

> 装配方式

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 SkiaSharpModule
```

`SkiaSharpModule`（`ModuleLevel.Framework`，`Order = 60`）注册三个单例：

```csharp
services.AddSingleton<ISkTypefaceProvider, SkTypefaceProvider>();
services.AddSingleton<IImageProcessor, SkiaImageProcessor>();
services.AddSingleton<IVerifyCoder, SkiaVerifyCoder>();
```

> 与 Findx.ImageSharp 二选一

两个包注册的是**同一个** `IImageProcessor` 接口。同时引用时后注册的模块生效（模块按 `Order` 排序，两者同为 60，按模块发现顺序），业务上应只启用一个，避免出现“看似切换、实际未生效”的问题。

本包**没有配置节**，所有参数通过 DTO 传入。

> 目录
>
> - [图片处理](#图片处理)
> - [图片元数据](#图片元数据)
> - [绘制文本与水印](#绘制文本与水印)
> - [字体](#字体)
> - [验证码](#验证码)
> - [资源与内存](#资源与内存)
> - [部署与性能](#部署与性能)
> - [示例体验（samples/Findx.WebHost）](#示例体验samplesfindxwebhost)

## 图片处理

`IImageProcessor` 提供 11 组能力，每组都有 `byte[]` 与 `Stream` 两个重载，共 22 个方法，方法签名与 `Findx.ImageSharp` 完全一致。

> 接口一览

| 能力 | 方法 | 附加参数（默认值） |
|---|---|---|
| 尺寸缩放 | `ResizeAsync` | `ImageResizeDto(width, height, mode)` |
| 区域裁剪 | `CropAsync` | `ImageCropDto(x, y, width, height)` |
| 压缩 | `CompressAsync` | `int quality = 75` |
| 灰度化 | `GrayAsync` | — |
| 二值化 | `BinaryAsync` | `int threshold = 180` |
| 旋转 | `RotateAsync` | `float degrees` |
| 翻转 | `FlipAsync` | `ImageFlipMode mode` |
| 图片合并 | `MergeImageAsync` | `MergeImageDto(x, y, width, height, resizeMode, opacity)` |
| 绘制文本 | `DrawTextAsync` | `DrawTextDto` |
| 图片水印 | `ImageWatermarkAsync` | `int location, float opacity` |
| 文字水印 | `LetterWatermarkAsync` | `int location, DrawTextDto` |

> 支持的图片格式

| 能力 | 支持 MIME |
|---|---|
| 缩放 / 裁剪 / 灰度 / 二值化 / 旋转 / 翻转 / 水印 / 合并 | `image/jpeg`、`image/png`、`image/gif`、`image/bmp`、`image/webp` |
| **压缩** | 仅 `image/jpeg`、`image/png`、`image/webp` |

不支持时抛 `FindxException("Unsupported", "图片格式不支持XX")`。

> 输出格式规则

SkiaSharp 只能编码 **JPEG / PNG / WEBP**：

| 输入格式 | 输出格式 |
|---|---|
| `image/jpeg` | JPEG（质量默认 75） |
| `image/png` | PNG |
| `image/webp` | WEBP（质量默认 75） |
| `image/gif`、`image/bmp` | **PNG** |

GIF 只处理**第一帧**（静态图）。**TIFF 不支持**：Skia 不带 TIFF 解码器，`Findx.ImageSharp` 支持的 TIFF 在本包中会直接抛 `FindxException`。

> 使用示例

```csharp
public class ImageService
{
    private readonly IImageProcessor _processor;

    public ImageService(IImageProcessor processor) => _processor = processor;

    public async Task<byte[]> ResizeAsync(byte[] source)
        => await _processor.ResizeAsync(source, new ImageResizeDto(800, 0, ImageResizeMode.Max));

    public async Task<byte[]> CompressAsync(Stream source)
    {
        await using var result = await _processor.CompressAsync(source, 80, CancellationToken.None);
        return result.ToArray();
    }
}
```

> 注意事项

- **`ImageResizeMode.Default`(7) 不支持**，调用 `ResizeAsync` 时必须显式传 mode，否则抛 `FindxException`。
- 宽高为 `0` 表示该维度不限制，如 `new ImageResizeDto(800, 0, ImageResizeMode.Max)` 表示宽度最大 800、高度自适应；宽高同时为 `0` 返回原图。
- **`ImageResizeMode.None` 与 `Findx.ImageSharp` 行为保持一致，等价于 `Crop`**（原实现中 `None` 映射到 ImageSharp `ResizeMode` 的默认值，即 `Crop`）。
- 原图不大于目标尺寸时，`None` / `Stretch` / `Min` / `Max` 四种模式直接返回**原始字节**，不做重编码（小图不放大，避免白烧 CPU、文件变大）。
- **裁剪越界自动收敛**：`CropAsync` 会把区域裁剪到图片边界内（与 ImageSharp 的抛错行为不同），完全落在图片外时才抛 `FindxException`。
- **PNG 忽略 `quality`**：`CompressAsync` 对 PNG 固定使用 zlib 最高压缩级别（9）；JPEG/WEBP 的 `quality` 必须在 `1-100`，否则抛 `FindxException("ParamError")`。
- 返回 `Stream` 的重载所有权转交调用方，**必须 `await using` 释放**。
- 灰度化使用颜色矩阵（`0.3R+0.59G+0.11B`，保留 Alpha），走 Skia 绘制管线；二值化在灰度结果上逐像素替换为纯黑/纯白，**输出不保留原图透明度**。
- 旋转会**扩展画布**以完整容纳旋转后的图像（与原 ImageSharp `Rotate` 行为一致）。

> 缩放模式语义

| 模式 | 行为 |
|---|---|
| `Stretch` | 拉伸到目标宽高，不保持比例 |
| `Max` | 等比缩放，完整放入目标框（可能留边） |
| `Min` | 等比缩放，填满目标框（可能超出） |
| `Crop` | 等比放大后居中裁剪到目标尺寸 |
| `Pad` | 等比缩小后居中，留**透明**边 |
| `BoxPad` | 等比缩小后居中，留**白色**底边 |
| `None` | 同 `Crop` |

## 图片元数据

新增 `IImageMetadataReader`（`Findx.Imaging`），`byte[]` 与 `Stream` 两个重载，两个实现包都注册了同一接口，切换装配方式不受影响。

> 字段

| 字段 | 类型 | 说明 |
|---|---|---|
| `Width` / `Height` | `int` | 像素尺寸，**未按 EXIF 方向旋转** |
| `Format` / `MimeType` | `string` | 格式名统一大写（`JPEG`/`PNG`/`WEBP`/`GIF`/`BMP`），MIME 与之一致 |
| `ByteLength` | `long` | 文件字节数（JSON 序列化为字符串，避免 JS 精度丢失） |
| `HasAlpha` | `bool` | **源图**是否含透明通道（按图头判断，不是解码后像素类型） |
| `BitsPerPixel` | `int` | **源图**每像素位数（JPEG 24、RGB PNG 24、RGBA PNG 32、GIF 8、BMP 按头） |
| `Frames` / `IsAnimated` | `int` / `bool` | 帧数，静态图统一为 1 |
| `Orientation` | `int` | EXIF 方向 1~8，无该信息为 1 |

> 使用示例

```csharp
public class UploadService(IImageMetadataReader metadataReader)
{
    public async Task<ImageMetadataDto> InspectAsync(Stream stream, CancellationToken ct)
        => await metadataReader.ReadMetadataAsync(stream, ct);
}
```

> 实现差异

- **SkiaSharp**：`SKCodec` 只解析图头，1080P JPEG 实测 **8µs**，与文件大小无关；
- **ImageSharp**：`Identify` 不提供通道信息，实现里完整解码一次（1080P 约 15ms），拿到的尺寸/帧数/方向口径一致；
- 两个实现都用 `ImageHeaderInspector` 解析源图头来判断透明通道与位深，因此结果逐字段一致（JPEG/GIF/BMP/PNG 已交叉核对）。

> 演示

`GET /api/image/metadata?filePath=wwwroot/demo/demo-source.jpg` 返回上述字段的 JSON，演示页顶部以标签形式展示。

## 绘制文本与水印

> DrawTextDto

| 属性 | 类型 | 默认值 | 说明 |
|---|---|---|---|
| `X` / `Y` | `int` | `0` | 文本起始坐标（左上角） |
| `LineSpacing` | `float` | `1f` | 行间距倍数 |
| `WrappingLength` | `float` | `-1f` | 自动换行宽度，`-1` 表示不换行 |
| `FontFamily` | `string` | `null` | 字体名（先查字体池） |
| `FontFamilyPath` | `string` | `null` | 字体**文件路径**（字体池未命中时的兜底） |
| `FontSize` | `int` | `12` | 字号 |
| `FontColor` | `string` | `"#000000"` | 十六进制色值，支持 `#RRGGBB` / `#AARRGGBB` |
| `FontStyle` | `FontStyle` | `Regular` | `Regular` / `Bold` / `Italic` / `BoldItalic` |
| `UseOverlay` | `bool` | `false` | 是否加遮罩底衬 |
| `OverlayColor` | `string` | `"#000000"` | 遮罩色 |
| `OverlayOpacity` | `float` | `0.7f` | 遮罩透明度 |
| `OverlayX` / `OverlayY` | `int` | `10` | 遮罩边距 |

> 换行规则

- 先按 `\n` 分段，再按 `WrappingLength` 折行；
- 有空格时**优先在空白处分行**（英文），无空白时**按字符分行**（中文）；
- 单字符宽度超过 `WrappingLength` 时允许溢出，避免死循环。

> 字体解析与样式

```
① 字体池命中 FontFamily        → 直接使用（TryGet）
② 未命中但给了 FontFamilyPath  → 从指定文件加载（可传任意中文字体）
③ 未命中且无字体文件路径       → 系统字体匹配（Family），最终兜底系统默认字体
④ ③ 命中的系统字体缺字形        → 自动匹配包含该字符的系统字体（中文字形回退）
```

- 字体对象由 `ISkTypefaceProvider` **统一缓存并持有**，调用方不要 `Dispose`。
- 字体文件不带粗体字形时，用**描边+填充**模拟粗体；不带斜体字形时用 **skew(-0.25)** 合成斜体。
- 与 Findx.ImageSharp 的差异：`Findx.ImageSharp` 走 `SystemFonts.CreateFont("Arial", ...)` 时中文会渲染为豆腐块，本包在分支 ④ 做了**中文字形自动回退**，默认字体也能正确渲染中文；显式指定 `FontFamily` / `FontFamilyPath` 时严格按指定字体渲染（与 ImageSharp 一致）。

> 水印位置

`ImageWatermarkAsync` 与 `LetterWatermarkAsync` 的 `location` 参数使用九宫格位置值：

| 值 | 位置 | 值 | 位置 |
|---|---|---|---|
| `0` | 不使用 | `5` | 中中 |
| `1` | 左上 | `6` | 中右 |
| `2` | 中上 | `7` | 下左 |
| `3` | 右上 | `8` | 下中 |
| `4` | 中左 | `9` | 下右 |

边缘留白为**图片尺寸的 1%**，大图会留出较大边距。

> 使用示例

```csharp
// 图片水印
await using var wm = watermarkStream;
await _processor.ImageWatermarkAsync(sourceStream, wm, location: 5, opacity: 0.5f, ct);

// 文字水印
var dto = new DrawTextDto
{
    FontFamilyPath = "/app/fonts/MyChineseFont.ttf",   // 中文字体文件路径
    FontSize = 28,
    FontColor = "#FFFFFF",
    WrappingLength = -1f
};
await _processor.LetterWatermarkAsync(source, "版权所有", location: 5, dto, ct);
```

> 注意事项

- 方法名是 **`LetterWatermark`**（`Letter` 拼写），不是 `TextWatermark`。
- 遮罩底衬尺寸为**文本实测宽高 + `X`/`Y` 边距 × 2 + 2px 留白**，留白用于避免字形墨迹压边。
- 图片水印的 `opacity` 会按 `[0,1]` 收敛后映射到 Alpha 通道。

## 字体

包内 `fonts/` 目录随包分发两个字体文件：

| 文件 | 格式 | 用途 |
|---|---|---|
| `Actionj.ttf` | TrueType | 手写体 |
| `Sketch-3D-1.otf` | OpenType | 3D 素描风 |

两者作为**内嵌资源**打进程序集，`SkiaVerifyCoder` 启动时通过 `GetManifestResourceNames()` 全部加载到字体池。

> 重要

**这两个字体都不包含中日韩（CJK）字形。**

| 场景 | 可用内置字体 | 说明 |
|---|---|---|
| 数字/字母验证码 | 可以 | 靠内嵌字体，与操作系统无关，Linux / Docker 零依赖 |
| 英文文字水印 | 勉强 | 仅覆盖有限拉丁字符集 |
| **中文文字水印 / 绘制文本** | **不建议依赖内置字体** | 需自备 CJK 字体（`FontFamilyPath`），或依赖系统字体 + 自动字形回退 |

> 字体访问器

```csharp
public interface ISkTypefaceProvider
{
    SKTypeface Create(string filePath);                  // 文件，按路径缓存
    SKTypeface Create(Stream stream);                    // 流，读出字节后解析
    SKTypeface Create(byte[] fontData);                  // 字节（内嵌资源用）
    bool TryGet(string fontFamily, out SKTypeface typeface);
    SKTypeface Match(string fontFamily, SKFontStyle fontStyle);          // 系统字体，带缓存
    SKTypeface MatchCharacter(string fontFamily, int codePoint);         // 字形回退，带缓存
}
```

`SKTypeface` 是原生句柄对象，由访问器长期持有；调用方只借用，**不要 Dispose**。

在启动时把中文字体灌进全局字体池，之后直接按名字使用：

```csharp
public class FontInitializer : IHostedService
{
    private readonly ISkTypefaceProvider _fonts;
    public FontInitializer(ISkTypefaceProvider fonts) => _fonts = fonts;

    public Task StartAsync(CancellationToken ct)
    {
        foreach (var file in Directory.GetFiles("/app/fonts", "*.ttf"))
            _fonts.Create(file);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}

services.AddHostedService<FontInitializer>();
```

## 验证码

`IVerifyCoder` 提供验证码生成能力，签名与 `Findx.ImageSharp` 一致。

```csharp
public interface IVerifyCoder
{
    string GetCode(int length, VerifyCodeType verifyCodeType);
    Task<byte[]> CreateImageAsync(string text, int width = 120, int height = 50, int fontSize = 32);
    Task<Stream> CreateImageStreamAsync(string text, int width = 120, int height = 50, int fontSize = 32);
}
```

> 生成机制

- `CreateImageAsync` 逐字符独立绘制，每个字符随机字体、字号（±10%）、颜色与倾斜角度（±15°），并叠加 10 条随机干扰线；
- 背景为随机浅色 + 中心径向渐变（普通集成 OCR 难以直接识别）；
- 输出固定为 **PNG**。

> 完整用法

```csharp
public class CaptchaController : ControllerBase
{
    private readonly IVerifyCoder _verifyCoder;
    private readonly ICacheFactory _cacheFactory;

    public CaptchaController(IVerifyCoder verifyCoder, ICacheFactory cacheFactory)
    {
        _verifyCoder = verifyCoder;
        _cacheFactory = cacheFactory;
    }

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] int width = 150, [FromQuery] int height = 50)
    {
        var uuid = Guid.NewGuid().ToString("N");
        var code = _verifyCoder.GetCode(4, VerifyCodeType.NumberAndLetter);

        // 输出是 PNG，别声明 image/jpeg
        var png = await _verifyCoder.CreateImageAsync(code, width, height);

        var cache = _cacheFactory.Create(CacheType.DefaultMemory);
        await cache.AddAsync($"verifyCode:{uuid}", code.ToLower(), TimeSpan.FromMinutes(5));

        return Json(new { uuid, img = "data:image/png;base64," + Convert.ToBase64String(png) });
    }

    [HttpPost("verify")]
    public async Task<IActionResult> Verify([FromQuery] string uuid, [FromQuery] string code)
    {
        var cache = _cacheFactory.Create(CacheType.DefaultMemory);
        var key = $"verifyCode:{uuid}";
        var saved = cache.Get<string>(key);

        if (saved != null && string.Equals(saved, code.ToLower(), StringComparison.OrdinalIgnoreCase))
        {
            await cache.RemoveAsync(key);   // 一次性消费
            return Json(new { success = true });
        }
        return BadRequest(new { success = false, message = "验证码错误" });
    }
}
```

> 注意事项

- `GetCode` 与 `CreateImageAsync` **无状态绑定**，验证码与会话的映射需自行维护。
- 校验务必**一次性消费**（成功后删除缓存），否则验证码可被重放。
- `CreateImageStreamAsync` 返回的流由调用方负责处置。
- `SetFontAsync(path/stream)` 可追加验证码字体，追加后与内嵌字体一起随机选用。

## 资源与内存

> 内存流池

- 图片流读入统一走 Findx 的 `Pool.MemoryStream`（底层 `RecyclableMemoryStreamManager`），避免大图反复扩张临时缓冲；
- `byte[]` 返回的所有 `Task<Stream>` 重载仍然用 `new MemoryStream(bytes, false)` 包一层（**零拷贝**）。这里刻意不塞进池：池化需要把整幅结果再抄一遍，对大图反而更贵。

> 原生对象释放约定

- `SKPaint` **不接管** `SKShader` / `SKColorFilter` 的句柄，必须单独 `Dispose`；本包已按此约定处理（灰度矩阵、验证码径向渐变）；
- 位图、`SKImage`、`SKCanvas`、`SKData`、`SKCodec` 全部在 `using` 内创建与释放，进程内不存在跨请求持有；
- `SKTypeface` 是唯一长期持有的原生对象：按文件路径、字体族、字体内容哈希三路缓存，同一字体只解析一次，调用方只借用不释放。

> 容量规划

- Skia 解码在原生堆分配，GC 看不到。实测 1080P 灰度/翻转/文字混合压测：RSS 第 1 轮涨到约 658MB，第 2 轮 866MB，第 3 轮基本不动（867MB）——是分配器高水位，不是泄漏；
- 因此容量按**峰值 RSS**估算，高并发或大图场景建议用信号量限制同时在处理的图片数量；
- 字体匹配缓存按「字体族 + 代码点」记录，只有前端传入大量生僻字符时才会持续增长，长期运行的服务可后续换成 LRU 或按族缓存。

## 部署与性能

> Linux / Docker 原生库

`SkiaSharp` 包只带 macOS / Win32 原生库，**Linux 必须额外引用原生资源包**：

```xml
<PackageReference Include="SkiaSharp.NativeAssets.Linux.NoDependencies" Version="3.119.4" />
<!-- 或带系统字体/依赖的完整版：SkiaSharp.NativeAssets.Linux -->
```

- `NoDependencies` 版本不依赖 `fontconfig`/`freetype`，体积更小，但**只能使用 `FontFamilyPath` / 内嵌字体**，系统字体匹配（含中文字形回退）不可用；
- 需要系统字体时用 `SkiaSharp.NativeAssets.Linux`，并在镜像内安装字体（如 `fontconfig` + `wqy-zenhei`）。

> 性能

- **采样按场景分开**：真正有缩放比例时才用 Mitchell 立方采样（`DefaultSampling`，质量接近 ImageSharp）；1:1 的拷贝、翻转、裁剪、水印贴合、灰度基准图改用最近邻（`CopySampling`），像素级精确且省掉对等尺寸图做三次卷积的开销。仅这一项就把 1080P 水平翻转从 46.5ms 降到 17.3ms（ImageSharp 为 39.3ms，原先 Skia 反而更慢）；
- **按目标尺寸预解码**：缩放目标明显小于原图（比例 < 0.7）时，先只读图头拿尺寸，再让 `SKCodec` 按目标 2 倍输出像素，省掉"先解全尺寸再重采样"。实测 4K→320 解码耗时 17.0ms → 7.7ms，整条链路 7.8ms；编码器不支持该缩放级别时自动回退全尺寸解码；
- **灰度单趟绘制**：`ToGray`/`ToGrayCopy` 用颜色矩阵一次绘制成副本（原先 `Copy()` 再绘制是两趟），1080P 灰度 52.8ms → 19.3ms（ImageSharp 90.2ms）；
- **二值化用指针直算**：`ToBinaryCopy` 先做不透明位图拷贝，再按 `B/G/R` 逐行算灰度写 0/255，避开 `SKColor[]` 全量往返；非 `Bgra8888`/带透明的图自动回退旧路径。1080P 二值化 67.9ms → 33.8ms（ImageSharp 125.4ms）；
- 二值化阈值按 sRGB 三通道直算，与原"先灰度矩阵再比较"在四舍五入边界上可能有个别像素差异（输出体积会小幅变化），视觉上无差别；
- **合并单趟采样**：合并图片不再"先缩放出中间位图、再 1:1 贴合"，除留边模式外直接在目标矩形上按目标尺寸采样绘制（`SkiaTransform.DrawResized`），少了张位图和一遍重采样。1080P 合并 200×84 的 logo：50.0ms → 17.1ms（ImageSharp 40.6ms）；Pad/BoxPad 仍需独立画布承载留边，保留原路径；
- **PNG 压缩降级**：`CompressAsync` 对 PNG 源原用 zlib 9，1080P 要 1444ms（ImageSharp 1513ms）；改为 zlib 6 后 **287ms**，体积 1271KB → 1491KB（+17%）；
- 剩下的开销已经到底层原生解码/编码：1080P 单次解码 5.1ms、JPEG 编码 7.7ms、位图拷贝 4.8ms、创建+擦除画布仅 0.17ms（不值得优化），合并 17ms 里约 13ms 是这两项固定成本；
- 所有 `Stream` 入参会先整体读入内存再解码（Skia 的解码器需要可回退的随机访问），大文件请关注内存占用。

> 与 Findx.ImageSharp 的差异汇总

| 项 | Findx.ImageSharp | Findx.SkiaSharp |
|---|---|---|
| TIFF | 支持 | **不支持**（Skia 无 TIFF 解码器） |
| GIF / BMP 输出 | 保持原格式 | **统一输出 PNG** |
| PNG 压缩 | `BestCompression` | zlib 6（`CompressAsync`，1080P 由 1.44s 降到 0.29s、体积约大 17%）/ 默认级别（其它操作） |
| 裁剪越界 | 抛异常 | 自动收敛到图片边界 |
| 中文默认渲染 | 豆腐块（需指定字体） | 系统字体缺字形时**自动回退** |
| Linux 原生库 | 纯托管，零依赖 | 需 `SkiaSharp.NativeAssets.Linux*` |
| 解码失败 | `InvalidImageContentException` | `FindxException("Unsupported")` |

本包同样**不提供二维码生成**功能。如需该能力需自行引入 `QRCoder` 或 `ZXing.Net`，再通过 `MergeImageAsync` 把二维码贴到目标图上。

## 示例体验（samples/Findx.WebHost）

`samples/Findx.WebHost` 已切换为本包引用，并补齐演示端点与演示页（`wwwroot/demo/index.html`），可一次看全 11 项能力：

![第 1 组：原图 / 缩放 Crop / 缩放 Max / 裁剪 / 压缩 / 灰度 / 二值化](images/Findx.SkiaSharp示例-1.png)

![第 2 组：旋转 / 水平翻转 / 图片合并 / 图片水印 / 文字水印 / 验证码 / 文字绘制](images/Findx.SkiaSharp示例-2.png)

> 演示页实拍（输入为自绘 900×600 测试图，含中文、渐变、色条与网格，便于核对插值、灰度权重与文字渲染）。
> 演示页支持 `?group=0|1` 分组显示，一张截图放 7 项，保证缩略图里的文字与细节仍可辨认。

| 端点 | 对应能力 |
|---|---|
| `GET /api/image/resize` | `ResizeAsync`（Crop / Max 等模式） |
| `GET /api/image/crop` | `CropAsync` |
| `GET /api/image/compress` | `CompressAsync` |
| `GET /api/image/gray` | `GrayAsync` |
| `GET /api/image/binary` | `BinaryAsync`（示例新增） |
| `GET /api/image/rotate` | `RotateAsync` |
| `GET /api/image/flip` | `FlipAsync` |
| `GET /api/image/mergeImage` | `MergeImageAsync` |
| `POST /api/image/pressText` | `DrawTextAsync`（请求体为 `DrawTextDto` JSON） |
| `GET /api/image/imageWatermark` | `ImageWatermarkAsync`（示例新增） |
| `GET /api/image/letterWatermark` | `LetterWatermarkAsync`（示例新增） |
| `GET /api/image/verifyCode` | `IVerifyCoder.CreateImageAsync` |
| `GET /demo/` | 演示页，逐项展示上述结果 |

示例默认开启 RabbitMQ / Consul 等外部依赖，离线演示时用启动参数关掉：

```bash
cd samples/Findx.WebHost
ASPNETCORE_ENVIRONMENT=Development dotnet run -- \
  --Findx:RabbitMQ:Enabled=false --Findx:Discovery:Enabled=false --Findx:Jobs:Enabled=false
# 浏览器打开 http://localhost:8888/demo/
```

`filePath` 按示例内容根目录解析（演示素材为 `wwwroot/demo/demo-source.jpg`）；控制器现按响应字节的魔术字节设置 `Content-Type`，避免 PNG 结果被标成 `image/jpeg` 破图。

需要对比 ImageSharp 实现时，把 `Findx.WebHost.csproj` 里的项目引用换回 `Findx.ImageSharp` 即可 —— 两者注册同一组 `IImageProcessor` / `IVerifyCoder`，只能二选一装配。
