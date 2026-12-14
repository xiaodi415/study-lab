using Microsoft.EntityFrameworkCore;

/// <summary>
/// 实体：一个类对应一张表。
/// 约定：类名复数化工序表名（WorkOrder → WorkOrders），主键自动识别 Id。
/// </summary>
class WorkOrder
{
    public int Id { get; set; }              // 主键：EF 约定「Id」自动识别，自增
    public string OrderNo { get; set; } = ""; // 工单号
    public string LineNo { get; set; } = "";  // 产线
    public DateTime CreatedAt { get; set; }   // 创建时间
}

/// <summary>SN 表：每个 SN 属于一个工单</summary>
class SnRecord
{
    public long Id { get; set; }              // 主键（bigint）
    public string SnNo { get; set; } = "";    // 序列号
    public int OrderId { get; set; }          // 外键：工单 ID
    public DateTime CreatedAt { get; set; }

    // 导航属性：一个 SN 属于一个工单
    // 有了它才能写 db.SnRecords.Include(x => x.Order)
    public WorkOrder? Order { get; set; }
}

/// <summary>过站记录：核心大表</summary>
class StationLog
{
    public long Id { get; set; }              // 主键
    public string SnNo { get; set; } = "";    // 冗余存 SN，避免查表时 JOIN
    public string Station { get; set; } = ""; // 工位
    public bool Pass { get; set; }            // 是否通过（对应 SQL 的 bit）
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// DbContext：EF Core 的核心类。
/// 每个 DbSet&lt;T&gt; 属性 = 一张表。
/// </summary>
class TraceDbContext : DbContext
{
    // 三张表
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<SnRecord> SnRecords => Set<SnRecord>();
    public DbSet<StationLog> StationLogs => Set<StationLog>();

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        // 连本机 SQL Server 2022，默认实例，Windows 身份验证
        // Database=trace_ef：用新库，不碰之前手工建的 trace_db
        // TrustServerCertificate=True：本机自签证书，避免 SSL 校验失败
        options.UseSqlServer(
            "Server=.;Database=trace_ef;Trusted_Connection=True;TrustServerCertificate=True;");
    }
}

class Program
{
    static void Main()
    {
        using var db = new TraceDbContext();

        // 插入一条工单（先验证链路通不通）
        var order = new WorkOrder
        {
            OrderNo = "WO20261214",
            LineNo = "LINE-1",
            CreatedAt = DateTime.Now
        };
        db.WorkOrders.Add(order);
        db.SaveChanges();                    // ← 这里才真正执行 INSERT

        Console.WriteLine($"插入成功，Id = {order.Id}");

        // 查出来看看
        foreach (var o in db.WorkOrders)
            Console.WriteLine($"{o.Id}  {o.OrderNo}  {o.LineNo}  {o.CreatedAt:yyyy-MM-dd HH:mm:ss}");
    }
}