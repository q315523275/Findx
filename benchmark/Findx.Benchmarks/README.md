# Findx.Benchmarks

量化 `Findx.FreeSql` 包装层相对**原生 FreeSql** 的调用开销。

对照组直接使用 `IFreeSql`（`Select` / `Insert` / `Update` / `Count`），实验组走 `IRepository<TEntity, TKey>`，两侧执行**同一条 SQL、同一份结果集**，只差中间那层仓储。

> 结论先行

在本机 PostgreSQL 18 回环、20 组 × 20000 次迭代下，两侧差值全部落在噪声区间（±1%），**包装层没有可观测的性能损耗**。真正放大开销的是 `PrintSql`、`AuditEntity` / `AuditSqlRaw`、`[Transactional]` 和 `hasTotalRows`，它们各自多做的事见本文末尾。

## 运行前提

需要一个 PostgreSQL。没有的话用容器起一个：

```bash
docker run -d --name pgsql18 -e POSTGRES_PASSWORD=yourpassword -p 5432:5432 postgres:18
```

然后设置连接串环境变量，变量名固定为 `FINDBENCH_PG`：

```bash
export FINDBENCH_PG="Host=127.0.0.1;Port=5432;Database=postgres;Username=postgres;Password=yourpassword;Pooling=true;Minimum Pool Size=2;Maximum Pool Size=20"
```

基准会自行创建一张名为 `findx_bench_entity` 的表，写入 500 行种子数据，退出时 `DROP TABLE`。**不要把它连到有同名表的库上**。

## 两种模式

> 快速对照（日常自检，秒级）

```bash
dotnet run -c Release -- --compare
```

不走 BenchmarkDotNet，自己交替测量：每场景 3000 次预热 + 20000 次计时，左侧右侧轮流跑以抵消漂移，并附一组「原生 vs 原生」的噪声对照组。输出对齐表格，含均值、P95、差值与相对百分比。

改动仓储实现后跑这一条就够了。

> BenchmarkDotNet 正式口径

```bash
dotnet run -c Release                              # 全部
dotnet run -c Release -- --filter *Read*           # 只跑读
dotnet run -c Release -- --filter *Write*          # 只跑写
dotnet run -c Release -- --help                    # 用法
```

`SimpleJob`：预热 3 轮、计时 5 轮、每轮 200 次调用（写基准 100 次，因为写更慢）；带 `[MemoryDiagnoser]`，会给出分配量。产物落在 `BenchmarkDotNet.Artifacts/`（已加入 `.gitignore`）。

FreeSql 及其驱动包的 NuGet 程序集不带优化标记，BDN 的优化校验会直接拒绝运行，工程里已用 `ConfigOptions.DisableOptimizationsValidator` 放行——只关这一条策略，不影响测量口径。

## 场景

| 基准 | 对照内容 |
| --- | --- |
| `Raw_PointQuery` / `Repository_PointQuery` | 主键取单条，`Where(a => a.Id == 7)` |
| `Raw_Top20` / `Repository_Top20` | 取前 20 行，两侧都是 `Limit(20)` |
| `Raw_Paged` / `Repository_Paged` | 分页 `Paged(1, 20, hasTotalRows: true)`，含一次 COUNT |
| `Raw_Count` / `Repository_Count` | 条件计数 |
| `Raw_Insert` / `Repository_Insert` | 单条插入（仓储侧 `CheckInsert` 全开） |
| `Raw_Update` / `Repository_Update` | 单条更新（仓储侧 `CheckUpdate` 全开） |

`--compare` 额外测一次「Scoped 解析仓储」的耗时，即每个请求拿仓储实例的成本。

## 参考数据

macOS arm64 / PostgreSQL 18 本地回环 / FreeSql 3.5.312 / .NET 10.0，均值，单位 µs：

| 场景 | 原生 FreeSql | Findx 仓储 | 差值 |
| --- | --- | --- | --- |
| 主键取单条 | 204.4 | 203.7 | −0.3% |
| Top20 列表 | 246.6 | 247.5 | +0.4% |
| 分页 1/20（含 Count） | 457.5 | 456.4 | −0.2% |
| 条件计数 | 238.1 | 238.3 | +0.3% |
| 单条插入 | 1329 | 1322 | −0.5% |
| 单条更新 | 2084 | 2064 | −1.0% |
| 噪声对照（原生 vs 原生） | 215.6 | 214.9 | −0.3% |
| 仓储 Scoped 解析 | — | 0.37 | 每请求一次 |

绝对数字随机器与数据库状态变化，**只有两侧差值与噪声组的比值有意义**：差值一栏不比噪声组更大，就说明没有额外开销。

## 怎么读结果

- 差值绝对值 ≤ 噪声组（约 ±1%）→ 视为无差异，不要解读成"快了 0.3%"。
- 列表类场景出现 +40% 以上，先检查两侧是不是**同一条 SQL**：仓储 `Select()` 不带 `Limit` 会返回整表，拿去和原生 `Limit(20)` 比，量出来的其实是数据量差异。本工程早期就踩过这个坑。
- 写场景的 P95 会比均值大不少（PG 的 WAL fsync 抖动），比较均值即可。
- 热路径上真正该盯的是下面这些，而不是包装层：

| 放大项 | 代价 |
| --- | --- |
| `PrintSql: true` | 每条 SQL 拼一次 `StringBuilder` 并写日志 |
| `AuditEntity` / `AuditSqlRaw` | 逐属性记录变更，`AuditLogs` 还会多一次落库事务 |
| `[Transactional]` | 每个事务多一轮 `BEGIN` / `COMMIT` 往返 |
| `Paged(hasTotalRows: true)` | 多一条 `COUNT`，即上表 457 与 247 的差距来源 |

## 目录

| 文件 | 说明 |
| --- | --- |
| `Program.cs` | 入口，分派 `--compare` / `--help` / BDN |
| `BenchHost.cs` | 建 `IFreeSql`、最小 DI 容器、`findx_bench_entity` 表与种子数据 |
| `CompareRunner.cs` | 秒级交替测量与对照表输出 |
| `ReadBenchmarks.cs` / `WriteBenchmarks.cs` | BenchmarkDotNet 基准 |
| `BenchEntity.cs` | 基准实体，独立表名，避免污染业务表 |
