# 文件服务前端接入指南（PC / 移动）

> 适用：BunSmart ERP 的 PC 端（`frontend`）与移动端（`mobile`），消费 Findx `EleAdminPlus` 文件模块。  
> 依据：`modules/Findx.Module.EleAdminPlus.WebAppApi/Controller/SysFileController.cs`、`Dtos/File/FileUploadResult.cs`。  
> 结论先行：已在探针宿主实测跑通（上传 / 图片缩放压缩 / 缩略图 / 鉴权下载 / Range / 路径穿越拦截），可以直接接入。  
> 接入只需记住三件事：「下载必须带令牌」「`fileId`/`size` 是字符串」「分页参数叫 `pageNo`/`pageSize`」。

---

## 一、接入前必须确认的部署前提

| 项     | 要求                                                                                                                              | 不满足的后果                                                            |
| ----- | ------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------- |
| 数据库脚本 | 执行 `docs/sql/sys_file_records_size_index.sql`（加 `Size` 列 + 回填 + `Path` 索引）                                                      | 插入报列不存在，上传直接失败                                                    |
| 存储根   | `Findx:Storage:Folder:DefaultFolder` 指向可写目录（默认 ContentRoot）                                                                     | 写入失败返回 `storage.put.error`                                        |
| 白名单   | `Findx:Storage:Folder:ServePrefixes` 至少包含 `storage`                                                                             | `<img>` 取图 404                                                    |
| 对外域名  | `Findx:Storage:Folder:Host` 三种写法都兼容：`https://erp.example.com`、`//erp.example.com`、`erp.example.com:80`。裸主机/协议相对会按**当前请求协议**自动补齐 | 不配时回落 `//host:port`；App 端建议显式配 `https://` 绝对地址，避免内网 http 被补成 http |
| 图片处理  | `Findx:Storage:Image` 未配置时不压缩/不缩放，按原图存                                                                                          | 与文档预期体积不一致                                                        |

---

## 二、上传契约

### 1）接口

| 接口                               | 方法   | 入参                                                          | 说明                                                                                                           |
| -------------------------------- | ---- | ----------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------ |
| `/api/system/file/upload`        | POST | multipart：`file`（必填）、`fileType`、`fileTypeId`、`fileTypeName` | 单文件，上限可配（`Findx:Storage:Upload:MaxSizeMb`，默认 50MB）；图片按配置缩放/压缩                                                |
| `/api/system/file/upload/base64` | POST | **multipart/form-data**：`Base64`、`FileName`（可选）、`FileType`  | Base64 直传（`data:image/png;base64,...` 前缀可带可不带），同样受配置上限约束（默认 50MB）；**用 JSON 提交会报 `Base64 field is required`** |

### 2）返回结构

`data` 为 `FileUploadResult`：

```json
{
  "fileId": "1234567890123",
  "id": "1234567890123",
  "name": "产品图.png",
  "fileName": "产品图.png",
  "path": "storage/default/2026/12/03/9f3c2a...e1.png",
  "size": "20480",
  "url": "https://erp.example.com/api/system/file/preview/storage/default/2026/12/03/9f3c2a...e1.png",
  "downloadUrl": "https://erp.example.com/api/system/file/1234567890123?download=true",
  "thumbnail": "https://erp.example.com/api/system/file/thumbnail/storage/default/2026/12/03/9f3c2a...e1.png"
}
```

### 3）字段语义

| 字段              | 用途                           | 注意                                                                                                               |
| --------------- | ---------------------------- | ---------------------------------------------------------------------------------------------------------------- |
| `fileId` / `id` | 记录主键，关联业务、按 ID 读取            | **框架已默认注册 `LongStringJsonConverter`**（`AspNetCoreModule`，宿主重复注册会被忽略），所以始终是字符串；前端一律按字符串透传，只有展示体积时才 `Number(size)` |
| `path`          | 存储键，落库用                      | 不要拿去拼 URL；`url` 已经是拼好的                                                                                           |
| `name`          | 原始文件名                        | 展示、下载保存名                                                                                                         |
| `size`          | 实际写入存储的字节数（图片为缩放/压缩后）        | 不是原图大小                                                                                                           |
| `url`           | 匿名预览直链，给 `<img>` / `<a>`     | 不能带令牌，依赖 `ServePrefixes` 白名单                                                                                     |
| `thumbnail`     | 缩略图地址，**仅图片返回该字段，非图片整个字段缺失** | 追加 `?width=200`（默认 200，范围 16–2048）；前端判空回落 `url`                                                                  |
| `downloadUrl`   | 鉴权下载地址                       | 必须带 `Authorization` 请求，直接 `href` 会 401                                                                           |

---

### 4）分页查询（文件列表）

`GET /api/system/file/page?pageNo=1&pageSize=20`：

- 参数名是 **`pageNo` / `pageSize`**，不是 `page` / `limit`（传后者会被忽略，返回默认页）；
- 默认值 `1 / 20`（已修正，之前是 `0 / 0` 会一次捞全表）；
- 返回 `data.totalRows` 也是字符串（Long 转字符串），前端做 `Number(totalRows)` 再喂分页组件；
- 列表项字段：`id`、`name`、`path`、`length`（KB，向下取整，小于 1KB 为 0）、**`size`（字节，新增，前端展示用这个）**、`url`、`downloadUrl`、`thumbnail`（仅图片）、`contentType`、`createdTime`。

---

### 5）体积显示（前端计算，后端不再做 KB 截断）

后端列表 VO 已补 `Size`（字节）字段，`length` 仅为兼容旧前端保留（`Size/1024` 向下取整，小于 1KB 为 0）。体积展示一律用 `size` 在前端格式化，1KB 以下显示 `B`：

```js
// frontend/src/utils/file.js
export function formatFileSize(size) {
  const n = Number(size);
  if (!Number.isFinite(n) || n <= 0) return '0 B';
  if (n < 1024) return `${n} B`;
  if (n < 1024 ** 2) return `${(n / 1024).toFixed(n < 10240 ? 1 : 0)} KB`;
  if (n < 1024 ** 3) return `${(n / 1024 ** 2).toFixed(n < 10 * 1024 ** 2 ? 1 : 0)} MB`;
  return `${(n / 1024 ** 3).toFixed(2)} GB`;
}
```

移动端同名函数放 `mobile/src/utils/file.ts`（同样 `Number(size)` 入参），九宫格/附件行统一调用，避免 0KB。

---

## 三、三类地址与鉴权矩阵

| 地址                               | 鉴权 | 查库 | 适用                   |
| -------------------------------- | -- | -- | -------------------- |
| `url` / `preview/{**path}`       | 否  | 否  | 图片、<img> 列表、无需留痕的预览  |
| `thumbnail/{**path}?width=`      | 否  | 否  | 列表小图、九宫格             |
| `downloadUrl` / `GET /file/{id}` | 是  | 是  | 下载、敏感文件、需要审计的访问、断点续传 |

`preview` 与 `thumbnail` 都带 `Cache-Control: public, max-age=31536000, immutable` + `ETag`，内容按键不可变，浏览器重复访问基本不回源。

---

## 四、PC 端接入

### 1）API 层

`src/api/system/file/index.js` 的 `uploadFile` / `uploadBase64File` 已直接返回 `data`，无需改签名；新增调用方按上面的字段取值即可。

### 2）上传组件映射

`CommonUpload` 上传成功后建议按下表落到列表项，`FileUpload` 再把它序列化进业务字段：

| 列表项字段                                      | 取值                                                       |
| ------------------------------------------ | -------------------------------------------------------- |
| `url`                                      | `res.url`                                                |
| `thumbnail`                                | `res.thumbnail ? res.thumbnail + '?width=200' : res.url` |
| `fileId` / `path` / `downloadUrl` / `size` | 同名字段                                                     |

业务字段建议结构（字符串 JSON）：

```json
{ "url": "...", "name": "...", "fileId": "...", "path": "...", "downloadUrl": "...", "thumbnail": "..." }
```

老数据只有 `url` / `name`，读取时缺失字段回落 `url`，**不要做强制校验**。

### 3）下载

`downloadUrl` 需要令牌，统一走 axios blob：

```js
const res = await request.get(url, { responseType: 'blob' });
const link = document.createElement('a');
link.href = URL.createObjectURL(res.data);
link.download = name;
link.click();
URL.revokeObjectURL(link.href);
```

列表里的下载按钮不要再写 `href` / `target="_blank"`。

### 4）文件选择器（我的文件）

`FilePicker` 调 `POST /system/user-file` 时必须改为：

```js
await addUserFile({ name: data.name, isDirectory: 0, parentId, fileId: data.fileId });
```

`path` / `length` / `contentType` 已从入参移除，继续传会被忽略且文件关联不上。

---

## 五、移动端接入

### 1）上传

`wd-upload` 的 `action` 仍是 `{API_BASE_URL}/system/file/upload`，`header` 带 `Authorization`。  
响应解析要点：`file.response` 是**整个响应体**，取 `body.data` 后：

- 回写 `file.url = data.url`
- 列表小图 `file.thumb = data.thumbnail ? data.thumbnail + '?width=200' : data.url`
- 业务字段仍存 `url`（数组/JSON 字符串按字段现状），如需 Id 再附带 `fileId`

### 2）下载

- H5：`fetch(url, { headers: { Authorization: token } })` → `blob` → `<a download>`；
- App / 小程序：`uni.downloadFile({ url, header: { Authorization: token } })` → `uni.openDocument`；
- 不要把 `downloadUrl` 直接交给 `window.open` 或 `<a>`。

### 3）展示

- 列表九宫格：`thumbnail?width=200`；
- 详情大图：原图 `url`；
- 两者都是匿名地址，页面无需注入令牌。

---

## 六、错误码与排查

| 返回                         | 含义                          | 排查                                                   |
| -------------------------- | --------------------------- | ---------------------------------------------------- |
| `4401` + "请选择文件!"          | 未取到文件或空文件                   | 表单字段名是否为 `file`                                      |
| `4401` + "选择的文件已超过{N}M限制!" | 超过当前配置上限（N 为配置值）            | 前端压缩，或改 `Findx:Storage:Upload:MaxSizeMb` 后重启（不要再改代码） |
| `storage.put.error`        | 存储写入失败，`msg` 带原因            | `DefaultFolder` 权限、磁盘空间、对象存储连通性、图片解码失败               |
| `401`                      | 下载未带令牌                      | `downloadUrl` 是否走了 blob/downloadFile                 |
| `404`                      | 按 ID 读取：不存在、越权（租户/部门不符）、键非法 | 确认登录租户与文件归属部门                                        |
| 图片 404                     | 键不在 `ServePrefixes` 白名单     | 配置是否仍包含 `storage`                                    |

---

## 七、接入验收清单

- [ ] 普通文件上传成功，`data.path` 形如 `storage/default/yyyy/MM/dd/xxx.ext`；
- [ ] 图片上传后 `data.url` 可直接 `<img>` 显示，`data.thumbnail` 加 `width=200` 可显示；
- [ ] `data.size` 与落盘文件大小一致（图片为压缩后的大小）；
- [ ] 刷新页面后业务字段能还原附件（老数据仅有 `url` 也可显示）；
- [ ] PC 下载、移动 H5 下载、移动 App 下载三条路径都不 401；
- [ ] `FilePicker` 上传后"我的文件"能查到记录，`Path` 非空；
- [ ] 超过配置上限的文件返回 `4401`（提示里的 N 与配置一致），不是 413/500；上限内的大文件（如 40MB）能正常上传；
- [ ] 图片处理失败（损坏文件）返回 `storage.put.error`，不是 500；
- [ ] 文件列表用 `pageNo`/`pageSize` 传参，翻页/每页条数生效（`totalRows` 先 `Number()`）；
- [ ] 非图片附件不因缺 `thumbnail` 字段报错；
- [ ] 列表体积用 `formatFileSize(Number(size))`，1KB 以下显示 B 而不是 0KB；
- [ ] `Host` 配绝对/协议相对/裸主机三种写法，返回的 `url` 都是带协议的合法绝对地址（无反斜杠）。

---

## 八、已知风险（接入前需业务侧确认）

| # | 风险                                      | 影响                                                     | 建议                                                                   |
| - | --------------------------------------- | ------------------------------------------------------ | -------------------------------------------------------------------- |
| 1 | 框架默认把 **所有 `long` 字段**序列化为字符串（不只是雪花 ID） | 其它业务接口的分页 `totalRows`、long 外键也会变字符串，前端做算术前要 `Number()` | 属统一契约；接入时统一按字符串透传，只有展示/计算时转换                                         |
| 2 | 列表 `length` 仍为 `Size/1024` 向下取整（兼容旧前端）  | 直接显示 `length` 时小于 1KB 为 0KB                            | 列表 VO 已补 `size`（字节），前端用 `formatFileSize(Number(size))`；`length` 不要再用 |
| 3 | `Host` 未配置时回落 `//host:port`，按请求协议补齐     | 内网 http 请求会生成 http 地址；App 端跨协议可能受限                     | 生产显式配 `https://` 绝对地址                                                |
| 4 | 匿名片键直链（`preview` / `thumbnail`）仍在       | 键泄漏即可读图（仅限 `ServePrefixes` 白名单内）                       | 依赖白名单；敏感场景后续换签名地址                                                    |
| 5 | 图片处理按配置开启（压缩 + 1600 宽缩放）                | 已高度压缩的图重编码可能变大 → **已加回退：处理结果更大时存原图**                   | 生产按需配置 `Findx:Storage:Image`，开启前用小图/大图各测一次                           |
| 6 | `ContentType` 以客户端上传为准                  | 可伪造，影响内联/下载判定                                          | 服务端已按扩展名兜底，危险类型强制 `attachment`                                       |
| 7 | MinIO 驱动未真机验证                           | 切对象存储后 302/预签名/Range 行为未知                              | 上线前在测试桶跑通上传、预览、区间读取、枚举                                               |

## 九、实测记录（2026-12-03，探针宿主）

环境：`samples/Findx.FileProbeHost`（net10 + EleAdminPlus 模块 + MySQL `findx_fileprobe`，端口 8899，手工 HS256 JWT）。

| 用例                                  | 结果                                                                 |
| ----------------------------------- | ------------------------------------------------------------------ |
| 70B 小 PNG 上传                        | 200，`path` / `url` / `downloadUrl` / `thumbnail` 齐全                |
| 1.6MB 噪声 PNG                        | 处理结果比原图大 → 回退存原图，`size=1621158`                                    |
| 655KB JPEG                          | 同上回退原图，`size=655436`                                               |
| 3200×1200 / 11.5MB PNG              | 缩放到 1600×600，落盘 2.66MB（缩放 + 压缩生效）                                  |
| 200 宽缩略图                            | 200，`image/png`，62KB；带 `If-None-Match` 返回 304                      |
| 匿名 `preview`                        | 200，`Cache-Control: public, max-age=31536000, immutable` + `ETag`  |
| 无令牌 `GET /file/{id}`                | 401；带令牌 200；`If-None-Match` 304；`Range` 206                        |
| txt 上传                              | 200，无 `thumbnail` 字段，下载返回 `attachment` + `nosniff`                 |
| Base64（multipart）                   | 200；改用 JSON 提交报 `Base64 field is required`                         |
| 路径穿越（`../appsettings.json` 等 4 种）   | 全部 404                                                             |
| 分页 `pageNo=2&pageSize=3`            | 返回 3 条，`totalRows=10`                                              |
| 孤儿扫描                                | `total=10 / referenced=10 / candidates=0`                          |
| 宿主**不注册** `LongStringJsonConverter` | `fileId` / `size` 仍为字符串（框架 `AspNetCoreModule` 兜底）                  |
| Host 配 `127.0.0.1:8899`（无协议）        | `url` 自动补成 `http://127.0.0.1:8899/...`                             |
| Host 配 `//127.0.0.1:8899`（协议相对）     | 按请求协议补成 `http://127.0.0.1:8899/...`                                |
| 列表小文件（26B）                          | `length="0"`、`size="26"`，前端可显示 `26 B`                              |
| 默认 50MB 上限：40MB / 60MB              | 40MB 上传 200（旧实现在 Kestrel 30MB 就 413），60MB 返回 `4401 选择的文件已超过50M限制!` |
| 改 `MaxSizeMb=10` 后：12MB / 9MB       | 12MB 返回 `4401 超过10M限制!`，9MB 上传成功                                   |

实测暴露并已修的问题：`DefaultFolder` 空串、`IsImage` 扩展名带点、`Url` 指向裸键、图片处理变大不回退、分页默认 `0/0`。

---

## 十、相关文档

- 存储抽象与驱动器：[`Findx.Storage.md`](Findx.Storage.md)
- 框架总览「文件存储」章节：[`Findx.md`](Findx.md)
- 数据库脚本：[`sql/sys_file_records_size_index.sql`](sql/sys_file_records_size_index.sql)
