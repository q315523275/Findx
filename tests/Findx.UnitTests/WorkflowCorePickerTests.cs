using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;

namespace Findx.UnitTests;

/// <summary>
///     生效流程 / 业务锚点实例的选取规则测试
///     <para>这两条规则此前在 Store、PanelService、ModelController 各写一遍，
///     收敛后必须保证各处口径一致：流程取最高版本、实例取在途优先</para>
/// </summary>
public class WorkflowCorePickerTests
{
    private static FlwProcessInfo Process(long id, int version, int status, string code = "leave")
    {
        return new FlwProcessInfo { Id = id, Code = code, Name = $"v{version}", Version = version, Status = status };
    }

    [Fact]
    public void ProcessPicker_TakesHighestVersion()
    {
        var picked = FlwProcessPicker.Published(new[]
        {
            Process(1, 1, 1),
            Process(3, 3, 1),
            Process(2, 2, 1)
        });

        Assert.Equal(3, picked.Version);
    }

    [Fact]
    public void ProcessPicker_IgnoresUnpublished()
    {
        var picked = FlwProcessPicker.Published(new[]
        {
            Process(9, 9, 0),
            Process(8, 8, 2),
            Process(5, 5, 1)
        });

        Assert.Equal(5, picked.Id);
    }

    [Fact]
    public void ProcessPicker_SameVersion_TakesGreaterId()
    {
        var picked = FlwProcessPicker.Published(new[]
        {
            Process(10, 2, 1),
            Process(20, 2, 1)
        });

        Assert.Equal(20, picked.Id);
    }

    [Fact]
    public void ProcessPicker_AllUnpublished_ReturnsNull()
    {
        Assert.Null(FlwProcessPicker.Published(new[] { Process(1, 1, 0), Process(2, 2, 2) }));
    }

    [Fact]
    public void ProcessPicker_EmptyOrNull_ReturnsNull()
    {
        Assert.Null(FlwProcessPicker.Published(Array.Empty<FlwProcessInfo>()));
        Assert.Null(FlwProcessPicker.Published(null));
    }

    [Fact]
    public void ProcessPicker_SkipsNullEntries()
    {
        var picked = FlwProcessPicker.Published(new[] { null, Process(7, 1, 1) });

        Assert.Equal(7, picked.Id);
    }

    private static FlwInstanceInfo Instance(long id, FlwInstanceState state)
    {
        return new FlwInstanceInfo { Id = id, InstanceState = state };
    }

    [Fact]
    public void InstancePicker_PrefersRunningEvenWithSmallerId()
    {
        var picked = FlwInstancePicker.Active(new[]
        {
            Instance(100, FlwInstanceState.Approved),
            Instance(50, FlwInstanceState.Running)
        });

        Assert.Equal(50, picked.Id);
    }

    [Fact]
    public void InstancePicker_NoRunning_TakesLatest()
    {
        var picked = FlwInstancePicker.Active(new[]
        {
            Instance(100, FlwInstanceState.Rejected),
            Instance(200, FlwInstanceState.Approved)
        });

        Assert.Equal(200, picked.Id);
    }

    [Fact]
    public void InstancePicker_EmptyOrNull_ReturnsNull()
    {
        Assert.Null(FlwInstancePicker.Active(Array.Empty<FlwInstanceInfo>()));
        Assert.Null(FlwInstancePicker.Active(null));
    }
}
