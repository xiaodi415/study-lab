using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

/// <summary>单台设备的采集结果（不可变）</summary>
record DeviceResult(string Id, bool Success, double ElapsedMs, string? Error);

/// <summary>一轮采集的汇总</summary>
record Summary(string Title, int Total, int Success, int Failed, int Peak, double TotalMs)
{
    public void Print()
        => Console.WriteLine($"  [{Title}] 总数 {Total}  成功 {Success}  失败 {Failed}  "
                           + $"峰值并发 {Peak}  总耗时 {TotalMs,6:F0} ms");
}

/// <summary>
/// 采集器：100 台设备、限流、取消、汇总。
/// 这是 P2 所有知识点的合成：Task.Run / SemaphoreSlim / CancellationToken /
/// ConcurrentDictionary / Interlocked / lock / Task.WhenAll。
/// </summary>
class Collector
{
    private readonly SemaphoreSlim _limiter;                          // 限流器
    private readonly ConcurrentDictionary<string, DeviceResult> _results = new();  // 结果表
    private readonly object _peakGate = new();                        // 保护 _peak

    private int _running;                                             // 当前并发数
    private int _peak;                                                // 峰值

    public Collector(int maxConcurrency) => _limiter = new SemaphoreSlim(maxConcurrency);

    /// <summary>跑一轮采集，返回汇总</summary>
    public async Task<Summary> RunAsync(string title, string[] devices, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();

        // 一次性提交 100 个任务，但真正同时在跑的由 SemaphoreSlim 控制
        var tasks = devices.Select(d => CollectOneAsync(d, ct)).ToArray();

        try
        {
            await Task.WhenAll(tasks);        // 等全部结束（失败也不中断）
        }
        catch (OperationCanceledException)
        {
            // 取消是正常路径，把已完成的部分汇总就行
            Console.WriteLine($"  [{title}] 已取消，完成 {_results.Count}/{devices.Length}");
        }

        sw.Stop();

        var list = _results.Values.ToArray();
        return new Summary(
            title,
            devices.Length,
            list.Count(r => r.Success),
            list.Count(r => !r.Success),
            _peak,
            sw.Elapsed.TotalMilliseconds);
    }

    /// <summary>采集单台设备。注意：这个方法内部自己消化异常，不往外抛（取消除外）</summary>
    private async Task CollectOneAsync(string id, CancellationToken ct)
    {
        // ① 限流：拿不到许可就在这里异步等待，不占线程
        await _limiter.WaitAsync(ct);

        try
        {
            // ② 统计当前并发与峰值
            int now = Interlocked.Increment(ref _running);
            lock (_peakGate)
            {
                if (now > _peak) _peak = now;
            }

            // ③ 模拟通讯：60~160ms
            var sw = Stopwatch.StartNew();
            await Task.Delay(Random.Shared.Next(60, 160), ct);

            // ④ 10% 概率失败，模拟设备异常
            if (Random.Shared.Next(100) < 10)
                throw new TimeoutException("设备响应超时");

            sw.Stop();
            _results[id] = new DeviceResult(id, true, sw.Elapsed.TotalMilliseconds, null);
        }
        catch (OperationCanceledException)
        {
            throw;                        // 取消必须往上抛，否则 WhenAll 不知道
        }
        catch (Exception ex)
        {
            // 单台失败不算整体失败 —— 记录后正常返回
            _results[id] = new DeviceResult(id, false, 0, ex.Message);
        }
        finally
        {
            Interlocked.Decrement(ref _running);
            _limiter.Release();           // ⑤ 许可一定要还，且在 finally 里
        }
    }
}

class Program
{
    static async Task Main()
    {
        // 生成 100 台设备
        var devices = Enumerable.Range(1, 100).Select(i => $"DEV-{i:D3}").ToArray();
        Console.WriteLine($"设备 {devices.Length} 台\n");

        // ── 第一轮：限流 5，完整跑完 ──
        Console.WriteLine("=== 第一轮：限流 5，完整跑完 ===");
        using (var cts = new CancellationTokenSource())
        {
            var collector = new Collector(5);
            var s = await collector.RunAsync("限流5", devices, cts.Token);
            s.Print();
        }

        Console.WriteLine();

        // ── 第二轮：限流 10，1.2 秒后取消 ──
        Console.WriteLine("=== 第二轮：限流 10，1.2 秒后取消 ===");
        using (var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(1200)))
        {
            var collector = new Collector(10);
            var s = await collector.RunAsync("限流10", devices, cts.Token);
            s.Print();
        }

        Console.WriteLine();
        Console.WriteLine("=== 结论 ===");
        Console.WriteLine("  限流越大 → 峰值越高、总耗时越短，但对设备的压力越大");
        Console.WriteLine("  限流是「用时间换稳定」，不是越多越好");
    }
}