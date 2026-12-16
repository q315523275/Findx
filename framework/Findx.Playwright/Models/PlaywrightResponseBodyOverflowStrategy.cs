namespace Findx.Playwright.Models;

/// <summary>
///     响应正文超过内存阈值时的处理策略
/// </summary>
public enum PlaywrightResponseBodyOverflowStrategy
{
    /// <summary>
    ///     默认：明确失败（Body 为空、BodyReadFailed=true、BodyReadError=ResponseBodyTooLarge），禁止下游当作完整正文解析
    /// </summary>
    Fail = 0,

    /// <summary>
    ///     完整正文原子写入受控文件，结果只保留 BodyFilePath 与元数据
    /// </summary>
    PersistToFile = 1
}
