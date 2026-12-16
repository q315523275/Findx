namespace Findx.Playwright.Models;

/// <summary>
///     下载结果
/// </summary>
public class PlaywrightDownloadResult
{
    /// <summary>
    ///     浏览器建议的文件名
    /// </summary>
    public string FileName { get; set; }

    /// <summary>
    ///     下载来源地址
    /// </summary>
    public string Url { get; set; }

    /// <summary>
    ///     本地文件路径：指定 outputPath 时为最终路径；未指定时为系统临时目录下的保留副本
    /// </summary>
    public string FilePath { get; set; }

    /// <summary>
    ///     是否写入了调用方指定的 outputPath
    /// </summary>
    public bool Persisted { get; set; }
}