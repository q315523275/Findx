using Findx.Extensions.WorkflowCore.Models;

namespace Findx.UnitTests;

/// <summary>
///     实例变量契约：表单只在求值时展开、业务快照优先、保留键不参与求值
/// </summary>
public class WorkflowCoreVariablesTests
{
    [Fact]
    public void WithForm_ExposesFormFieldAsTopLevel_ForConditionEvaluation()
    {
        var variables = new Dictionary<string, object>
        {
            [FlwEngineKeys.Form] = new Dictionary<string, object> { ["days"] = 3 }
        };

        var view = FlwVariables.WithForm(variables);

        Assert.Equal(3, view["days"]);
        Assert.True(FlwConditionEvaluator.Evaluate("${days} >= 3", view));
    }

    [Fact]
    public void WithForm_BusinessSnapshotWinsOverSameNamedFormField()
    {
        var variables = new Dictionary<string, object>
        {
            ["amount"] = 1000m,
            [FlwEngineKeys.Form] = new Dictionary<string, object> { ["amount"] = 1m }
        };

        var view = FlwVariables.WithForm(variables);

        Assert.Equal(1000m, view["amount"]);
        Assert.False(FlwConditionEvaluator.Evaluate("${amount} < 10", view));
    }

    [Fact]
    public void WithForm_DoesNotExposeReservedKeysFromForm()
    {
        var variables = new Dictionary<string, object>
        {
            [FlwEngineKeys.Form] = new Dictionary<string, object>
            {
                ["title"] = "请假",
                [FlwEngineKeys.JoinedPrefix + "nodeA"] = new List<object> { "b1" }
            }
        };

        var view = FlwVariables.WithForm(variables);

        Assert.Equal("请假", view["title"]);
        Assert.False(view.ContainsKey(FlwEngineKeys.JoinedPrefix + "nodeA"));
    }

    [Fact]
    public void WithForm_KeepsLegacyFlattenedFields()
    {
        //  存量实例：平铺字段已经落库，仍按原值求值，不回退成表单里的新值
        var variables = new Dictionary<string, object>
        {
            ["days"] = 5,
            [FlwEngineKeys.Form] = new Dictionary<string, object> { ["days"] = 1 }
        };

        var view = FlwVariables.WithForm(variables);

        Assert.Equal(5, view["days"]);
    }

    [Theory]
    [InlineData("__form__", true)]
    [InlineData("__join__nodeA", true)]
    [InlineData("__branches__nodeA", true)]
    [InlineData("amount", false)]
    [InlineData("_form", false)]
    public void IsReserved_OnlyMatchesDoubleUnderscorePrefix(string key, bool expected)
    {
        Assert.Equal(expected, FlwEngineKeys.IsReserved(key));
    }

    [Theory]
    [InlineData("__assignee__node_1", true)]
    [InlineData("__join__nodeA", false)]
    [InlineData("__form__", false)]
    [InlineData("marker", false)]
    public void IsClientVariable_OnlyAllowsAssigneePrefix(string key, bool expected)
    {
        Assert.Equal(expected, FlwEngineKeys.IsClientVariable(key));
    }
}
