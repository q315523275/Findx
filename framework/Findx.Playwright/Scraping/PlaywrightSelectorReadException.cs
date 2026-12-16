using System;

namespace Findx.Playwright.Scraping;

/// <summary>
///     选择器读取失败（非可选字段降级场景，例如列表根选择器非法）
/// </summary>
public class PlaywrightSelectorReadException : Exception
{
    /// <summary>
    ///     选择器
    /// </summary>
    public string Selector { get; }

    /// <summary>
    ///     错误码
    /// </summary>
    public string ErrorCode { get; }

    /// <summary>
    ///     错误类型
    /// </summary>
    public string ErrorType { get; }

    /// <summary>
    ///     Ctor
    /// </summary>
    public PlaywrightSelectorReadException(string selector, string errorCode, string errorType, string message, Exception inner = null)
        : base(message, inner)
    {
        Selector = selector;
        ErrorCode = errorCode;
        ErrorType = errorType;
    }
}
