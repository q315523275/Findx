using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Storage;
using Xunit;

namespace Findx.UnitTests;

/// <summary>
///     子流程挂起任务的关联测试：父实例可能并行拉起多个子流程，
///     必须能从挂起任务上读回"等的是哪个子实例"，否则会把 A 的完成推成 B 的节点流转
/// </summary>
public class WorkflowCoreCallInstanceTests
{
    [Fact]
    public void GetCallInstanceId_RecordedAsNumber_ReturnsChildId()
    {
        var task = new FlwTaskInfo { Variable = "{\"__call_instance__\":123456789}" };

        Assert.Equal(123456789, FlwStore.GetCallInstanceId(task));
    }

    [Fact]
    public void GetCallInstanceId_RecordedAsString_ReturnsChildId()
    {
        var task = new FlwTaskInfo { Variable = "{\"__call_instance__\":\"987654321\"}" };

        Assert.Equal(987654321, FlwStore.GetCallInstanceId(task));
    }

    [Fact]
    public void GetCallInstanceId_WithoutRecord_ReturnsZero()
    {
        //  历史在途任务没有这个变量：调用方回退到按任务类型匹配
        var task = new FlwTaskInfo { Variable = "{\"amount\":100}" };

        Assert.Equal(0, FlwStore.GetCallInstanceId(task));
    }

    [Fact]
    public void GetCallInstanceId_NullTask_ReturnsZero()
    {
        Assert.Equal(0, FlwStore.GetCallInstanceId(null));
    }

    [Fact]
    public void GetCallInstanceId_MalformedVariable_ReturnsZero()
    {
        var task = new FlwTaskInfo { Variable = "not-a-json" };

        Assert.Equal(0, FlwStore.GetCallInstanceId(task));
    }
}
