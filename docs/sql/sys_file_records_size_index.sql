-- sys_file_records：补字节长度列 + Path 索引
-- 适用 MySQL 5.7+ / PostgreSQL 12+；重复执行前请先确认列与索引是否已存在
-- Size：写入存储后的实际字节数（图片缩放/压缩后以此为准）；Length 为由 Size 推导的 KB 值

ALTER TABLE sys_file_records ADD COLUMN Size BIGINT NOT NULL DEFAULT 0;

UPDATE sys_file_records SET Size = Length * 1024 WHERE Size = 0 AND Length > 0;

CREATE INDEX idx_sys_file_records_path ON sys_file_records (Path);
