namespace Findx.Extensions.Storage.Minio;

/// <summary>
///     MinIO 存储配置（配置节 Findx:Storage:Minio）
/// </summary>
public class MinioOptions
{
    /// <summary>
    ///     服务地址，形如 minio.example.com:9000（不带协议前缀）
    /// </summary>
    public string Endpoint { get; set; }

    /// <summary>
    ///     访问密钥
    /// </summary>
    public string AccessKey { get; set; }

    /// <summary>
    ///     访问密钥密码
    /// </summary>
    public string SecretKey { get; set; }

    /// <summary>
    ///     桶名称
    /// </summary>
    public string Bucket { get; set; } = "findx";

    /// <summary>
    ///     是否使用 HTTPS
    /// </summary>
    public bool UseSsl { get; set; }

    /// <summary>
    ///     区域（可选，未配置时由服务端推断）
    /// </summary>
    public string Region { get; set; }

    /// <summary>
    ///     启动时若桶不存在则创建
    /// </summary>
    public bool AutoCreateBucket { get; set; } = true;

    /// <summary>
    ///     私有桶读取用预签名地址的有效期（秒），仅用于服务端内部取流
    /// </summary>
    public int PresignExpirySeconds { get; set; } = 300;
}
