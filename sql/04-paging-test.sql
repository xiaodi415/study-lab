USE trace_db;
GO
SET STATISTICS IO ON;
SET STATISTICS TIME ON;

PRINT '===== 1. 第一页：OFFSET 0 =====';
SELECT id, sn_no, station, created_at
FROM dbo.station_log
ORDER BY id
OFFSET 0 ROWS FETCH NEXT 20 ROWS ONLY;

PRINT '===== 2. 中间页：OFFSET 500000 =====';
SELECT id, sn_no, station, created_at
FROM dbo.station_log
ORDER BY id
OFFSET 500000 ROWS FETCH NEXT 20 ROWS ONLY;

PRINT '===== 3. 深页：OFFSET 900000 =====';
SELECT id, sn_no, station, created_at
FROM dbo.station_log
ORDER BY id
OFFSET 900000 ROWS FETCH NEXT 20 ROWS ONLY;

PRINT '===== 4. 游标分页：WHERE id > 900000 =====';
SELECT TOP 20 id, sn_no, station, created_at
FROM dbo.station_log
WHERE id > 900000
ORDER BY id;

SET STATISTICS TIME OFF;
SET STATISTICS IO OFF;
GO