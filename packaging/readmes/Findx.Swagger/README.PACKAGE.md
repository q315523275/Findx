# Findx.Swagger

Swagger 在线接口文档组件：模块化装配 Swagger 生成与 UI，并针对中文场景做枚举描述、折叠、参数命名等展示优化。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：Swashbuckle.AspNetCore（net6.0 为 7.3.2，net8.0 / net10.0 为 10.2.3）
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Swagger
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 SwaggerModule
```

```json
{
  "Findx": {
    "Swagger": {
      "Enabled": true,
      "HideSchemas": true,
      "DocExpansion": "None",
      "Endpoints": [
        {
          "Title": "接口文档",
          "Version": "v1",
          "Url": "/swagger/v1/swagger.json"
        }
      ]
    }
  }
}
```

模块在 `UseModule` 阶段自动调用 `UseSwagger()` 与 `UseSwaggerUI(...)`，宿主正常执行 `app.UseFindx()` 即可。

## 主要能力

- 多文档分组（`Endpoints`），`Version` 同时作为 SwaggerDoc 注册名
- 中文优化：枚举显示中文、标题栏可复制、模型默认折叠、参数小驼峰
- 自动加载输出目录下所有 XML 注释
- `AllParametersInCamelCase` / `HideSchemas` / `DocExpansion` 可配

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Swagger.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
