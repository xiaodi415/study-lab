USE trace_db;
GO

-- ① 旧的单列索引删掉：新索引以 sn_no 开头，已经覆盖它的功能（前面的最左前缀）
IF EXISTS (SELECT 1 FROM sys.indexes
           WHERE name = 'IX_station_log_sn'
             AND object_id = OBJECT_ID('dbo.station_log'))
    DROP INDEX IX_station_log_sn ON dbo.station_log;
GO

-- ② 正查覆盖索引
--   键：(sn_no, created_at) —— 既定位 sn，又保证 ORDER BY created_at 不用额外排序
--   INCLUDE：把 SELECT 要的 station/line_no/result/device_no 放进叶子页
--   → 查的时候只读索引，不用回表（Key Lookup）
CREATE NONCLUSTERED INDEX IX_log_sn_cover
ON dbo.station_log(sn_no, created_at)
INCLUDE (station, line_no, result, device_no);
GO

-- ③ 反查：工单 → SN 列表
--   order_id 作键，sn_no 放进 INCLUDE，查 SN 列表不用回原表
CREATE NONCLUSTERED INDEX IX_sn_order_cover
ON dbo.sn(order_id)
INCLUDE (sn_no);
GO

-- ④ 工单号查工单：唯一索引，顺便防重复工单
CREATE UNIQUE NONCLUSTERED INDEX IX_work_order_no
ON dbo.work_order(order_no);
GO

-- ⑤ 反查：按工位 + 结果找不良 SN（跨工单）
--   先把 station/result 当键过滤，sn_no 放 INCLUDE 直接取出来
CREATE NONCLUSTERED INDEX IX_log_station_result_cover
ON dbo.station_log(station, result)
INCLUDE (sn_no, created_at);
GO