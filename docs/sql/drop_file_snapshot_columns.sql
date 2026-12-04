-- 删除冗余快照列（实体属性已先删除，列不存在则插入自然不再写它）
--
-- 发布顺序（不能反）：先发代码，再删列。
--   反过来（先删列、旧代码还在跑）会让旧代码 insert 不存在的列，
--   报 "Unknown column 'Url' in 'field list'"。
--   停机/单实例发布时两者一起做也等价。
--
-- 执行前：备份 sys_file_records、sys_user_file；确认没有外部报表/BI 直连读这些列。
-- MySQL 8 的 drop column 一般是 INSTANT 元数据操作（秒级），大表也可以直接跑；
-- PostgreSQL 需要重写表，大表建议在低峰窗口执行。
-- 生产 AutoSyncStructure 保持关闭；实测它不会把已删的列加回来，但关闭更稳妥。

-- ---------- 备份示例 ----------
-- mysqldump -uroot -p findx_fileprobe > /tmp/before_drop.sql
-- pg_dump -Fc findx > /tmp/before_drop.dump

-- ---------- MySQL 8 ----------
-- alter table sys_file_records drop column Url, drop column Thumbnail, drop column DownloadUrl;
-- alter table sys_user_file drop column Length, drop column ContentType;
-- 路径列留到下一阶段（巡检仍按 Path 兜底老数据，回填完成后再删）：
-- alter table sys_user_file drop column Path;

-- ---------- PostgreSQL ----------
-- alter table sys_file_records drop column if exists url, drop column if exists thumbnail, drop column if exists download_url;
-- alter table sys_user_file drop column if exists length, drop column if exists content_type;
-- alter table sys_user_file drop column if exists path;

-- ---------- 执行后校验 ----------
-- select * from information_schema.columns
--  where table_name in ('sys_file_records', 'sys_user_file')
--    and column_name in ('Url', 'Thumbnail', 'DownloadUrl', 'Length', 'ContentType');
-- 预期：0 行
