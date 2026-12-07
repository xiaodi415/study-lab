-- ============================================================
-- 追溯系统初始化脚本
-- 目标：建库 + 3 张核心表 + 造 100 万条过站记录
-- 注意：今天故意「不建索引」，明天加索引做性能对比
-- ============================================================

IF DB_ID('trace_db') IS NULL
    CREATE DATABASE trace_db;
GO

USE trace_db;
GO

-- ---------- 建表 ----------
DROP TABLE IF EXISTS dbo.station_log;
DROP TABLE IF EXISTS dbo.sn;
DROP TABLE IF EXISTS dbo.work_order;
DROP TABLE IF EXISTS dbo.defect_code;
GO

-- 工单表
CREATE TABLE dbo.work_order (
    id         INT IDENTITY(1,1) PRIMARY KEY,
    order_no   VARCHAR(32)  NOT NULL,      -- 工单号
    line_no    VARCHAR(16)  NOT NULL,      -- 产线
    created_at DATETIME2(0) NOT NULL
);

-- SN 表：一个 SN 属于一个工单
CREATE TABLE dbo.sn (
    id         BIGINT IDENTITY(1,1) PRIMARY KEY,
    sn_no      VARCHAR(32) NOT NULL,       -- 序列号
    order_id   INT         NOT NULL,       -- 所属工单
    created_at DATETIME2(0) NOT NULL
);

-- 过站记录表：核心大表，100 万条
CREATE TABLE dbo.station_log (
    id         BIGINT IDENTITY(1,1) PRIMARY KEY,
    sn_no      VARCHAR(32) NOT NULL,       -- 哪个 SN
    station    VARCHAR(16) NOT NULL,       -- 哪个工位 OP01~OP10
    line_no    VARCHAR(16) NOT NULL,
    result     TINYINT     NOT NULL,       -- 1=通过 0=失败
    device_no  VARCHAR(32) NOT NULL,       -- 哪台设备
    created_at DATETIME2(0) NOT NULL
);

-- 不良代码字典
CREATE TABLE dbo.defect_code (
    code   VARCHAR(16) PRIMARY KEY,
    name   NVARCHAR(64) NOT NULL
);
GO

INSERT INTO dbo.defect_code (code, name) VALUES
('D01', N'外观划伤'), ('D02', N'焊接不良'), ('D03', N'尺寸超差'),
('D04', N'功能测试失败'), ('D05', N'装配错位');
GO

-- ---------- 造数据 ----------
SET NOCOUNT ON;

-- 10 个工单
INSERT INTO dbo.work_order (order_no, line_no, created_at)
SELECT 'WO' + RIGHT('000000' + CAST(n AS VARCHAR(6)), 6),
       'LINE-' + CAST((n % 3) + 1 AS VARCHAR(2)),
       DATEADD(MINUTE, -n * 10, SYSDATETIME())
FROM (SELECT TOP 10 ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
      FROM sys.all_objects) t;

-- 10 万个 SN
-- 技巧：sys.all_objects 自带几千行，两张表交叉连接立刻得到几百万行，
--       比 WHILE 循环一条条插快几十倍（集合式插入）
INSERT INTO dbo.sn (sn_no, order_id, created_at)
SELECT 'SN' + RIGHT('000000000' + CAST(n AS VARCHAR(9)), 9),
       ((n - 1) % 10) + 1,
       DATEADD(SECOND, -n * 2, SYSDATETIME())
FROM (
    SELECT TOP 100000 ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM sys.all_objects a
    CROSS JOIN sys.all_objects b
) t;

-- 100 万条过站记录：10 万个 SN × 10 个工位
INSERT INTO dbo.station_log (sn_no, station, line_no, result, device_no, created_at)
SELECT s.sn_no,
       'OP' + RIGHT('00' + CAST(st.n AS VARCHAR(2)), 2),
       'LINE-' + CAST((st.n % 3) + 1 AS VARCHAR(2)),
       -- CHECKSUM 生成稳定的伪随机：95% 通过
       CASE WHEN ABS(CHECKSUM(s.id, st.n)) % 100 < 95 THEN 1 ELSE 0 END,
       'DEV-' + RIGHT('00' + CAST((st.n % 12) + 1 AS VARCHAR(2)), 2),
       DATEADD(SECOND, st.n * 5, s.created_at)
FROM dbo.sn s
CROSS JOIN (SELECT TOP 10 ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
            FROM sys.all_objects) st;
GO

-- ---------- 验证 ----------
SELECT '工单' AS 表名, COUNT(*) AS 行数 FROM dbo.work_order
UNION ALL SELECT 'SN',      COUNT(*) FROM dbo.sn
UNION ALL SELECT '过站记录', COUNT(*) FROM dbo.station_log
UNION ALL SELECT '不良代码', COUNT(*) FROM dbo.defect_code;
GO