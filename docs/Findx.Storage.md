# 文件存储抽象（IFileStore / IFileStoreDriver）

面向"接入新后端（MinIO / OSS / 云盘）"的开发指南。日常调用只看第一节；要换后端看第二节。

## 一、两层结构与职责

| 层 | 类型 | 职责 | 不做什么 |
|---|---|---|---|
| 服务面 | `IFileStore`（`DefaultFileStore`） | 生成存储键、校验键、委托驱动器 | 不拼 URL、不判断业务权限 |
| 驱动面 | `IFileStoreDriver`（`FileSystemStoreDriver` / `MinioStoreDriver`） | 按 key 读写字节、返回 ETag/长度 | 不生成 key、不拼 URL、不做序列化 |

设计约束只有一条：**键只在一个地方产生**（`DefaultFileStore` 的 `BuildKey`）。任何调用方都不允许自己拼路径，否则对象存储（无目录、无重命名语义）接不上。

## 二、切换到 MinIO

### 1）引入组件包

```xml
<PackageReference Include="Findx.Extensions.Storage.Minio" Version="..." />
```

组件注册 `MinioStorageModule`（`ModuleLevel.Framework`，`Order = 20`），内部完成：

- 按 `Findx:Storage:Minio` 构建 `IMinioClient` 单例；
- 注册 `MinioStoreDriver`（`IFileStoreDriver`，`Name = Minio`）；
- 启动时按 `AutoCreateBucket` 检查/创建桶，失败只告警，不阻断启动。

### 2）配置

```json
{
  "Findx": {
    "Storage": {
      "Default": "Minio",
      "Minio": {
        "Endpoint": "minio.example.com:9000",
        "AccessKey": "",
        "SecretKey": "",
        "Bucket": "findx",
        "UseSsl": true,
        "Region": "",
        "AutoCreateBucket": true,
        "PresignExpirySeconds": 300,
        "RedirectPreview": false
      }
    }
  }
}
```

`Findx:Storage:Default` 决定 `IFileStore` 用哪个驱动器：配 `Minio` 走对象存储，配 `Folder` 或不配走本地目录。匹配顺序为「配置名 → `Folder` → 第一个已注册驱动器」。

`RedirectPreview` 默认关。开启后匿名预览（非 HTML/SVG 等危险类型）直接 `302` 到预签名地址，浏览器从桶上取图，应用不再转发字节；下载、鉴权读取仍走应用代理。代价是对象地址（含签名）会短暂出现在浏览器侧，有效期与 `PresignExpirySeconds` 一致，桶保持私有即可。

### 3）行为差异与注意点

| 项目 | Folder | MinIO |
|---|---|---|
| 键格式 | `{group}/yyyy/MM/dd/{guid}{ext}` | 同左（键由门面生成，与后端无关） |
| 读取 | 直接文件流 | 预签名地址 + HTTP 流式读取（私有桶，不在服务端缓存明文地址）；开 `RedirectPreview` 时预览改为 302 直连 |
| 上传 | 直接写文件 | 可定位流直接上传；不可定位流先落临时文件再上传，成功/失败都清理 |
| 覆盖写 | 同键覆盖 | 同键覆盖（S3 语义天然支持） |
| 目录原子性 | 依赖文件系统 | 无目录概念，只按前缀组织 |

因为键格式固定，**换后端不需要改任何业务代码，也不需要迁移键**——把历史文件按原 key 灌进桶即可（`SysFileInfo.Path` 就是 key）。

> 现状说明：MinIO 驱动目前只做到接口级与编译级验证（桶创建、预签名读取、`Range` 请求均未在真实桶上跑通），上线前需在测试桶做一次上传 / 读取 / 区间读取 / 枚举的连通性验证。

## 三、自研驱动器四步

1. **实现接口**：`IFileStoreDriver` + `IServiceNameAware`，`Name` 取 `FileStorageType` 里的枚举名。
2. **失败用返回值**：写入失败返回 `PutResult.Fail(key, reason)`（门面转成 `StoredFile.IsSuccess = false` + `Error`，业务方自行映射错误码）；读取不存在返回 `null`；删除不存在返回 `false`。不要抛自定义异常。
3. **注册**：`services.AddSingleton<IFileStoreDriver, XxxStoreDriver>()`，与 `Folder` 并存即可参与按名解析。
4. **配置**：`Findx:Storage:Default` 改成新驱动器的 `Name`。

参考实现：`components/Findx.Extensions.Storage.Minio/MinioStoreDriver.cs`（含非可定位流落临时文件、预签名流式读取、ETag 归一化、响应随流释放）。

## 四、从 `IFileStorage` 迁移的对照表

| 旧 | 新 |
|---|---|
| `IStorageFactory.Create(name)` | 构造注入 `IFileStore`（或显式解析指定驱动器） |
| `SaveFileAsync(fullPath, stream)` | `PutAsync(stream, new FilePutOptions { Group, Extension })` |
| `GetFileStreamAsync(path)` | `OpenReadAsync(key)`（键非法/不存在返回 `null`） |
| `DeleteFileAsync(path)` | `DeleteAsync(key)`（键非法返回 `false`） |
| `CopyFileAsync` / `RenameFileAsync` | 已移除：读原键 + 写新键 |
| `DeleteFilesAsync(pattern)` | 已移除：按通配符删整棵树对对象存储无意义，改由业务列出精确键逐个删 |
| `GetFileContentsAsync` | 已移除：文本读写交给调用方，存储层只传字节 |

`SysFileInfo.Path` 现在就是**存储键**；`FileUploadedEvent.FileKey` 与 `FilePath`（兼容保留）同为该键。

## 五、对外服务面

| 端点 | 鉴权 | 说明 |
|---|---|---|
| `POST /api/system/file/upload` | 是 | 返回 `Url`（键地址，供 `<img>`）、`DownloadUrl`（ID 端点）、`Thumbnail`（键地址） |
| `GET /api/system/file/{id}` | 是 | 按记录 Id 读取：按 `Findx:Storage:Access` 配置判定租户/机构（默认都校验），越权 404；`ETag`/`If-None-Match` → 304；`Range` → 206（驱动器实现 `IFileRangeReader` 时走真区间读取，否则降级整段 200）；HTML/SVG 强制下载 |
| `GET /api/system/file/{id}?download=true` | 是 | 附件下载 |
| `GET /api/system/file/preview/{**path}` | 否 | 历史键地址，受 `ServePrefixes` 白名单保护 |
| `GET /api/system/file/download/{**path}` | 否 | 同上，`attachment` 输出 |
| `GET /api/system/file/thumbnail/{**path}` | 否 | 同上，图片缩放；结果走 `ICache` 缓存（键 `findx:thumbnail:{key}:{width}:{etag}`，TTL 24h），命中 `If-None-Match` 直接 304，宽度收敛到 16–2048 |
| `GET /api/system/file-ops/orphan/scan` | 是 | 超级管理员。列出未被 `sys_file_records` / `sys_user_file` 引用、且超过保留期的键（不删除） |
| `POST /api/system/file-ops/orphan/clean` | 是 | 超级管理员。清理孤儿键，四重门：`Orphan:Enabled=true` + 请求显式 `confirm=true` + 仅系统生成键 + 单次 `MaxDelete` 限流 |

上传（含 `upload/base64`）统一返回 `FileUploadResult`：`FileId`（CLR `long`，JSON 输出为字符串，框架 `AspNetCoreModule` 默认注册 `LongStringJsonConverter`，宿主无需重复配置）、`Id`（同值字符串）、`Name` / `FileName`、`Path`（存储键）、`Size`（实际字节）、`Url`（匿名直链）、`DownloadUrl`（ID 端点）、`Thumbnail`（仅图片有值）。前端拿到即可直接渲染，不需要再拼任何路径。

#### 可见性校验配置（`Findx:Storage:Access`）

`{id}` 端点的**鉴权**（必须登录）由控制器特性固定，**授权范围**（能读哪些记录）可配：

```json
{
  "Findx": {
    "Storage": {
      "Access": {
        "ValidateTenant": true,
        "ValidateOrg": true
      }
    }
  }
}
```

| 键 | 默认 | 语义 |
|---|---|---|
| `ValidateTenant` | `true` | 是否校验租户隔离，关掉后不再比对 `TenantId`，适合单租户部署 |
| `ValidateOrg` | `true` | 是否校验机构（部门）隔离，关掉后有归属机构的文件不再限定本机构 |

两项都不配时与历史行为完全一致（都校验）。越权仍返回 `404`，不区分「无权限」与「不存在」。

**什么时候关 `ValidateOrg`**：一张业务单据的附件常由多个部门协作上传，若文件可见性本就以业务单据为准（能看单据就能看附件），文件侧再按机构过滤会制造「列表能看到缩略图、点下载却 404」的口径错位。此时置 `false` 交由业务侧负责，文件侧只保留租户边界。

`FileQueryService.GetByIdsAsync` 与按 Id 读取端点共用同一份配置，不会出现「回填得过、下载不过」。批量回填接口的 `user` 传 `null` 时本就不做过滤（业务侧已确认单据可见性），该行为不受此配置影响。

`POST /api/system/user-file/add` 的入参已从"前端自填 `Path`/`Length`/`ContentType`"改为 `FileId`，服务端按记录取键并做租户校验，前端不再参与路径拼接。

### 控制器与服务分层

控制器只负责端点定义、参数兜底与结果返回；业务实现统一放模块根项目的 `ServiceDefaults`，接口放 `Shared/ServiceDefaults`（与 `IAuthService`、`ICaptchaService` 一致），实现类打 `IScopeDependency` 自动注册。

| 类型 | 位置 | 职责 |
|---|---|---|
| `SysFileController` | WebAppApi/Controller | upload / upload-base64 / preview / download / thumbnail / `{id}` / delete / page；分页与列表的地址按记录 Id 实时构建，不再返回库内快照 |
| `SysFileOpsController` | WebAppApi/Controller | 孤儿巡检与清理（`api/system/file-ops`），仅超管 |
| `SysUserFileController` | WebAppApi/Controller | 用户文件空间端点：page / list / add / edit / delete |
| `IFileUploadService` / `FileUploadService` | Shared / 模块根 | 体积校验、图片缩放压缩（结果更大回退原图）、落库、结果组装；入参是流与元数据，与 HTTP 解耦 |
| `IUserFileService` / `UserFileService` | Shared / 模块根 | 用户空间增删改、文件夹同名、租户校验；`FillFileRefsAsync` 按 `FileId` 一次性批量补齐大小/类型/地址 |
| `IFileQueryService` / `FileQueryService` | Shared / 模块根 | 按文件 Id 集合批量取元数据与访问地址，保持传入顺序、过滤软删与不可见；业务存 `fileId` 数组/JSONB 时直接调用 |
| `IFileOrphanService` / `FileOrphanCleaner` | Shared / 模块根 | 孤儿巡检与清理，可被后台作业直接驱动 |
| `FileRecordService` | 模块根 | 记录删除 + 物理文件尽力删除 |
| `FileUrlBuilder` | 模块根 | Host 三种写法 + 请求协议补全，统一产出端点/记录/下载地址 |
| `FileContentService` | WebAppApi/Services | 元数据/流容错、Range 206、ETag/304、强制下载、302 直连、访问事件（返回 `IActionResult`） |
| `FileThumbnailService` | WebAppApi/Services | 缩略图 304、派生图缓存、宽度收敛（返回 `IActionResult`） |
| `FileAccessPolicy` | 模块根 | 租户+部门可见性、不安全内联类型、内容类型推断、Base64 解码（内容分发与查询服务共用） |

边界规则：`Findx.Module.EleAdminPlus.Shared` 只引用 `Findx.FreeSql`，不允许出现 `HttpContext`、`IFormFile`、`IActionResult` 等 ASP.NET 类型。因此内容分发/缩略图这类"返回 HTTP 响应"的服务必须留在 WebAppApi，其余下沉到模块根。

### 文件引用：业务只存 FileId

业务表（如客户资料相册）不要存 `Path`/`Url`/`Length`/`ContentType`，只存文件记录 Id：

- 单体字段用 `long`，多文件用 `jsonb` 存 id 数组（PostgreSQL 原生支持 GIN 与 `@>` 包含查询）；
- 读取时把 id 数组交给 `IFileQueryService.GetByIdsAsync(ids, HttpContext.User, HttpContext.Request.Scheme)`，一次 `IN` 查询 `sys_file_records`，返回 `FileRefDto`（`fileId`/`name`/`size`/`contentType`/`extension`/`url`/`downloadUrl`/`thumbnail`），顺序与传入一致；
- 传入 `user` 时按租户+部门过滤不可见记录（与 `GET /api/system/file/{id}` 口径一致），传 `null` 表示服务内部调用不做过滤；
- 地址由 `FileUrlBuilder` 现算，换域名、换网关前缀都不需要改库；软删或缺失的 id 会被跳过，业务侧按返回条数差自行决定占位或清理。

老数据回填见 `docs/sql/backfill_user_file_file_id.sql`（按 `path` 反查 `FileId`）。

实体 `SysFileInfo` 已删除 `Url` / `Thumbnail` / `DownloadUrl` 属性，`SysUserFileInfo` 已删除 `Length` / `ContentType` 属性，对应库列同步删除（脚本见 `docs/sql/drop_file_snapshot_columns.sql`）。删列顺序必须是「先发代码、再删列」，反过来旧代码会写不存在的列而报 `Unknown column`；`SysUserFileInfo.Path` 暂时保留，巡检仍按 `Path` 兜底未回填的历史行，地址一律由 `FileUrlBuilder` 现算，大小与类型一律由 `IFileQueryService` 回填。删列的 DDL 与前置条件见 `docs/sql/drop_file_snapshot_columns.sql`，需「停写稳定 ≥ 2 周 + 无外部读取 + 回填完成」后再执行；`sys_user_file.Path` 也仍保留写入，巡检已同时按 `Path`（历史兜底）与 `FileId`（新锚点）判定引用。

### 上传体积上限

`Findx:Storage:Upload:MaxSizeMb`（默认 `50`，单位 MB）：

- 业务校验：`SysFileController` 的 `upload` / `upload/base64` 两个端点都按该值判断，超限返回 `4401` + `选择的文件已超过{N}M限制!`；
- 框架限制：`EleAdminPlusFileModule` 同步把 `FormOptions.MultipartBodyLengthLimit` 与 `Kestrel.Limits.MaxRequestBodySize` 放宽到 **2 倍**（base64 文本约 4/3 膨胀 + multipart 边界开销）。只放宽不收紧：宿主已配置更大值时保留宿主值；
- 不改的话，超过 Kestrel 默认 30MB 的请求会在业务判断前被 413 拦掉，配置再大也没用；
- 启动时读取，改完需重启；多实例部署要各实例配置一致。

## 六、数据表

`sys_file_records` 在本次抽象里只改两处，其余字段不动：

| 字段 | 说明 |
|---|---|
| `Path` | 语义即存储键；新增索引 `idx_sys_file_records_path`（匿名键下载与按键查记录都会用到） |
| `Size` | 新增，字节长度，取写入存储后的实际大小（图片缩放/压缩后以此为准） |
| `Length` | 保留，改为由 `Size` 推导的 KB 值（向下取整，小于 1KB 为 0），旧前端与报表不用改 |

列表/分页 VO（`FileSimplifyDto`）同时返回 `Length`（KB）与 `Size`（字节）；前端展示体积用 `Size` + 本地格式化（B/KB/MB/GB），1KB 以下显示 `B`，避免出现 `0KB`。

升级脚本：`docs/sql/sys_file_records_size_index.sql`（MySQL / PostgreSQL 通用，含历史数据回填）。开了 `UseAutoSyncStructure` 只会补列，索引仍建议按脚本显式创建。

## 七、缩略图缓存

`thumbnail/{**path}` 不再每次重算缩放图，流程是：

1. `StatAsync` 取 `ETag`（本地驱动为"长度 + 最后修改时间"，MinIO 为对象 ETag）；
2. 若请求带 `If-None-Match` 且与当前 `ETag` 相同，直接 304，不读原图；
3. 缓存键 `findx:thumbnail:{key}:{width}:{etag}`，命中则直接回缓存字节；
4. 未命中则读原图 → 缩放（宽度 `Math.Clamp(width, 16, 2048)`）→ 写缓存，TTL 24 小时。

`ETag` 进入缓存键，意味着文件内容/修改时间一变就自然换键，旧缩略图靠 TTL 过期，不需要主动清理。多实例部署需使用共享缓存（如 Redis），单机 `ICache` 内存实现只在当前进程内有效。

## 八、孤儿文件巡检

对象存储与本地目录都会留下"写入成功但业务落库失败"的文件，`FileOrphanCleaner` 负责找出并清理：

| 配置 | 默认 | 说明 |
|---|---|---|
| `Findx:Storage:Orphan:Enabled` | `false` | 仅 `clean` 端点需要它；`scan` 随时可看 |
| `Findx:Storage:Orphan:Prefix` | `storage/default` | 巡检范围（按键前缀），默认排除头像目录 |
| `Findx:Storage:Orphan:RetentionDays` | `7` | 最后修改时间在保留期内的文件一律不算孤儿，给"已写入未落库"留缓冲 |
| `Findx:Storage:Orphan:MaxDelete` | `500` | 单次 `clean` 最多删除的数量，防误删雪崩 |
| `Findx:Storage:Orphan:ExcludePrefixes` | `storage/avatar` | 逗号分隔的排除前缀，这些目录由各自业务管理、永不巡检；`storage/avatar` 无论如何都不会被移除 |
| `Findx:Storage:Orphan:MaxScanEntries` | `200000` | 单次扫描最多枚举条数，命中即截断并在结果里标 `Truncated=true`，防止超大目录把内存与耗时打满 |

判定口径（**自动删除只碰系统生成键**）：

- 键必须符合 `{group}/yyyy/MM/dd/{32 位 hex}{ext}` 形态（`FileKeyValidator.IsGenerated`）。手工拷进目录、自定义子目录、业务自己命的文件名一律不进候选，哪怕没有被数据库引用；
- 先按本地规则筛出候选（系统生成键、未排除、超过保留期），再只把候选键分批（每批 500 条 `IN`）查 `sys_file_records.Path` 与 `sys_user_file.Path`：数据库只处理真实候选，内存占用与表规模无关；
- 驱动器需实现 `IFileKeyEnumerator`（`Folder` 递归枚举目录、`MinIO` 走 `ListObjectsEnumAsync` 流式枚举），未实现的驱动器视为"不支持巡检"；
- 本地目录枚举使用 `EnumerationOptions.IgnoreInaccessible`：遇到不可读子目录（权限不足、挂载异常）跳过该分支继续扫描，不会整次巡检 500；
- 枚举走 `FileSystemEnumerable`，长度/修改时间直接从目录项取得，避免"先列目录再逐个 `FileInfo`"的二次 stat；
- 扫描在线程池执行（`Task.Run`），不占用请求线程，接口响应期间线程池仍可处理其它请求；
- `storage/avatar/` 前缀**始终跳过**：头像键由头像更新逻辑维护（新键 + 删旧键），不参与巡检，避免误删仍在 `sys_user.Avatar` 中引用的头像；
- 建议按"先 `scan` 看数量 → 观察一段时间 → 再开 `Enabled`"的顺序灰度；真正删除还要请求里带 `confirm=true`，脚本误调用不会删任何东西。

`scan` / `clean` 返回字段：

| 字段 | 含义 |
|---|---|
| `Total` | 前缀下枚举到的文件总数（命中上限时等于 `MaxScanEntries`） |
| `Referenced` | **候选集合中**被数据库引用的数量（口径已从"全表前缀引用行数"收敛为"候选中的引用数"） |
| `Candidates` | 真正判定为孤儿的数量 |
| `CandidateBytes` | 孤儿候选总字节 |
| `Truncated` | 是否被 `MaxScanEntries` 截断，`true` 时本次结论只覆盖前 N 条 |
| `ElapsedMs` | 本次扫描耗时（毫秒） |
| `Deleted` / `Failed` | `clean` 的删除成功/失败数 |

> `Truncated=true` 只说明"没扫完"，不代表剩余文件都安全；调大 `MaxScanEntries` 或缩小巡检前缀后再判定。

## 九、回归探针宿主

`samples/Findx.FileProbeHost` 已加入 `Findx.ALL.sln`，用于脱离业务宿主实测上传/下载/缩略图/巡检：net10 + `EleAdminPlus.WebAppApi` 模块 + 本地 MySQL，`appsettings.json` 已内置独立库与 JWT 密钥。本地落盘目录 `samples/Findx.FileProbeHost/storage/` 已写入 `.gitignore`，不会进版本库。

随宿主提供两个脚本：`scripts/regress.py`（28 项端到端回归）、`scripts/loadtest.py`（6 场景并发压测）。回归与压测结果、环境与复现步骤见 [`Findx.Storage.LoadTest.md`](Findx.Storage.LoadTest.md)。

## 十、安全红线

- 键校验在门面层（`FileKeyValidator`）：拒绝空值、控制字符、绝对路径、盘符/协议、`.`/`..`、隐藏段。**不要绕过门面直接调驱动器**。
- 匿名键端点必须过 `FileServePathPolicy`（白名单前缀，默认 `storage`，配置键 `Findx:Storage:Folder:ServePrefixes`）。存储根与站点目录同处 `ContentRoot` 时，这是防止 `appsettings.json` 被匿名下载的唯一屏障。
- 预览对 `text/html`、`image/svg+xml`、`*/javascript`、`text/css` 强制 `attachment`，避免同源 XSS。
- 存储根固定为一个目录，键解析后必须落在根内；需要换盘就把 `DefaultFolder` 指过去，不存在越界开关。
- 对象存储的桶默认私有，读取一律服务端预签名；只有显式开启 `Findx:Storage:Minio:RedirectPreview` 时，预览才把短期预签名地址下发给浏览器（有效期 `PresignExpirySeconds`，默认 300 秒）。
