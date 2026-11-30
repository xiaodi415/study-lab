using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// 三个 demo：WhenAll 并行等待、WhenAny 竞速/超时、异常聚合。
/// 场景：同时采集 100 台设备，统一等待结果并处理失败。
/// </summary>
class Program
{
    static async Task Main()
    {
        await Demo1_WhenAll();
        await Demo2_WhenAny();
        await Demo3_Exception();
    }

    /// <summary>
    /// Demo1：WhenAll —— 并行发起，等全部完成。
    /// 总耗时 = 最慢那个任务的时间，不是所有时间之和。
    /// </summary>
    static async Task Demo1_WhenAll()
    {
        Console.WriteLine("=== 1. WhenAll：5 个任务，耗时 100~500ms ===");

        var sw = Stopwatch.StartNew();

        // 每个任务耗时 i*100，返回值是 i*i
        var tasks = Enumerable.Range(1, 5).Select(async i =>
        {
            await Task.Delay(i * 100);
            return i * i;
        });

        // 关键：WhenAll 返回 Task<int[]>，等全部完成才返回
        int[] results = await Task.WhenAll(tasks);

        sw.Stop();

        Console.WriteLine($"  总耗时 {sw.ElapsedMilliseconds} ms   ← 不是 1500，是最慢的 500");
        Console.WriteLine($"  结果：{string.Join(", ", results)}");
        Console.WriteLine("  ↑ 顺序是传入顺序（1,4,9,16,25），不是完成顺序");
        Console.WriteLine();
    }

    /// <summary>
    /// Demo2：WhenAny —— 谁先完成就返回谁，典型用途是「超时控制」。
    /// </summary>
    static async Task Demo2_WhenAny()
    {
        Console.WriteLine("=== 2. WhenAny：800ms 的工作 + 300ms 的超时守卫 ===");

        var work = Task.Run(async () =>
        {
            await Task.Delay(800);          // 模拟设备响应慢
            return "设备返回的数据";
        });

        // 超时守卫：300ms 后完成
        var timeout = Task.Delay(300);

        // WhenAny 返回「第一个完成」的那个 Task 对象，不会抛异常
        var first = await Task.WhenAny(work, timeout);

        // 用引用比较判断是哪个先完成
        if (first == timeout)
        {
            Console.WriteLine("  300ms 已到，工作还没完成 → 判定超时，先返回给用户");
            // 注意：work 还在后台跑，需要用取消令牌真正叫停（明天讲）
        }
        else
        {
            Console.WriteLine($"  工作完成：{await work}");
        }

        Console.WriteLine();
    }

    /// <summary>
    /// Demo3：异常聚合 —— 多个任务同时失败时，异常怎么拿。
    /// 两个关键结论：
    /// 1. await WhenAll 只抛第一个异常
    /// 2. 全部异常在 all.Exception.InnerExceptions 里
    /// </summary>
    static async Task Demo3_Exception()
    {
        Console.WriteLine("=== 3. 异常聚合：3 个任务，2 个失败 ===");

        var sw = Stopwatch.StartNew();

        var tasks = new[]
        {
            Task.Run(async () =>
            {
                await Task.Delay(100);
                throw new InvalidOperationException("设备1 超时");
            }),

            Task.Run(async () =>
            {
                await Task.Delay(200);
                throw new InvalidOperationException("设备2 断线");
            }),

            // 慢任务：即使已经有别的任务失败了，它仍然会跑完
            Task.Run(async () =>
            {
                await Task.Delay(800);
                Console.WriteLine("  [慢任务] 有任务失败了，但我还是跑完了");
            }),
        };

        var all = Task.WhenAll(tasks);

        try
        {
            await all;
        }
        catch (Exception ex)
        {
            sw.Stop();

            // ① await 只抛出第一个异常，不是 AggregateException
            Console.WriteLine($"  await 只捕获到 1 个：{ex.Message}");

            // ② 全部异常藏在 all.Exception 里
            if (all.Exception is not null)
            {
                var inner = all.Exception.InnerExceptions;
                Console.WriteLine($"  实际有 {inner.Count} 个异常：");
                foreach (var e in inner)
                    Console.WriteLine($"    - {e.Message}");
            }

            Console.WriteLine($"  总耗时 {sw.ElapsedMilliseconds} ms   ← 等到最慢的任务结束才抛");
        }
    }
}