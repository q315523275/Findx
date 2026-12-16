# Findx.ImageSharp

ImageSharp 图片处理组件：尺寸调整、裁剪、压缩、灰度化、二值化、旋转、翻转、图片合并、绘制文本、水印与验证码生成。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：SixLabors.ImageSharp 3.1.12、ImageSharp.Drawing 2.1.7、Fonts 2.1.3
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.ImageSharp
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 ImageSharpModule
```

```csharp
public class ImageService(IImageProcessor processor)
{
    public Task<byte[]> ResizeAsync(byte[] source)
        => processor.ResizeAsync(source, new ImageResizeDto(800, 0, ImageResizeMode.Max));

    public async Task<byte[]> CompressAsync(Stream source)
    {
        await using var result = await processor.CompressAsync(source, 80);
        return result.ToArray();
    }
}
```

## 主要能力

- `IImageProcessor` 11 组能力（`byte[]` / `Stream` 双重重载），`IVerifyCoder` 验证码，`IFontFamilyProvider` 字体
- 支持 jpg / png / gif / bmp / tiff / webp；压缩仅支持 jpeg / png / webp
- 水印九宫格定位、文字遮罩底衬、自动换行

> `ResizeAsync` 必须显式传 `ImageResizeMode`；返回的 `Stream` 来自内存池，务必 `await using` 释放。

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.ImageSharp.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
