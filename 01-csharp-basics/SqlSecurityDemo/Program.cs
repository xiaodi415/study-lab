using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

/// <summary>
/// 两个演示：
/// 1. SQL 注入：字符串拼接 vs 参数化
/// 2. 连接池：反复开/关连接为什么很快
/// </summary>
class Program
{
    // 库用 trace_db（昨天建的那个，有 work_order 表）
    const string ConnectionString =
        "Server=.;Database=trace_db;Trusted_Connection=True;TrustServerCertificate=True;";

    static async Task Main()
    {
        await Demo1_SqlInjection();
        await Demo2_ConnectionPool();
    }

    /// <summary>
    /// Demo1：字符串拼接会被注入；参数化不会。
    /// </summary>
    static async Task Demo1_SqlInjection()
    {
        Console.WriteLine("=== 1. SQL 注入演示 ===");

        // 攻击者的输入：引号闭合 + OR 恒真 + -- 注释掉后面
        const string evil = "' OR 1=1 --";
        const string normal = "WO000001";

        await using var conn = new SqlConnection(ConnectionString);
        await conn.OpenAsync();

        // ── 错误写法：把用户输入直接拼进 SQL ──
        // 拼接后 SQL 变成：
        // SELECT COUNT(*) FROM dbo.work_order WHERE order_no = '' OR 1=1 --'
        // 条件恒为真 → 返回全部 10 个工单
        var badSql = $"SELECT COUNT(*) FROM dbo.work_order WHERE order_no = '{evil}'";
        Console.WriteLine($"  拼接后的 SQL: {badSql}");

        await using (var cmd = new SqlCommand(badSql, conn))
        {
            var n = (int)await cmd.ExecuteScalarAsync();
            Console.WriteLine($"  ❌ 拼接结果: {n}（全部 10 个工单被查出来了）");
        }

        // ── 正确写法：参数化 ──
        // 输入只作为 @orderNo 的「值」传给数据库，不会被当成 SQL 语法解析
        const string goodSql = "SELECT COUNT(*) FROM dbo.work_order WHERE order_no = @orderNo";
        await using (var cmd = new SqlCommand(goodSql, conn))
        {
            // 显式指定类型和长度：VarChar(32)，和表列定义一致
            // 不建议 AddWithValue：它是按值猜类型，可能生成不同的执行计划
            cmd.Parameters.Add("@orderNo", SqlDbType.VarChar, 32).Value = evil;

            var n = (int)await cmd.ExecuteScalarAsync();
            Console.WriteLine($"  ✅ 参数化结果: {n}（输入被当成普通字符串，查不到）");
        }

        Console.WriteLine();
    }

    /// <summary>
    /// Demo2：连接池 —— 反复开/关连接，物理连接被复用，不是真的关掉。
    /// </summary>
    static async Task Demo2_ConnectionPool()
    {
        Console.WriteLine("=== 2. 连接池 ===");

        // 显式写 Pooling=true 只是让读者知道默认是开启的
        var csPool = ConnectionString + "Pooling=true;Max Pool Size=100;";
        // Pooling=false：每次都是全新的物理连接，用来做对照
        var csNoPool = ConnectionString + "Pooling=false;";

        // ── 先看物理连接是否被复用 ──
        // @@SPID 是 SQL Server 分配给当前连接的会话 ID，同一个连接不变
        var spids = new HashSet<int>();
        for (int i = 0; i < 5; i++)
        {
            await using var c = new SqlConnection(csPool);
            await c.OpenAsync();
            await using var cmd = new SqlCommand("SELECT @@SPID", c);
            spids.Add(Convert.ToInt32(await cmd.ExecuteScalarAsync()));
        }
        Console.WriteLine($"  连续 5 次开/关，用到的物理连接 SPID: [{string.Join(", ", spids)}]");
        Console.WriteLine("  → 只出现一个 SPID，说明同一个物理连接被反复复用\n");

        // ── 耗时对比 ──
        const int N = 50;

        var sw = Stopwatch.StartNew();
        for (int i = 0; i < N; i++)
        {
            await using var c = new SqlConnection(csPool);
            await c.OpenAsync();
            await using var cmd = new SqlCommand("SELECT 1", c);
            await cmd.ExecuteScalarAsync();
        }
        sw.Stop();
        Console.WriteLine($"  开启连接池 {N} 次: {sw.ElapsedMilliseconds,5} ms");

        sw.Restart();
        for (int i = 0; i < N; i++)
        {
            await using var c = new SqlConnection(csNoPool);
            await c.OpenAsync();
            await using var cmd = new SqlCommand("SELECT 1", c);
            await cmd.ExecuteScalarAsync();
        }
        sw.Stop();
        Console.WriteLine($"  关闭连接池 {N} 次: {sw.ElapsedMilliseconds,5} ms");
        Console.WriteLine("  → 没有池子，每次都要重新建立物理连接（认证、网络握手），慢很多");
    }
}