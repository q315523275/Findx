-- ============================================================
-- 工作流：操作记录表支持「评论」类型（增量脚本）
--   MySQL 8.0+
--
--   背景：
--     评论原先写在 flw_instance.variable 的 __comments__ 里，引擎每次推进都会整列覆盖变量，
--     评论必丢。现改为复用 flw_task_operation（过程动作表），用 Action = Comment 区分类型，
--     不再单独建评论表。
--
--   涉及两张表的 Action 枚举（FlwTaskAction 是共享枚举，值必须一致）：
--     flw_task_operation.Action —— 新增 Comment
--     flw_task_his.Action       —— 同步新增 Comment（评论本身不写这张表，仅保持枚举一致，
--                                 否则开发环境开自动同步会反复生成 MODIFY）
--
--   幂等性：
--     MODIFY 与 COMMENT 都是重设目标状态，可重复执行。
--
--   执行顺序：
--     已有环境：先执行本脚本，再发布新版本代码；
--     全新环境：直接执行 workflow_task_operation.sql（其中枚举已含 Comment），本脚本无需执行。
-- ============================================================

ALTER TABLE `flw_task_operation`
    MODIFY `Action` ENUM('Agree','Reject','Revoke','Transfer','AddSign','ReduceSign','Jump','AutoComplete','Comment') NOT NULL COMMENT '动作：转办 / 加签 / 减签';

ALTER TABLE `flw_task_operation`
    COMMENT = '任务操作记录：转办 / 加签 / 减签 / 评论这类「不结束任务」的动作用';

ALTER TABLE `flw_task_his`
    MODIFY `Action` ENUM('Agree','Reject','Revoke','Transfer','AddSign','ReduceSign','Jump','AutoComplete','Comment') NOT NULL COMMENT '处理动作';

-- 执行后自检（两行都应包含 Comment）
-- SELECT table_name, column_type FROM information_schema.columns
--  WHERE table_schema = DATABASE() AND column_name = 'Action'
--    AND table_name IN ('flw_task_operation', 'flw_task_his');
