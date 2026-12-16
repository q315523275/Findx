using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using Findx.Playwright.Internal;
using Findx.Playwright.Models;
using Findx.Playwright.Options;
using Microsoft.Playwright;

namespace Findx.Playwright.Scraping;

/// <summary>
///     选择器结构化读取：区分未找到、非法选择器、超时、页面关闭、取消等失败类型
/// </summary>
internal static class PlaywrightSelectorReader
{
    public static async Task<PlaywrightSelectorReadResult> ReadTextAsync(IPage page, string selector, int timeoutMs, bool required, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(selector))
            return Failure(selector, required, "INVALID_SELECTOR", "InvalidSelector", "选择器不能为空");

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var locator = page.Locator(selector);
            var count = await locator.CountAsync().ConfigureAwait(false);
            if (count <= 0)
                return NotFound(selector, required);

            var value = await locator.First.InnerTextAsync(new LocatorInnerTextOptions { Timeout = timeoutMs }).ConfigureAwait(false);
            return Success(selector, required, value);
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("选择器读取已取消", ex, cancellationToken);
        }
        catch (Exception ex)
        {
            return FromException(selector, required, ex);
        }
    }

    public static async Task<PlaywrightSelectorReadResult> ReadLocatorAsync(ILocator locator, string selector, PlaywrightFieldKind kind, string attributeName, int timeoutMs, bool required, CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (kind == PlaywrightFieldKind.Attribute && string.IsNullOrWhiteSpace(attributeName))
                return Failure(selector, required, "INVALID_FIELD", "ArgumentException", "Attribute 类型字段必须配置 AttributeName");

            var count = await locator.CountAsync().ConfigureAwait(false);
            if (count <= 0)
                return NotFound(selector, required);

            var first = locator.First;
            string value;
            switch (kind)
            {
                case PlaywrightFieldKind.TextContent:
                    value = await first.TextContentAsync(new LocatorTextContentOptions { Timeout = timeoutMs }).ConfigureAwait(false);
                    break;
                case PlaywrightFieldKind.Html:
                    value = await first.InnerHTMLAsync(new LocatorInnerHTMLOptions { Timeout = timeoutMs }).ConfigureAwait(false);
                    break;
                case PlaywrightFieldKind.Attribute:
                    value = await first.GetAttributeAsync(attributeName, new LocatorGetAttributeOptions { Timeout = timeoutMs }).ConfigureAwait(false);
                    if (value == null)
                        return Failure(selector, required, "ATTRIBUTE_NOT_FOUND", "AttributeNotFound", $"元素未找到属性：{attributeName}");
                    break;
                default:
                    value = await first.InnerTextAsync(new LocatorInnerTextOptions { Timeout = timeoutMs }).ConfigureAwait(false);
                    break;
            }

            return Success(selector, required, value);
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("列表字段读取已取消", ex, cancellationToken);
        }
        catch (Exception ex)
        {
            return FromException(selector, required, ex);
        }
    }

    public static async Task<PlaywrightSelectorReadResult> ReadAllTextsAsync(IPage page, string selector, int timeoutMs, bool required, CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var locator = page.Locator(selector);
            var count = await locator.CountAsync().ConfigureAwait(false);
            if (count <= 0)
                return new PlaywrightSelectorReadResult
                {
                    Selector = selector,
                    Required = required,
                    Found = true,
                    Values = Array.Empty<string>()
                };

            var values = await locator.AllInnerTextsAsync().ConfigureAwait(false);
            return new PlaywrightSelectorReadResult
            {
                Selector = selector,
                Required = required,
                Found = true,
                Values = values
            };
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("多元素读取已取消", ex, cancellationToken);
        }
        catch (Exception ex)
        {
            return FromException(selector, required, ex);
        }
    }

    public static PlaywrightSelectorReadResult Success(string selector, bool required, string value)
    {
        return new PlaywrightSelectorReadResult
        {
            Selector = selector,
            Required = required,
            Found = true,
            Value = value
        };
    }

    public static PlaywrightSelectorReadResult NotFound(string selector, bool required)
    {
        return new PlaywrightSelectorReadResult
        {
            Selector = selector,
            Required = required,
            Found = false,
            ErrorCode = "NOT_FOUND",
            ErrorType = "ElementNotFound",
            ErrorMessage = $"未找到元素：{selector}"
        };
    }

    public static PlaywrightSelectorReadResult Failure(string selector, bool required, string code, string errorType, string message)
    {
        return new PlaywrightSelectorReadResult
        {
            Selector = selector,
            Required = required,
            Found = false,
            ErrorCode = code,
            ErrorType = errorType,
            ErrorMessage = message
        };
    }

    public static PlaywrightSelectorReadResult FromException(string selector, bool required, Exception ex)
    {
        var (code, type) = ClassifyException(ex);
        return new PlaywrightSelectorReadResult
        {
            Selector = selector,
            Required = required,
            Found = false,
            ErrorCode = code,
            ErrorType = type,
            ErrorMessage = ex.Message
        };
    }

    public static (string ErrorCode, string ErrorType) ClassifyException(Exception ex)
    {
        if (PlaywrightErrorHelper.IsTimeout(ex))
            return ("TIMEOUT", "TimeoutException");

        var message = ex.Message ?? string.Empty;
        var type = ex.GetType().Name;

        if (IsInvalidSelectorMessage(message))
            return ("INVALID_SELECTOR", type);

        if (message.IndexOf("Target page, context or browser has been closed", StringComparison.OrdinalIgnoreCase) >= 0
            || message.IndexOf("Target closed", StringComparison.OrdinalIgnoreCase) >= 0
            || message.IndexOf("Page closed", StringComparison.OrdinalIgnoreCase) >= 0)
            return ("PAGE_CLOSED", type);

        if (message.IndexOf("browser has been closed", StringComparison.OrdinalIgnoreCase) >= 0)
            return ("BROWSER_ERROR", type);

        if (ex is OperationCanceledException)
            return ("CANCELLED", type);

        return ("READ_ERROR", type);
    }

    private static bool IsInvalidSelectorMessage(string message)
    {
        if (message.IndexOf("selector", StringComparison.OrdinalIgnoreCase) < 0)
            return false;

        return message.IndexOf("Unexpected token", StringComparison.OrdinalIgnoreCase) >= 0
               || message.IndexOf("parsing selector", StringComparison.OrdinalIgnoreCase) >= 0
               || message.IndexOf("Unknown engine", StringComparison.OrdinalIgnoreCase) >= 0
               || message.IndexOf("is not a valid selector", StringComparison.OrdinalIgnoreCase) >= 0
               || message.IndexOf("Malformed selector", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
