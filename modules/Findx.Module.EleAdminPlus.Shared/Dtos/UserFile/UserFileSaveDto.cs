using Findx.Data;

namespace Findx.Module.EleAdminPlus.Shared.Dtos.UserFile;

/// <summary>
///     新增用户文件参数Dto
/// </summary>
public class UserFileSaveDto : IRequest
{
    /// <summary>
    ///     文件名称
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    ///     是否是文件夹, 0否, 1是
    /// </summary>
    public int IsDirectory { get; set; }

    /// <summary>
    ///     上级id
    /// </summary>
    public long? ParentId { get; set; }

    /// <summary>
    ///     文件记录Id（指向 SysFileInfo，服务端据此取存储键，前端不再参与路径拼接）
    /// </summary>
    public long? FileId { get; set; }
}
