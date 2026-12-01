-- ============================================================
-- 工作流：任务操作记录表（转办 / 加签留痕）
--   MySQL 8.0+ / utf8mb4
--
--   背景：
--     转办与加签不结束任务，只改 flw_task_actor 的参与者，因此 flw_task_his 里
--     没有「谁把任务转给了谁」的记录，审批追溯断链。本表只追加不修改，补齐这条链路。
--
--   列定义说明（不要按直觉改）：
--     1. 与 flw_task_his 保持同一套类型口径：字符串 varchar(255)、时间 datetime(3)、租户 varchar(255)。
--     2. FlwTaskAction 在库里是 MySQL enum（FreeSql 的默认映射），不是 int。
--        写成 int 会导致写入按序号落库、读出对不上，必须用同一份枚举值。
--     3. 主键由 IKeyGenerator<long>（雪花）在插入前生成，不使用数据库自增。
--     4. 列注释与实体 XML 文档逐字一致，这样开发环境开着 UseAutoSyncStructure 时
--        不会反复生成 COMMENT 变更语句（本文件由 FreeSql 的 CodeFirst 输出对齐过）。
--
--   部署前置条件：
--     宿主若 UseAutoSyncStructure = false（生产环境即如此），必须先执行本脚本，
--     否则转办/加签的留痕会写失败。代码侧已做降级（TryAddOperationAsync）：
--     留痕失败只记一次错误日志，不会让已生效的转办动作回滚。
--
--   评论说明：
--     审批评论也写本表（Action = Comment），与转办/加签等共用一张「过程动作」表，
--     已有环境升级请执行 workflow_action_comment.sql（补枚举值）。
--
--   后续变更提醒：
--     若 FlwTaskAction 增加枚举成员，需同步 ALTER 本表与 flw_task_his 的 Action 列，例如：
--       ALTER TABLE `flw_task_operation`
--         MODIFY `Action` enum('Agree','Reject','Revoke','Transfer','AddSign','ReduceSign','Jump','AutoComplete','Comment','新成员') NOT NULL;
-- ============================================================

CREATE TABLE IF NOT EXISTS `flw_task_operation`
(
    `Id`              BIGINT(20)   NOT NULL COMMENT '获取或设置 编号',
    `InstanceId`      BIGINT(20)   NOT NULL COMMENT '流程实例ID',
    `TaskId`          BIGINT(20)   NOT NULL COMMENT '任务ID（被操作的活动任务）',
    `TaskKey`         VARCHAR(255)          DEFAULT NULL COMMENT '节点 key',
    `TaskName`        VARCHAR(255)          DEFAULT NULL COMMENT '节点名称',
    `Action`          ENUM('Agree','Reject','Revoke','Transfer','AddSign','ReduceSign','Jump','AutoComplete','Comment') NOT NULL COMMENT '动作：转办 / 加签 / 减签',
    `OperatorId`      VARCHAR(255)          DEFAULT NULL COMMENT '操作人ID',
    `OperatorName`    VARCHAR(255)          DEFAULT NULL COMMENT '操作人名称',
    `TargetActorId`   VARCHAR(255)          DEFAULT NULL COMMENT '目标参与者ID（转办为目标用户；加签为逗号分隔的人员ID）',
    `TargetActorName` VARCHAR(255)          DEFAULT NULL COMMENT '目标参与者名称（转办为目标用户；加签为逗号分隔的人员名称）',
    `Comment`         VARCHAR(255)          DEFAULT NULL COMMENT '说明',
    `TenantId`        VARCHAR(255)          DEFAULT NULL COMMENT '租户',
    `Creator`         VARCHAR(255)          DEFAULT NULL COMMENT '创建人',
    `CreatorId`       BIGINT(20)            DEFAULT NULL COMMENT '创建人Id',
    `CreatedTime`     DATETIME(3)           DEFAULT NULL COMMENT '创建时间',
    `LastUpdater`     VARCHAR(255)          DEFAULT NULL COMMENT '更新人',
    `LastUpdaterId`   BIGINT(20)            DEFAULT NULL COMMENT '更新人Id',
    `LastUpdatedTime` DATETIME(3)           DEFAULT NULL COMMENT '更新时间',
    PRIMARY KEY (`Id`),
    INDEX `idx_flw_task_operation_instance` (`InstanceId`),
    INDEX `idx_flw_task_operation_task` (`TaskId`)
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COMMENT = '任务操作记录：转办 / 加签 / 减签 / 评论这类「不结束任务」的动作用';

-- 执行后自检（应返回 1）
-- SELECT COUNT(*) FROM information_schema.tables
--  WHERE table_schema = DATABASE() AND table_name = 'flw_task_operation';
