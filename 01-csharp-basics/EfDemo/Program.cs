using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

/// <summary>工单实体：一个工单下有多个 SN</summary>
class WorkOrder
{
    public int Id { get; set; }
    public string OrderNo { get; set; } = "";
    public string LineNo { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    // 集合导航：一个工单 → 多个 SN
    // EF Core 不会自动加载它，必须 Include 或手动查
    public List<SnRecord> SnRecords { get; set; } = new();
}

/// <summary>SN 实体</summary>
class SnRecord
{
    public long Id { get; set; }
    public string SnNo { get; set; } = "";
    public int OrderId { get; set; }          // 外键
    public DateTime CreatedAt { get; set; }

    public WorkOrder? Order { get; set; }     // 引用导航（反向）
}

/// <summary>过站记录（今天用不到，但保留在 DbContext 里）</summary>
class StationLog
{
    public long Id { get; set; }
    public string SnNo { get; set; } = "";
    public string Station { get; set; } = "";
    public bool Pass { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>DbContext：通过构造注入 options</summary>
class TraceDbContext : DbContext
{
    public TraceDbContext(DbContextOptions<TraceDbContext> options) : base(options) { }

    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<SnRecord> SnRecords => Set<SnRecord>();
    public DbSet<StationLog> StationLogs => Set<StationLog>();
}

/// <summary>
/// SQL 计数器：拦截每一次查询，打印并计数。
/// 这是今天「看见 N+1」的关键工具。
/// </summary>
class SqlCounter : DbCommandInterceptor
{
    public int Count { get; private set; }
    public void Reset() => Count = 0;

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        Count++;
        var firstLine = command.CommandText.Replace("\r", "").Replace("\n", " ").Trim();
        Console.WriteLine($"    [SQL #{Count}] {firstLine[..Math.Min(110, firstLine.Length)]}");
        return base.ReaderExecuting(command, eventData, result);
    }
}

class Program
{
    static void Main()
    {
        var counter = new SqlCounter();

        var options = new DbContextOptionsBuilder<TraceDbContext>()
            .UseSqlServer("Server=.;Database=trace_ef;Trusted_Connection=True;TrustServerCertificate=True;")
            .AddInterceptors(counter)
            .Options;

        using var db = new TraceDbContext(options);

        // ── 准备数据：10 个工单，每个 5 个 SN ──
        db.SnRecords.RemoveRange(db.SnRecords);
        db.WorkOrders.RemoveRange(db.WorkOrders);
        db.SaveChanges();

        for (int i = 1; i <= 10; i++)
        {
            var order = new WorkOrder
            {
                OrderNo = $"WO{i:D4}",
                LineNo = "LINE-1",
                CreatedAt = DateTime.Now
            };
            for (int j = 1; j <= 5; j++)
            {
                order.SnRecords.Add(new SnRecord
                {
                    SnNo = $"SN{i:D4}{j:D3}",
                    CreatedAt = DateTime.Now
                });
            }
            db.WorkOrders.Add(order);
        }
        db.SaveChanges();

        // ── 演示 1：N+1（错误写法） ──
        Console.WriteLine("\n=== 1. N+1：查工单，循环里再查 SN ===");
        counter.Reset();

        var orders = db.WorkOrders.ToList();              // 第 1 次 SQL
        foreach (var o in orders)
        {
            var sns = db.SnRecords                          // 每个工单再查一次 → N 次
                .Where(s => s.OrderId == o.Id)
                .ToList();
            Console.WriteLine($"  {o.OrderNo} → {sns.Count} 个 SN");
        }
        Console.WriteLine($"  >>> 共执行 {counter.Count} 次 SQL");

        // ── 演示 2：Include（一次 JOIN 全部查出来） ──
        Console.WriteLine("\n=== 2. Include：一次 SQL 查工单 + SN ===");
        counter.Reset();

        var orders2 = db.WorkOrders
            .Include(o => o.SnRecords)
            .ToList();

        foreach (var o in orders2)
            Console.WriteLine($"  {o.OrderNo} → {o.SnRecords.Count} 个 SN");
        Console.WriteLine($"  >>> 共执行 {counter.Count} 次 SQL");

        // ── 演示 3：投影（只查需要的列） ──
        Console.WriteLine("\n=== 3. 投影 Select：只查工单号和 SN 数量 ===");
        counter.Reset();

        var summary = db.WorkOrders
            .Select(o => new { o.OrderNo, Count = o.SnRecords.Count })
            .ToList();

        foreach (var x in summary)
            Console.WriteLine($"  {x.OrderNo} → {x.Count} 个 SN");
        Console.WriteLine($"  >>> 共执行 {counter.Count} 次 SQL");

        // ── 演示 4：延迟加载默认关闭（验证一下） ──
        Console.WriteLine("\n=== 4. 不 Include，直接访问导航属性 ===");
        counter.Reset();

        var orders3 = db.WorkOrders.ToList();     // 只查工单
        Console.WriteLine($"  orders3[0].SnRecords.Count = {orders3[0].SnRecords.Count}");
        Console.WriteLine("  ↑ 是 0，不是 5 —— EF Core 默认不懒加载");
    }
}