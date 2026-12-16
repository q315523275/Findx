# Findx.Security

认证授权组件：JWT / Cookie 认证、Token 自动续期、强制下线与单点登录、基于角色与端点资源的授权，实现 `IFunctionStore` 即可在线管理端点资源。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Security
```

## 快速上手

两个模块随 `AddFindx().AddModules()` 自动装配：`AuthenticationModule`（Order 20）与 `AuthorizationModule`（Order 30）。配置节是 **`Findx:Authentication`** 与 **`Findx:Authorization`**，两个 `Enabled` 都必须显式写 `true`：

```json
{
  "Findx": {
    "Authentication": {
      "Enabled": true,
      "DefaultScheme": "Bearer",
      "Jwt": {
        "Enabled": true,
        "Secret": "至少32位以上的随机密钥",
        "Issuer": "findx",
        "Audience": "findx",
        "AccessExpireMinutes": 120,
        "RenewalMinutes": 20
      }
    },
    "Authorization": {
      "Enabled": true,
      "SuperRoleName": "admin"
    }
  }
}
```

```csharp
builder.Services.AddFindx().AddModules();   // 自动装载认证 + 授权模块
builder.Services.AddControllers();

var app = builder.Build();

app.UseFindx();                             // UseAuthentication → Token 续期 → UseAuthorization
app.UseEndpointsWithAreaRoute();
app.UseFindxHosting();
```

## 主要能力

- JWT / Cookie 双认证方案，`Jwt:Secret` 缺失时启动即抛异常
- AccessToken 自动续期（`RenewalMinutes`，默认关闭）
- 强制下线与单点登录
- 角色、资源标记、角色 + 资源组合授权；超级管理员角色直接放行
- 端点资源在线管理（实现 `IFunctionStore`）

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Security.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues