# Findx.RulesEngine

Microsoft RulesEngine 封装：提供规则的校验、注册、执行、查询、移除、清空全流程，并内置 `FixedValue` 自定义动作。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：RulesEngine 6.0.1
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.RulesEngine
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 RulesEngineModule，注册 IRulesEngineClient
```

```csharp
public class PricingService(IRulesEngineClient rules)
{
    public async Task<Response> ApplyAsync(string ruleRaw, int level, decimal amount, CancellationToken ct = default)
    {
        if (rules.Verify(ruleRaw).IsError) return rules.Verify(ruleRaw);   // 1. 校验规则格式
        rules.RegisterRule(ruleRaw);                                        // 2. 注册（同名覆盖，可热更新）

        return await rules.ExecuteAsync("DiscountRule", new { Level = level, Amount = amount }, ct);
    }
}
```

## 主要能力

- `Verify` / `RegisterRule` / `ExecuteAsync` / `RuleExists` / `RemoveRule` / `GetRegisteredRules` / `ClearAllRules`
- 规则以 Microsoft RulesEngine 的 Workflow JSON 描述
- 内置 `FixedValue` 动作从上下文原样输出参数，可按需注册自定义动作
- 核心包提供 `IRulesEngineFactory` 管理多引擎实例

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.RulesEngine.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
