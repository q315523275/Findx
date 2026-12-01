using Findx.Extensions.WorkflowCore.Storage;

namespace Findx.UnitTests;

/// <summary>
///     包边界守护：核心包不得重新引入 ASP.NET Core
///     <para>核心包与 Web 包拆分的唯一意义是让非 Web 宿主（控制台作业、调度节点）
///     不必带上 Microsoft.AspNetCore.App；一旦有人在核心层顺手 using 一个 ASP.NET 类型，
///     这条边界就会悄悄失效，所以用引用程序集反查而不是靠约定</para>
/// </summary>
public class WorkflowCorePackagingTests
{
    [Fact]
    public void CoreAssembly_ShouldNotReferenceAspNetCore()
    {
        var offenders = typeof(FlwStore).Assembly
                                        .GetReferencedAssemblies()
                                        .Select(x => x.Name ?? string.Empty)
                                        .Where(x => x.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal))
                                        .ToList();

        Assert.Empty(offenders);
    }
}
