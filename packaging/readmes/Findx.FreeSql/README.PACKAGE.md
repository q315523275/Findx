# Findx.FreeSql

FreeSql ORM 的 Findx 实现：统一仓储、工作单元与事务、多数据源切库、逻辑删除、多租户、分表、Sql 打印与慢 Sql 事件、实体审计。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：FreeSql 3.5.312
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.FreeSql
```

## 快速上手

本包**没有独立的 `AddFreeSql`**，`FreeSqlModule` 随模块机制自动装配：

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 FreeSqlModule
```

`appsettings.json` 最小配置：

```json
{
  "Findx": {
    "FreeSql": {
      "Enabled": true,
      "Primary": "system",
      "CheckInsert": true,
      "CheckUpdate": true,
      "DataSource": {
        "system": {
          "ConnectionString": "Server=.;Database=findx;Trusted_Connection=True;",
          "DbType": "SqlServer",
          "NameConvertType": "Underline",
          "SoftDeletable": true,
          "MultiTenant": true,
          "UseAutoSyncStructure": true
        }
      }
    }
  }
}
```

仓储用法：

```csharp
private readonly IRepository<SysUserInfo, long> _repo;

var page = await _repo.PagedAsync(1, 20,
    whereExpression: x => x.Name.Contains(name),
    sortConditions: [new SortCondition<SysUserInfo>("createdTime", ListSortDirection.Descending)]);

await _repo.InsertAsync(new SysUserInfo { Name = "Findx" });
await _repo.UpdateAsync(model, updateColumns: x => new { x.Remark });
await _repo.DeleteAsync(x => x.Status == 0);
```

## 主要能力

- `IRepository<TEntity, TKey>` 同步 / 异步双套方法：分页、指定列更新、字典更新、条件删除、分表
- 多数据源与按实体标注自动切库，`DataSourceSharing` 共享同一个 `IFreeSql` 实例
- 逻辑删除、多租户全局过滤器，`CheckInsert` / `CheckUpdate` 自动填充审计字段
- 工作单元与事务、Sql 打印、慢 Sql 事件、实体与 Sql 审计

> 注意：`UpdateColumnsAsync` 的字典必须包含 `Id` 键，否则抛 `FindxException("505")`；FreeSql 只在执行 CRUD 时建表，开发环境建议开启 `UseAutoSyncStructure`。

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.FreeSql.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues