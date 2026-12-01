using Findx.Extensions.WorkflowCore.Enums;

namespace Findx.Extensions.WorkflowCore.Engine.Sign;

/// <summary>
///     办理人类型解析：把流程模型 / 接口里的类型标识统一映射为 <see cref="FlwActorType" />
///     <para>模型里的 creator / superior 是"相对发起人"的关系，不是可直接落库的参与者类型，
///     由调用方单独解析，因此 <see cref="TryParse" /> 对它们返回 false</para>
/// </summary>
public static class FlwActorTypeParser
{
    /// <summary>
    ///     用户
    /// </summary>
    public const string User = "user";

    /// <summary>
    ///     角色
    /// </summary>
    public const string Role = "role";

    /// <summary>
    ///     部门
    /// </summary>
    public const string Department = "dept";

    /// <summary>
    ///     发起人（相对关系，运行时取实例发起人）
    /// </summary>
    public const string Creator = "creator";

    /// <summary>
    ///     发起人上级（相对关系，需组织架构数据）
    /// </summary>
    public const string Superior = "superior";

    /// <summary>
    ///     归一化：去空白并转小写
    /// </summary>
    public static string Normalize(string type)
    {
        return type?.Trim().ToLowerInvariant();
    }

    /// <summary>
    ///     是否为发起人
    /// </summary>
    public static bool IsCreator(string type)
    {
        return Normalize(type) == Creator;
    }

    /// <summary>
    ///     是否为发起人上级
    /// </summary>
    public static bool IsSuperior(string type)
    {
        return Normalize(type) == Superior;
    }

    /// <summary>
    ///     解析为参与者类型
    /// </summary>
    /// <param name="type">类型标识，忽略大小写与空白</param>
    /// <param name="actorType">解析结果</param>
    /// <returns>false 表示该类型不能直接落成参与者（creator / superior / 未知类型）</returns>
    public static bool TryParse(string type, out FlwActorType actorType)
    {
        switch (Normalize(type))
        {
            case User:
                actorType = FlwActorType.User;
                return true;
            case Role:
                actorType = FlwActorType.Role;
                return true;
            case Department:
            case "department":
                actorType = FlwActorType.Department;
                return true;
            default:
                actorType = FlwActorType.User;
                return false;
        }
    }
}
