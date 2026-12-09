USE trace_db;
GO
SET STATISTICS IO ON;

PRINT '===== A: line_no 单列（最左列）=====';
SELECT COUNT(*) FROM dbo.station_log WHERE line_no = 'LINE-1';

PRINT '===== B: station 单列（跳过最左列）=====';
SELECT COUNT(*) FROM dbo.station_log WHERE station = 'OP01';

PRINT '===== C: line_no + station（前两列）=====';
SELECT COUNT(*) FROM dbo.station_log
WHERE line_no = 'LINE-1' AND station = 'OP01';

PRINT '===== D: line_no + created_at（跳过第二列）=====';
SELECT COUNT(*) FROM dbo.station_log
WHERE line_no = 'LINE-1' AND created_at >= '2026-12-01';

PRINT '===== E: station + line_no（书写顺序反）=====';
SELECT COUNT(*) FROM dbo.station_log
WHERE station = 'OP01' AND line_no = 'LINE-1';
GO