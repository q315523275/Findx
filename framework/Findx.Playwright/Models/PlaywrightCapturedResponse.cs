using System;

namespace Findx.Playwright.Models;

/// <summary>
///     捕获到的网络响应
/// </summary>
public class PlaywrightCapturedResponse
{
    /// <summary>
    ///     请求地址
    /// </summary>
    public string Url { get; set; }

    /// <summary>
    ///     HTTP 方法（GET / POST 等）
    /// </summary>
    public string Method { get; set; }

    /// <summary>
    ///     资源类型（xhr / fetch / document 等）
    /// </summary>
    public string ResourceType { get; set; }

    /// <summary>
    ///     捕获顺序号（从 1 开始，按响应事件发生顺序递增）
    /// </summary>
    public int Sequence { get; set; }

    /// <summary>
    ///     响应接收时间（UTC）
    /// </summary>
    public DateTimeOffset ReceivedAt { get; set; }

    /// <summary>
    ///     HTTP 状态码
    /// </summary>
    public int Status { get; set; }

    /// <summary>
    ///     内容类型
    /// </summary>
    public string ContentType { get; set; }

    /// <summary>
    ///     响应正文（文本，超出 MaxResponseBodyLength 会截断；超大正文写入文件时为空）
    /// </summary>
    public string Body { get; set; }

    /// <summary>
    ///     超大正文落盘后的文件路径（超过 MaxInlineResponseBodyBytes 时生成，调用方负责清理）
    /// </summary>
    public string BodyFilePath { get; set; }

    /// <summary>
    ///     响应正文是否被截断（仅内存文本模式生效）
    /// </summary>
    public bool IsTruncated { get; set; }

    /// <summary>
    ///     原始正文长度（文本模式为字符数，文件模式为字节数）
    /// </summary>
    public int OriginalBodyLength { get; set; }

    /// <summary>
    ///     原始正文 SHA-256 哈希（小写十六进制，读取成功时生成，可用于完整性与对账复核）
    /// </summary>
    public string ContentHash { get; set; }

    /// <summary>
    ///     原始正文字节长度
    /// </summary>
    public long BodyByteLength { get; set; }

    /// <summary>
    ///     提取正文是否失败（超限失败/读取失败/超时/持久化失败）
    /// </summary>
    public bool BodyReadFailed { get; set; }

    /// <summary>
    ///     结构化正文错误码：ResponseBodyTooLarge / ResponseBodyExceedsPersistLimit / TotalResponseBytesExceeded / ResponseBodyReadTimeout / ResponseBodyReadFailed / ResponseBodyPersistFailed / ResponseBodyPersistTimeout / ResponseBodyPermissionFailed 等
    /// </summary>
    public string BodyReadError { get; set; }

    /// <summary>
    ///     正文读取/持久化错误详情
    /// </summary>
    public string BodyReadErrorMessage { get; set; }
}
