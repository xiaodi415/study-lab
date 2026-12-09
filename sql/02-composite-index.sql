USE trace_db;
GO

-- 联合索引：(产线, 工位, 时间)，顺序很重要！
IF EXISTS (SELECT 1 FROM sys.indexes
           WHERE name = 'IX_log_line_station_time'
             AND object_id = OBJECT_ID('dbo.station_log'))
    DROP INDEX IX_log_line_station_time ON dbo.station_log;
GO

CREATE NONCLUSTERED INDEX IX_log_line_station_time
ON dbo.station_log(line_no, station, created_at);
GO