-- ============================================================
-- 工作流：任务参与者增加「来源」列
--   MySQL 8.0+ / utf8mb4
--
--   背景：
--     减签的语义是「撤销并加签」，不是修改流程预设的审批人。
--     主流审批产品（飞书、钉钉等）的减签只作用于「并加签」进来的人员，
--     前加签 / 后加签不支持减签，流程设计时固定设定的审批人也不开放减签入口。
--
--   为什么必须加这一列：
--     预设审批人与加签人员都用同一个 Creator/CreatorId（都是实例操作人），
--     转办产生的人同样有操作人，仅靠现有字段无法区分来源。
--     不加标记就无法在办理环节可靠拦住「减掉预设审批人」，
--     而误减会直接篡改审批链、且事后无法从数据上追溯是谁被悄悄移出。
--
--   取值：
--     Preset          流程预设（不可减签）
--     ConcurrencySign 并加签（可减签撤销）
--
--   存量数据：
--     已有行一律落入 DEFAULT 'Preset'，即按「不可减」处理。
--     历史加签没有留来源，保守按预设对待，避免误放开减签权限。
--
--   幂等性：
--     通过 information_schema 判断列是否存在，可重复执行。
--     脚本使用 MySQL 用户变量（@ddl）+ PREPARE；用程序化客户端执行时，
--     连接串需 AllowUserVariables=true，否则 @ddl 会被当成 SQL 参数。
--
--   执行方式：
--     必须作为一个整体在同一会话内执行（mysql 命令行 source、或 GUI 里整段运行）。
--     若把语句逐条拆分执行，@ddl 是会话级变量，PREPARE 会读到 NULL。
-- ============================================================

SET @ddl = (
    SELECT IF(
        COUNT(*) = 0,
        'ALTER TABLE `flw_task_actor` ADD `Source` ENUM(''Preset'',''ConcurrencySign'') NOT NULL DEFAULT ''Preset'' COMMENT ''参与者来源（流程预设 / 并加签）''',
        'SELECT ''flw_task_actor.Source 已存在，跳过'' AS skipped'
    )
    FROM information_schema.columns
    WHERE table_schema = DATABASE()
      AND table_name = 'flw_task_actor'
      AND column_name = 'Source'
);
PREPARE stmt FROM @ddl;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- 执行后自检（应返回 1）
-- SELECT COUNT(*) FROM information_schema.columns
--  WHERE table_schema = DATABASE() AND table_name = 'flw_task_actor' AND column_name = 'Source';
