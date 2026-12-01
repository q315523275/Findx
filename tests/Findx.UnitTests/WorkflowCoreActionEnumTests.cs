using Findx.Extensions.WorkflowCore.Enums;
using Xunit;

namespace Findx.UnitTests;

/// <summary>
///     动作枚举与数据库 enum 列的对齐守卫
///     <para><c>flw_task_his.Action</c> / <c>flw_task_operation.Action</c> 都是 MySQL enum，
///     成员顺序必须与 DDL 一致：新成员只能追加在末尾并同步 ALTER，插队会让历史数据的动作错位</para>
/// </summary>
public class WorkflowCoreActionEnumTests
{
    [Fact]
    public void Comment_IsAppendedAtTheEnd()
    {
        Assert.Equal(8, (int)FlwTaskAction.Comment);
    }

    [Theory]
    [InlineData(FlwTaskAction.Agree, 0)]
    [InlineData(FlwTaskAction.Reject, 1)]
    [InlineData(FlwTaskAction.Revoke, 2)]
    [InlineData(FlwTaskAction.Transfer, 3)]
    [InlineData(FlwTaskAction.AddSign, 4)]
    [InlineData(FlwTaskAction.ReduceSign, 5)]
    [InlineData(FlwTaskAction.Jump, 6)]
    [InlineData(FlwTaskAction.AutoComplete, 7)]
    public void Values_KeepDeclaredOrder(FlwTaskAction action, int expected)
    {
        Assert.Equal(expected, (int)action);
    }

    [Fact]
    public void Values_AreContiguous()
    {
        var values = Enum.GetValues<FlwTaskAction>().Select(x => (int)x).OrderBy(x => x).ToList();
        Assert.Equal(Enumerable.Range(0, values.Count), values);
    }
}
