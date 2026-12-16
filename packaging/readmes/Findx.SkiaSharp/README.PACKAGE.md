# Findx.SkiaSharp

SkiaSharp 图片处理组件：基于 `SkiaSharp` 实现与 `Findx.ImageSharp` 等价的能力，业务调用仍是 `IImageProcessor` / `IVerifyCoder` 接口，切换实现零改动。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：SkiaSharp 3.119.4
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.SkiaSharp
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 SkiaSharpModule
```

用法与 `Findx.ImageSharp` 完全一致（**两个包二选一**，不要同时引用）：

```csharp
public class ImageService(IImageProcessor processor)
{
    public Task<byte[]> ResizeAsync(byte[] source)
        => processor.ResizeAsync(source, new ImageResizeDto(800, 0, ImageResizeMode.Max));
}
```

## 主要能力

- 11 组图片能力（缩放置换 / 裁剪 / 压缩 / 灰度 / 二值化 / 旋转 / 翻转 / 合并 / 文本 / 水印）与验证码
- `SkiaImageProcessor` / `SkiaVerifyCoder` 替换接口实现
- 无配置节，参数全部通过 DTO 传入
- 输出编码仅 JPEG / PNG / WEBP（按输入格式决定）

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.SkiaSharp.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
