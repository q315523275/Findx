using Findx.Setting;

namespace Findx.Module.EleAdminPlus.ServiceDefaults;

/// <summary>
///     文件访问校验配置
///     <para>
///         控制带鉴权的按 Id 读取端点（<c>GET /api/system/file/{id}</c>）判定可见性时，
///         是否校验租户与机构。鉴权（必须登录）由端点特性保证，本配置只管授权范围。
///     </para>
///     <para>配置路径：<c>Findx:Storage:Access</c>，缺省时两项都校验，与历史行为一致</para>
/// </summary>
public class FileAccessOptions
{
    /// <summary>
    ///     配置节点路径
    /// </summary>
    public const string SectionName = "Findx:Storage:Access";

    /// <summary>
    ///     默认配置：租户与机构都校验
    /// </summary>
    public static readonly FileAccessOptions Default = new();

    /// <summary>
    ///     是否校验租户隔离
    ///     <para>true 时仅允许读取与本身份同租户的文件；默认 true</para>
    /// </summary>
    public bool ValidateTenant { get; set; } = true;

    /// <summary>
    ///     是否校验机构（部门）隔离
    ///     <para>
    ///         true 时有归属机构的文件仅本机构可读；默认 true。
    ///         业务上一张单据的附件可能由多个部门协作上传，若文件可见性以业务单据为准，
    ///         可置 false 交由业务侧负责权限，文件侧只保留租户边界。
    ///     </para>
    /// </summary>
    public bool ValidateOrg { get; set; } = true;

    /// <summary>
    ///     从配置读取校验项
    ///     <para>未配置或读取失败时按默认值（租户与机构都校验）</para>
    /// </summary>
    /// <param name="settingProvider">配置读取器</param>
    /// <returns>校验配置</returns>
    public static FileAccessOptions FromSetting(ISettingProvider settingProvider)
    {
        if (settingProvider == null)
            return Default;

        return new FileAccessOptions
        {
            ValidateTenant = settingProvider.GetValue<bool?>($"{SectionName}:ValidateTenant") ?? true,
            ValidateOrg = settingProvider.GetValue<bool?>($"{SectionName}:ValidateOrg") ?? true
        };
    }
}
