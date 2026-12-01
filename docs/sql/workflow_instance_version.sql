-- ============================================================
-- 工作流：流程实例乐观锁版本列
--   MySQL 8.0+ / utf8mb4
--
--   背景：
--     FlwInstanceInfo 增加了 Version 列并标记 [Column(IsVersion = true)]，
--     FreeSql 会把它带进 UPDATE 的 WHERE 条件，用于发现「同一实例被并发写」。
--
--   为什么必须执行：
--     生产环境 UseAutoSyncStructure = false，FreeSql 不会自动补列；
--     而实体已包含该字段，任何查询实例的 SELECT 都会带上 Version，
--     列不存在时会直接报 Unknown column 'Version'，
--     影响面是「审批中心全部列表与面板」而不只是写操作。
--
--   幂等性：
--     通过 information_schema 判断列是否存在，可重复执行。
--     脚本使用了 MySQL 用户变量（@ddl）+ PREPARE，mysql 命令行与常见 GUI 默认支持；
--     若用程序化客户端执行（如 MySqlConnector），连接串需 AllowUserVariables=true，
--     否则客户端会把 @ddl 误判为 SQL 参数。
--
--   上线顺序（两步都要做）：
--     1) 本脚本            → flw_instance.Version
--     2) workflow_task_operation.sql → flw_task_operation
--     反过来也行，但两步都完成前不要发布新版本代码。
--
--   注意：
--     加列只解决「字段存在」。写入侧不需要手工比对版本号：
--     FreeSql 对 IsVersion 字段会自动生成
--       SET `Version` = ifnull(`Version`, 0) + 1 ... WHERE `Version` = 旧值
--     冲突（影响 0 行）时抛 DbUpdateVersionException，
--     已在 FlwSession 统一翻译成「该流程已被其他人处理，请刷新后重试」。
-- ============================================================

SET @ddl = (
    SELECT IF(
        COUNT(*) = 0,
        'ALTER TABLE `flw_instance` ADD `Version` INT(11) NOT NULL DEFAULT 0 COMMENT ''版本号''',
        'SELECT ''flw_instance.Version 已存在，跳过'' AS skipped'
    )
    FROM information_schema.columns
    WHERE table_schema = DATABASE()
      AND table_name = 'flw_instance'
      AND column_name = 'Version'
);
PREPARE stmt FROM @ddl;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- 执行后自检（应返回 1）
-- SELECT COUNT(*) FROM information_schema.columns
--  WHERE table_schema = DATABASE() AND table_name = 'flw_instance' AND column_name = 'Version';
