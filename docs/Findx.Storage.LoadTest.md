# 文件服务回归与压力测试报告

> 日期：2026-12-03　对象：`samples/Findx.FileProbeHost`（探针宿主）
> 结论：**28 项端到端回归全绿、472 个单测全绿**；压测中发现并修复「小图被放大后重编码」缺陷，小图上传吞吐提升约 **14–20 倍**（54.8 → 778–1351 QPS）。

---

## 一、测试环境

| 项 | 值 |
|---|---|
| 硬件/系统 | MacBook Pro，macOS，APFS 本地盘 |
| 服务端 | `dotnet run`（Debug）跑探针宿主，net10，端口 8899 |
| 数据库 | Docker `mysql8`（mysql:8.4），库 `findx_fileprobe` |
| 存储 | `FileSystemStoreDriver`（本地目录），`Storage:Image` 开启压缩（q=80）+ 1600 宽缩放 |
| 客户端 | 同机 Python 3 标准库，`http.client` 连接复用（Keep-Alive），无外部压测工具 |
| 鉴权 | 手工 HS256 JWT（`role=admin`，租户/部门=1） |

> 注意：客户端与服务端同机、Debug 构建、Docker 数据库，**数值不代表生产**，只用于发现瓶颈与回归对比。

---

## 二、回归结果

### 1）单元测试

```
dotnet test tests/Findx.UnitTests/Findx.UnitTests.csproj
Passed: 472 / Failed: 0
```

全量构建 `dotnet build Findx.ALL.sln -c Release` 0 Error。

### 2）端到端回归（`scripts/regress.py`，28 项）

| 分组 | 覆盖 | 结果 |
|---|---|---|
| 上传 | 小图 / txt / Base64(multipart) / 超限 4401 | 6/6 |
| 契约 | `fileId`、`size` 为字符串；`path` 键格式；`url` 绝对地址无反斜杠；`thumbnail` 仅图片 | 6/6 |
| 预览 | 200、`Cache-Control: immutable`、`ETag` + `If-None-Match` → 304 | 3/3 |
| 缩略图 | 200、304 | 2/2 |
| 下载 | 无令牌 401、带令牌 200、`attachment`、`Range` 206、按 ID ETag 304 | 5/5 |
| 安全 | 4 种路径穿越（含编码）全部 404 | 4/4 |
| 分页 | `pageNo/pageSize` 生效、列表含 `size` | 2/2 |
| 巡检 | 孤儿扫描 `candidates=0` | 1/1 |

**28/28 通过。**

---

## 三、压力测试

### 场景与参数

| 场景 | 并发 | 请求数 | 说明 |
|---|---|---|---|
| 小图上传（1×1 PNG，69B） | 30 | 300 / 3000 | 走完整上传 + 图片处理 + 落库 |
| 中图上传（1200×900 PNG，42KB） | 8 | 32 | 小于缩放阈值，只做压缩 |
| 预览原图（匿名） | 50 | 500 | 直接读盘 + ETag |
| 缩略图 `?width=200` | 50 | 500 | `ICache` 缓存命中路径 |
| 按 ID 下载（带令牌） | 20 | 200 | 租户校验 + 读盘 |
| 分页查询 | 50 | 500 | MySQL 查询 |

### 结果（修复后，干净库）

| 场景 | 并发 | QPS | P50 | P95 | P99 | 失败 |
|---|---|---|---|---|---|---|
| 小图上传 | 30 | **778 – 1351** | 24–36 ms | 39–64 ms | 42–68 ms | 0 |
| 中图上传 | 8 | 52 – 62 | 114–129 ms | 157–220 ms | 159–223 ms | 0 |
| 预览原图 | 50 | 1404 – 6667 | 2.4–32 ms | 7–56 ms | 10–77 ms | 0 |
| 缩略图 | 50 | 2563 – 9945 | 2.6–14 ms | 7–33 ms | 10–61 ms | 0 |
| 按 ID 下载 | 20 | 901 – 2677 | 4–12 ms | 21–107 ms | 28–110 ms | 0 |
| 分页查询 | 50 | 1224 – 2756 | 14–29 ms | 30–84 ms | 55–113 ms | 0 |

读数取两轮稳定值区间；本机读数波动较大（同机压测 + Docker + 文件数变化），趋势比绝对值可靠。

单请求串行基线（修复后）：

| 输入 | 串行 P50 | 落盘大小 | 说明 |
|---|---|---|---|
| 1×1 PNG / 69B | **7.7 ms** | 69B | 不再放大、不再重编码 |
| 1200×900 PNG / 42KB | 74 ms | 13.9KB | 只压缩，缩小 3 倍 |
| 3200×1200 PNG / 133KB | 220 ms | 16.3KB | 缩到 1600×800 后压缩 |

进程内存：压测前后 486–488MB，3000 次连续上传后无增长（`Pool.MemoryStream` 复用正常）。

---

## 四、压测发现并修复的缺陷：小图被放大

修复前，1×1 PNG 单次上传要 **104ms**，30 并发只有 **54.8 QPS**、P50 **520ms**；同样链路上传 txt 只要 8.7ms。

根因：`Storage:Image:ScaleSize=true` + `ResizeMode=Stretch(1)`，代码不判断原图尺寸，直接把 **1×1 放大到 1600×1600** 再做 PNG `BestCompression`，最后因为结果比原图大又被回退逻辑丢弃 —— 每次小图上传都在白烧一次 1600×1600 的缩放 + 压缩。

修复（`framework/Findx.ImageSharp/ImageProcessor.cs`）：新增 `CanSkipResize`，对 `None/Stretch/Min/Max` 模式，目标尺寸不小于原图时**直接返回原始字节**，不缩放、不重编码。裁剪/填充类模式（Crop/Pad/BoxPad）行为不变。

效果：

| 指标 | 修复前 | 修复后 |
|---|---|---|
| 1×1 PNG 串行 | 104 ms | **7.7 ms**（13×） |
| 小图上传 30 并发 | 54.8 QPS / P50 520ms | **778–1351 QPS / P50 24–36ms**（14–20×） |
| 1200×900 上传 | 14.9 QPS / P50 503ms | 52–62 QPS / P50 114–129ms |

---

## 五、结论与建议

1. **上传吞吐瓶颈是图片处理 CPU，不是 DB/IO**：txt 上传 8.7ms，图片上传 74ms（1440× 像素的 PNG 压缩）。生产上图片占比高时，建议限制上传并发（网关/信号量）或把缩放压缩挪到异步任务。
2. **小图路径已恢复正常**：不放大、不重编码，1KB 以下小图上传接近纯 IO 成本。
3. **压缩策略有效**：1200×900 缩到 13.9KB，3200 宽缩到 1600 后 16.3KB；配合“结果更大则回退原图”，不会出现越压越大。
4. **读路径余量大**：预览/缩略图/按 ID 下载在 50 并发下均无失败，缩略图缓存命中最高近 1 万 QPS。
5. **内存稳定**：3000 次连续上传 RSS 无增长，池化生效。
6. **本机数值不作容量承诺**：同机压测、Debug 构建、Docker MySQL，生产需在目标环境复测（建议用 `wrk`/`hey` + 独立客户端）。
7. 仍未处理：`FileSystemStoreDriver.ListAsync` 同步遍历（大目录会长时间占用请求线程、不可读目录会 500），见前次分析，待确认后再改。

---

## 六、复现

```bash
# 1. 启库（或复用已有 mysql8 容器），建库 findx_fileprobe
docker exec mysql8 mysql -uroot -p123456 -e "create database if not exists findx_fileprobe"

# 2. 启动探针宿主
cd samples/Findx.FileProbeHost
ASPNETCORE_ENVIRONMENT=Production dotnet run --urls http://127.0.0.1:8899

# 3. 端到端回归（28 项）
python3 samples/Findx.FileProbeHost/scripts/regress.py

# 4. 压测（6 场景）
python3 samples/Findx.FileProbeHost/scripts/loadtest.py
```

压测会向库与目录写入样本文件，测完建议清空：

```bash
docker exec mysql8 mysql -uroot -p123456 findx_fileprobe -e "delete from sys_user_file; delete from sys_file_records;"
rm -rf samples/Findx.FileProbeHost/storage/*
```

## 七、P0 枚举改造后的复测（2026-12-03）

对 `IFileKeyEnumerator.ListAsync`（本地目录驱动器）与 `FileOrphanCleaner` 做了一轮改造：不可读目录跳过、目录项一次取长度与时间、扫描移出请求线程并加 `MaxScanEntries` 上限、数据库引用改为候选键分批 `IN`。改造后复测如下。

| 项目 | 结果 |
|---|---|
| 单元测试 | 474 通过 / 0 失败（新增「上限截断」「不可读子目录」两例） |
| Release 全量构建 | 0 Error / 133 Warning（既有告警，非本次引入） |
| 端到端回归 | 28/28 通过 |
| 6 场景压测 | 全部 0 失败，按 ID 下载 1665 QPS、分页 2480 QPS |

枚举与巡检专项（本机 MySQL + 本地目录，2 万文件）：

| 场景 | 结果 |
|---|---|
| 2 万文件全量扫描（`retentionDays=0`） | 588–917 ms（含 40 批 × 2 表 = 80 次 `IN` 查询），串行 P50 594–751 ms |
| 分批 `IN` 正确性 | 20006 个文件、库中 6 条引用 → `referenced=6`、`candidates=20000`，引用精确命中 |
| 不可读子目录（`chmod 000`） | HTTP 200，该分支被跳过、不计入 `total`；旧实现此场景返回 500 |
| `MaxScanEntries=100` | `total=100`、`truncated=true`、237 ms，截断后不再遍历剩余文件 |
| 并发巡检 4 × 8 = 32 次 | 全部 200；P50 1109–1111 ms、P95 1140–1620 ms、3.3–3.6 req/s |
| 内存 | 单实例 RSS 约 1.17–1.31 GB 后趋稳，主要来自并发扫描的 2 万条结果集与查询缓存 |

结论：

- 巡检已从"请求线程同步遍历 + 全表前缀查库"改为"线程池遍历 + 候选键分批查库"，2 万文件规模稳定在 1 秒内完成；
- 高并发巡检不具备横向扩展性（每次扫描都要遍历全量键），属于运维动作，调度上应串行、低频触发；上传/预览/下载链路不受影响；
- `Truncated=true` 必须当作"未扫完"处理，不能据此认定剩余文件安全。
