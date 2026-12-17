USE trace_db;
GO
SET STATISTICS IO ON;
SET STATISTICS TIME ON;

PRINT '===== 1. 正查：SN 全流程 =====';
-- 输入一个 SN，返回它走过的所有工位（按时间排序）
SELECT station, line_no, result, device_no, created_at
FROM dbo.station_log
WHERE sn_no = 'SN000012345'
ORDER BY created_at;

PRINT '===== 2. 反查：工单 WO000005 的所有 SN =====';
-- 工单号 → 该工单下的所有 SN
SELECT s.sn_no
FROM dbo.sn s
JOIN dbo.work_order w ON w.id = s.order_id
WHERE w.order_no = 'WO000005';

PRINT '===== 3. 反查（带条件）：WO000005 + 工位 OP01 失败 =====';
-- 受影响 SN：某工单里在 OP01 失败过的 SN
SELECT s.sn_no
FROM dbo.sn s
JOIN dbo.work_order w ON w.id = s.order_id
JOIN dbo.station_log l ON l.sn_no = s.sn_no
WHERE w.order_no = 'WO000005'
  AND l.station = 'OP01'
  AND l.result = 0;

PRINT '===== 4. 某工位所有不良 SN（跨工单）=====';
SELECT sn_no, created_at
FROM dbo.station_log
WHERE station = 'OP01' AND result = 0;

SET STATISTICS TIME OFF;
SET STATISTICS IO OFF;
GO