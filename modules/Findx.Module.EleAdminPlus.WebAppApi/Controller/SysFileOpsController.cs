using System.ComponentModel;
using Findx.AspNetCore.Mvc;
using Findx.Data;
using Findx.Extensions;
using Findx.Module.EleAdminPlus.Shared.ServiceDefaults;
using Findx.Module.EleAdminPlus.Shared.Vos.File;
using Findx.Setting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Findx.Module.EleAdminPlus.WebAppApi.Controller;

/// <summary>
///     存储运维：孤儿文件巡检与清理（仅超级管理员）
/// </summary>
[Area("system")]
[Route("api/[area]/file-ops")]
[ApiExplorerSettings(GroupName = "eleAdminPlus"), Tags("系统-存储运维"), Description("系统-存储运维")]
[PreAuthorize, DisableAuditing]
public class SysFileOpsController : ControllerBase
{
    private readonly IFileOrphanService _orphanCleaner;
    private readonly string _superRoleName;
    private readonly bool _orphanEnabled;
    private readonly string _orphanPrefix;
    private readonly int _orphanRetentionDays;
    private readonly int _orphanMaxDelete;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="orphanCleaner"></param>
    /// <param name="settingProvider"></param>
    public SysFileOpsController(IFileOrphanService orphanCleaner, ISettingProvider settingProvider)
    {
        _orphanCleaner = orphanCleaner;
        _superRoleName = settingProvider.GetValue<string>("Findx:Authorization:SuperRoleName") ?? string.Empty;
        _orphanEnabled = settingProvider.GetValue<bool?>("Findx:Storage:Orphan:Enabled") ?? false;
        _orphanPrefix = settingProvider.GetValue<string>("Findx:Storage:Orphan:Prefix") ?? "storage/default";
        _orphanRetentionDays = settingProvider.GetValue<int?>("Findx:Storage:Orphan:RetentionDays") ?? 7;
        _orphanMaxDelete = settingProvider.GetValue<int?>("Findx:Storage:Orphan:MaxDelete") ?? 500;
    }

    /// <summary>
    ///     存储孤儿巡检（只扫描，不删除）
    ///     <para>孤儿 = 存储里有、但文件记录与用户文件都不再引用的键；仅超管可执行</para>
    /// </summary>
    /// <param name="prefix">扫描前缀，默认取 Findx:Storage:Orphan:Prefix</param>
    /// <param name="retentionDays">保留天数，默认取 Findx:Storage:Orphan:RetentionDays</param>
    /// <param name="sampleSize">返回样例条数</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("orphan/scan"), Description("孤儿巡检")]
    public async Task<CommonResult<FileOrphanScanResult>> OrphanScanAsync([FromQuery] string prefix, [FromQuery] int? retentionDays, [FromQuery] int? sampleSize, CancellationToken cancellationToken = default)
    {
        if (!IsSuperAdmin())
            return CommonResult.Fail<FileOrphanScanResult>("storage.orphan.denied", "无权限执行存储巡检");

        var result = await _orphanCleaner.ScanAsync(prefix.IsNullOrWhiteSpace() ? _orphanPrefix : prefix, retentionDays ?? _orphanRetentionDays, sampleSize ?? 20, cancellationToken);
        return CommonResult.Success(result);
    }

    /// <summary>
    ///     存储孤儿清理（真实删除）
    ///     <para>需显式配置 Findx:Storage:Orphan:Enabled=true，且仅超管可执行；单次删除条数受 MaxDelete 限制</para>
    /// </summary>
    /// <param name="prefix"></param>
    /// <param name="retentionDays"></param>
    /// <param name="maxDelete"></param>
    /// <param name="confirm">显式确认（必须为 true 才真正删除，防止误调用）</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("orphan/clean"), Description("孤儿清理")]
    public async Task<CommonResult<FileOrphanScanResult>> OrphanCleanAsync([FromQuery] string prefix, [FromQuery] int? retentionDays, [FromQuery] int? maxDelete, [FromQuery] bool confirm = false, CancellationToken cancellationToken = default)
    {
        if (!IsSuperAdmin())
            return CommonResult.Fail<FileOrphanScanResult>("storage.orphan.denied", "无权限执行存储清理");

        if (!_orphanEnabled)
            return CommonResult.Fail<FileOrphanScanResult>("storage.orphan.disabled", "未开启孤儿清理，请配置 Findx:Storage:Orphan:Enabled=true");

        //  二次确认：删除不可恢复，必须显式确认，避免脚本/误操作直接触发
        if (!confirm)
            return CommonResult.Fail<FileOrphanScanResult>("storage.orphan.confirm", "清理为不可恢复操作，请先 scan 核对，再在请求中显式加 confirm=true");

        var result = await _orphanCleaner.CleanAsync(prefix.IsNullOrWhiteSpace() ? _orphanPrefix : prefix, retentionDays ?? _orphanRetentionDays, maxDelete ?? _orphanMaxDelete, cancellationToken);
        return CommonResult.Success(result);
    }

    /// <summary>
    ///     当前用户是否为超管角色
    /// </summary>
    /// <returns></returns>
    private bool IsSuperAdmin()
    {
        if (_superRoleName.IsNullOrWhiteSpace())
            return false;

        return HttpContext.User.IsInRole(_superRoleName);
    }
}
