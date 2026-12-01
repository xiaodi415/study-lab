using System;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 四个 demo：手动取消、超时取消、组合令牌、取消后的任务状态。
/// 场景：采集任务要能被「停止」按钮叫停，也要有超时保护。
/// </summary>
class Program
{
    static async Task Main()
    {
        await Demo1_ManualCancel();
        await Demo2_Timeout();
        await Demo3_Linked();
        await Demo4_Status();
    }

    /// <summary>
    /// Demo1：最基础的取消。
    /// CancellationTokenSource 是「开关」，CancellationToken 是交给任务的「凭证」。
    /// </summary>
    static async Task Demo1_ManualCancel()
    {
        Console.WriteLine("=== 1. 手动取消（700ms 后点停止）===");

        // using：CTS 用完要释放（内部有等待句柄）
        using var cts = new CancellationTokenSource();

        // Token 是只读凭证，可以随便传，不能主动取消
        CancellationToken token = cts.Token;

        var work = Task.Run(async () =>
        {
            for (int i = 1; i <= 20; i++)
            {
                // 检查点 ①：主动检查。没有这行，循环会一直跑
                token.ThrowIfCancellationRequested();

                Console.WriteLine($"  第 {i} 次采集...");

                // 检查点 ②：把 token 传给 Delay。
                // 取消时 Delay 会「立刻」抛异常，而不是傻等满 200ms。
                // 这是取消能快速生效的关键。
                await Task.Delay(200, token);
            }
        });

        // 700ms 后模拟用户点了「停止」
        await Task.Delay(700);
        Console.WriteLine(">>> 用户点击停止");
        cts.Cancel();          // 触发取消，所有持有该 token 的地方都会收到通知

        try
        {
            await work;
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("  任务已取消（线程没有被杀，是任务自己退出的）");
        }

        Console.WriteLine();
    }

    /// <summary>
    /// Demo2：超时取消 —— 不需要人点按钮，时间到自动取消。
    /// </summary>
    static async Task Demo2_Timeout()
    {
        Console.WriteLine("=== 2. 超时取消（任务 5 秒，1.5 秒超时）===");

        // 构造时传 TimeSpan，到点自动 Cancel
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));

        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            // 模拟一个很慢的设备
            await Task.Delay(5000, cts.Token);
            Console.WriteLine("  5 秒任务正常完成");
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            Console.WriteLine($"  在 {sw.ElapsedMilliseconds} ms 时被超时取消，没有等满 5 秒");
        }

        Console.WriteLine();
    }

    /// <summary>
    /// Demo3：组合令牌 —— 两种取消来源：用户手动 + 超时，任一个触发都取消。
    /// 这是生产代码的标准写法。
    /// </summary>
    static async Task Demo3_Linked()
    {
        Console.WriteLine("=== 3. 组合令牌（用户取消 + 2 秒超时，用户 500ms 先触发）===");

        using var userCts = new CancellationTokenSource();                      // 来源A：用户
        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(2)); // 来源B：超时

        // 把两个来源「并联」起来：任何一个取消，linked.Token 都取消
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            userCts.Token, timeoutCts.Token);

        var work = Task.Run(async () =>
        {
            for (int i = 1; i <= 20; i++)
            {
                linked.Token.ThrowIfCancellationRequested();
                Console.WriteLine($"  采集第 {i} 次...");
                await Task.Delay(200, linked.Token);
            }
        });

        // 500ms 后用户取消（早于 2 秒超时）
        await Task.Delay(500);
        Console.WriteLine(">>> 用户点击停止（早于超时）");
        userCts.Cancel();

        try { await work; }
        catch (OperationCanceledException) { Console.WriteLine("  已取消"); }

        Console.WriteLine();
    }

    /// <summary>
    /// Demo4：取消后任务是什么状态 —— 这决定了调用方能不能区分「完成」和「被取消」。
    /// </summary>
    static async Task Demo4_Status()
    {
        Console.WriteLine("=== 4. 抛异常 vs 直接 return 的状态差异 ===");

        // 版本 A：抛 OperationCanceledException
        var tA = Task.Run(() => { throw new OperationCanceledException(); });
        try { await tA; } catch { }
        Console.WriteLine($"  抛 OperationCanceledException → {tA.Status}");   // Canceled

        // 版本 B：直接 return（以为这样也能算取消）
        var tB = Task.Run(() => { return; });
        await tB;
        Console.WriteLine($"  正常 return                   → {tB.Status}");   // RanToCompletion

        Console.WriteLine("  ↑ 只有抛异常才算「取消」，return 会被当成「正常完成」");
        Console.WriteLine("    调用方就分不清你是做完了还是被中途打断了");
    }
}