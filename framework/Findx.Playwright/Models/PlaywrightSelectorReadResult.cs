using System.Collections.Generic;

namespace Findx.Playwright.Models;

/// <summary>
///     选择器结构化读取结果：区分值缺失、选择器非法、超时、页面关闭等不同失败类型
/// </summary>
public class PlaywrightSelectorReadResult
{
    /// <summary>
    ///     选择器
    /// </summary>
    public string Selector { get; set; }

    /// <summary>
    ///     读取到的值（失败时为 null）
    /// </summary>
    public string Value { get; set; }

    /// <summary>
    ///     是否成功找到并读取
    /// </summary>
    public bool Found { get; set; }

    /// <summary>
    ///     是否必填字段
    /// </summary>
    public bool Required { get; set; }

    /// <summary>
    ///     结构化错误码：NOT_FOUND / INVALID_SELECTOR / TIMEOUT / PAGE_CLOSED / CANCELLED / BROWSER_ERROR / READ_ERROR / ATTRIBUTE_NOT_FOUND 等；成功为 null
    /// </summary>
    public string ErrorCode { get; set; }

    /// <summary>
    ///     错误类型（异常类型名或语义类型，如 ElementNotFound / TimeoutException / PlaywrightException）
    /// </summary>
    public string ErrorType { get; set; }

    /// <summary>
    ///     错误详情
    /// </summary>
    public string ErrorMessage { get; set; }

    /// <summary>
    ///     多元素读取结果（AllInnerTexts / 列表选择器时使用）
    /// </summary>
    public IReadOnlyList<string> Values { get; set; }
}
