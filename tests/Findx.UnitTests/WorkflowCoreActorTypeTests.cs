using Findx.Extensions.WorkflowCore.Engine;
using Findx.Extensions.WorkflowCore.Enums;

namespace Findx.UnitTests;

/// <summary>
///     办理人类型映射测试
///     <para>模型解析与加签共用同一份映射后，creator / superior 必须被识别为"相对关系"，
///     不能再被静默当成普通用户（那会把任务派给一个不存在的人）</para>
/// </summary>
public class WorkflowCoreActorTypeTests
{
    [Theory]
    [InlineData("user", FlwActorType.User)]
    [InlineData("USER", FlwActorType.User)]
    [InlineData(" user ", FlwActorType.User)]
    [InlineData("role", FlwActorType.Role)]
    [InlineData("dept", FlwActorType.Department)]
    [InlineData("department", FlwActorType.Department)]
    public void TryParse_KnownTypes_ReturnsTrue(string type, FlwActorType expected)
    {
        Assert.True(FlwActorTypeParser.TryParse(type, out var actorType));
        Assert.Equal(expected, actorType);
    }

    [Theory]
    [InlineData("creator")]
    [InlineData("superior")]
    [InlineData("CREATOR")]
    [InlineData("unknown")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_RelativeOrUnknownTypes_ReturnsFalse(string type)
    {
        Assert.False(FlwActorTypeParser.TryParse(type, out _));
    }

    [Theory]
    [InlineData("creator", true)]
    [InlineData(" Creator ", true)]
    [InlineData("superior", false)]
    [InlineData("user", false)]
    [InlineData(null, false)]
    public void IsCreator_OnlyMatchesCreator(string type, bool expected)
    {
        Assert.Equal(expected, FlwActorTypeParser.IsCreator(type));
    }

    [Theory]
    [InlineData("superior", true)]
    [InlineData(" SUPERIOR ", true)]
    [InlineData("creator", false)]
    [InlineData("role", false)]
    [InlineData(null, false)]
    public void IsSuperior_OnlyMatchesSuperior(string type, bool expected)
    {
        Assert.Equal(expected, FlwActorTypeParser.IsSuperior(type));
    }
}
