# Findx.Extensions.Storage.Minio

MinIO 对象存储驱动：实现 `IFileStoreDriver`，与 `IFileStore` 门面配合，按 key 读写字节并返回 ETag 与长度，换存储后端只改配置键。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Extensions.Storage.Minio
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 MinioStorageModule
```

```json
{
  "Findx": {
    "Storage": {
      "Default": "Minio",
      "Minio": {
        "Endpoint": "minio.example.com:9000",
        "AccessKey": "",
        "SecretKey": "",
        "Bucket": "findx",
        "UseSsl": true,
        "AutoCreateBucket": true,
        "PresignExpirySeconds": 300,
        "RedirectPreview": false
      }
    }
  }
}
```

```csharp
public class FileService(IFileStore fileStore)
{
    public Task<StoredFile> UploadAsync(Stream stream, string ext)
        => fileStore.PutAsync(stream, new FilePutOptions { Group = "avatar", Extension = ext });
}
```

## 主要能力

- `IFileStoreDriver` 的 MinIO 实现，键格式与本地驱动一致，切换后端业务零改动
- 启动时按 `AutoCreateBucket` 检查 / 创建桶，失败只告警不阻断启动
- 预签名流式读取、`Range` 区间读取、匿名预览可配置 302 直连
- 不可定位流先落临时文件再上传，成功失败均清理

> 现状：MinIO 驱动目前完成接口级与编译级验证，上线前请在测试桶做一次上传 / 读取 / 区间读取 / 枚举连通性验证。

## 文档

- 开发与迁移指南：https://github.com/q315523275/Findx/blob/main/docs/Findx.Storage.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
