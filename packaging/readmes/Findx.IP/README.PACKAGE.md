# Findx.IP

基于 IP2Region 的离线 IP 归属地查询组件：纯离线、无需联网；`ip2region.xdb` 数据文件已内置在包内。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：IP2Region.Net 3.0.2
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.IP
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 IpGeolocationModule
```

```csharp
public class GeoService(IIpGeolocation ipGeolocation)
{
    public string Locate(string ip) => ipGeolocation.GetLocationTextByIp(ip);
}
```

## 主要能力

- 单个 / 批量查询 IP 归属地文本与结构化 `IpGeolocationVo`（国家、省份、城市、区县、经纬度、运营商）
- 启动时以 `CachePolicy.Content` 全量加载 xdb 到内存，离线查询最快
- 替换核心包默认的 `NullIpGeolocation`（未引入本包时调用会抛 `NotImplementedException`）

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.IP.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
