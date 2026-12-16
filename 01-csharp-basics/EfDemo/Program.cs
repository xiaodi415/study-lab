using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

/// <summary>过站记录实体（今天只用到这张表）</summary>
class StationLog
{
    public long Id { get; set; }
    public string SnNo { get; set; } = "";
    public string Station { get; set; } = "";
    public bool Pass { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>DbContext：只保留需要用到的 DbSet</summary>
class TraceDbContext : DbContext
{
    public TraceDbContext(DbContextOptions<TraceDbContext> options) : base(options) { }

    public DbSet<StationLog> StationLogs => Set<StationLog>();
}

class Program
{
    // 1000 条测试数据的目标行数
    const int TOTAL = 1000;

    static async Task Main()
    {
        const string cs =
            "Server=.;Database=trace_ef;Trusted_Connection=True;TrustServerCertificate=True;";

        var options = new DbContextOptionsBuilder<TraceDbContext>()
            .UseSqlServer(cs)
            .Options;

        // 复用同一个 DbContext 和连接，避免每次测都重新建
        await using var db = new TraceDbContext(options);
        await using var conn = new SqlConnection(cs);
        await conn.OpenAsync();

        // 预热：EF 首次查询会构建模型、编译表达式，未预热会污染第一次测量
        await db.StationLogs.AnyAsync();
        await conn.ExecuteScalarAsync<int>("SELECT 1");

        // 每种方式开始前都清空表，保证都从 0 开始插 1000 条
        await RunAsync("1. EF 逐条 SaveChanges", async () =>
        {
            var batch = MakeRows();
            foreach (var r in batch)
            {
                db.StationLogs.Add(r);
                await db.SaveChangesAsync();        // 每条一次 SaveChanges = 一次事务
            }
        }, db, conn);

        await RunAsync("2. EF AddRange + SaveChanges", async () =>
        {
            var batch = MakeRows();
            db.StationLogs.AddRange(batch);
            await db.SaveChangesAsync();            // EF 自动分批（默认每批 ~42 条）
        }, db, conn);

        await RunAsync("3. Dapper 逐条 Execute（无事务）", async () =>
        {
            var batch = MakeRows();
            foreach (var r in batch)
            {
                await conn.ExecuteAsync(
                    InsertSql, r);                  // 每条自动提交 = 一次事务
            }
        }, db, conn);

        await RunAsync("4. Dapper 逐条 + 显式事务", async () =>
        {
            var batch = MakeRows();
            await using var tx = await conn.BeginTransactionAsync();
            foreach (var r in batch)
            {
                await conn.ExecuteAsync(InsertSql, r, tx);   // 复用同一事务
            }
            await tx.CommitAsync();                 // 只有最后提交一次
        }, db, conn);

        await RunAsync("5. Dapper 批量 VALUES（每批 500）", async () =>
        {
            var batch = MakeRows();
            foreach (var chunk in batch.Chunk(500))
            {
                // 拼多行 VALUES：INSERT ... VALUES (...), (...), (...)
                var sb = new StringBuilder();
                var p = new DynamicParameters();
                int idx = 0;
                foreach (var r in chunk)
                {
                    if (idx > 0) sb.Append(',');
                    sb.Append($"(@SnNo{idx}, @Station{idx}, @Pass{idx}, @CreatedAt{idx})");
                    p.Add($"SnNo{idx}", r.SnNo);
                    p.Add($"Station{idx}", r.Station);
                    p.Add($"Pass{idx}", r.Pass);
                    p.Add($"CreatedAt{idx}", r.CreatedAt);
                    idx++;
                }
                // 500 行 × 4 参数 = 2000 个参数，低于 SQL Server 2100 上限
                var sql = "INSERT INTO dbo.StationLogs (SnNo, Station, Pass, CreatedAt) VALUES " + sb;
                await conn.ExecuteAsync(sql, p);
            }
        }, db, conn);
    }

    const string InsertSql =
        "INSERT INTO dbo.StationLogs (SnNo, Station, Pass, CreatedAt) " +
        "VALUES (@SnNo, @Station, @Pass, @CreatedAt)";

    /// <summary>生成 1000 条测试数据（每次都是新对象，避免 EF 跟踪冲突）</summary>
    static List<StationLog> MakeRows()
        => Enumerable.Range(1, TOTAL).Select(i => new StationLog
        {
            SnNo = $"SN{i:D6}",
            Station = $"OP{(i % 10) + 1:D2}",
            Pass = i % 100 != 0,
            CreatedAt = DateTime.Now
        }).ToList();

    /// <summary>清空表 → 计时 → 行为</summary>
    static async Task RunAsync(string name, Func<Task> action, TraceDbContext db, SqlConnection conn)
    {
        db.ChangeTracker.Clear();                   // 清掉上一轮跟踪的实体，避免内存和状态干扰
        await conn.ExecuteAsync("TRUNCATE TABLE dbo.StationLogs");

        var sw = Stopwatch.StartNew();
        await action();
        sw.Stop();

        var count = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.StationLogs");
        Console.WriteLine($"  {name,-32} {sw.ElapsedMilliseconds,7} ms   行数 {count}");
    }
}