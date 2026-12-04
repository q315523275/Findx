-- 老数据回填：sys_user_file.file_id 由 path 反查 sys_file_records.id
-- 同一 path 可能对应多条记录（重复上传），统一取 id 最大（最新）的一条
-- 软删记录不参与回填；文件夹行（is_directory = 1）跳过
-- 先跑校验，再跑更新；建议先在从库/备份库验证行数

-- 0) 回填前：缺 file_id 的文件行数量
select count(*) from sys_user_file where file_id is null and is_directory = 0;

-- 1) 回填前的快照，便于对比
--    select uf.id, uf.path, f.id as file_id from sys_user_file uf
--    join (select path, max(id) as id from sys_file_records where is_deleted = 0 group by path) f
--      on f.path = uf.path
--    where uf.file_id is null and uf.is_directory = 0;

-- 2) MySQL 8
-- update sys_user_file uf
--   join (select path, max(id) as id from sys_file_records where is_deleted = 0 group by path) f
--     on f.path = uf.path
--    set uf.file_id = f.id
--  where uf.file_id is null and uf.is_directory = 0;

-- 3) PostgreSQL
-- update sys_user_file uf
--    set file_id = s.id
--   from (select distinct on (path) path, id
--           from sys_file_records
--          where is_deleted = false
--          order by path, id desc) s
--  where uf.file_id is null
--    and uf.is_directory = 0
--    and uf.path = s.path;

-- 4) 回填后：仍缺 file_id 的行（物理文件已丢失或记录已删，需要人工确认）
select count(*) from sys_user_file where file_id is null and is_directory = 0;
