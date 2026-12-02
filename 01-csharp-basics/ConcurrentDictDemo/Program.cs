using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 设备状态：不可变对象（record）。
/// 为什么要不可变？因为 ConcurrentDictionary 只保护「字典」，
/// 不保护 value 内部的字段。用不可变对象 + 整体替换才安全。
/// </summary>
record DeviceState(string Id, bool Online, int ErrorCount)
{
    public override string ToString() => $"{Id} 在线={Online} 错误={ErrorCount}";
}

/// <summary>
/// 设备状态管理器：今天要交付的东西。
/// 特点是「读多写少」——采集线程频繁读，状态变化时才写。
/// </summary>
class DeviceStateManager
{
    private readonly ConcurrentDictionary<string, DeviceState> _states = new();

    /// <summary>
    /// 更新状态：不存在就新建，存在就基于旧值生成新值。
    /// AddOrUpdate 是原子的，多线程累加不会丢。
    /// </summary>
    public void Update(string id, bool online, bool hasError)
    {
        _states.AddOrUpdate(
            key: id,
            // 不存在时调用：创建一个初始状态
            addValueFactory: _ => new DeviceState(id, online, hasError ? 1 : 0),
            // 存在时调用：基于旧值生成新值（注意用 with 生成新对象，不改旧的）
            updateValueFactory: (_, old) => old with
            {
                Online = online,
                ErrorCount = old.ErrorCount + (hasError ? 1 : 0)
            });
    }

    public DeviceState? Get(string id)
        => _states.TryGetValue(id, out var s) ? s : null;

    /// <summary>
    /// 取快照：ToArray 会在某一瞬间把内容复制出来。
    /// 直接遍历 Values 虽然不抛异常，但可能看到「一半旧一半新」的数据。
    /// </summary>
    public DeviceState[] Snapshot() => _states.Values.ToArray();

    public int Count => _states.Count;
}

class Program
{
    static async Task Main()
    {
        await Demo1_AtomicAdd();
        Demo2_FactoryCalledTwice();
        Demo3_MutableValue();
    }

    /// <summary>
    /// Demo1：20 个线程并发累加，验证不丢。
    /// </summary>
    static async Task Demo1_AtomicAdd()
    {
        Console.WriteLine("=== 1. 并发累加（20 线程 × 1000 次）===");

        var mgr = new DeviceStateManager();
        const int THREADS = 20;
        const int PER_THREAD = 1000;

        var sw = Stopwatch.StartNew();

        var tasks = Enumerable.Range(0, THREADS).Select(_ => Task.Run(() =>
        {
            for (int i = 0; i < PER_THREAD; i++)
                mgr.Update("dev-3", online: true, hasError: true);   // 每次都记一次错误
        }));

        await Task.WhenAll(tasks);
        sw.Stop();

        var state = mgr.Get("dev-3")!;
        Console.WriteLine($"  期望 {THREADS * PER_THREAD:N0}，实际 {state.ErrorCount:N0}，耗时 {sw.ElapsedMilliseconds} ms");
        Console.WriteLine($"  状态：{state}");
        Console.WriteLine();
    }

    /// <summary>
    /// Demo2：GetOrAdd 的工厂方法可能被执行多次 —— 这是最容易踩的坑。
    /// ConcurrentDictionary 允许多个线程同时执行工厂（为了不阻塞），
    /// 只有一个结果会被放进去，其他的丢弃。
    /// </summary>
    static void Demo2_FactoryCalledTwice()
    {
        Console.WriteLine("=== 2. GetOrAdd 的工厂可能执行多次 ===");

        var dict = new ConcurrentDictionary<int, string>();
        int calls = 0;

        Parallel.For(0, 8, _ =>
        {
            dict.GetOrAdd(1, _ =>
            {
                Interlocked.Increment(ref calls);   // 统计工厂被调了几次
                Thread.Sleep(50);                    // 模拟「慢初始化」
                return "初始化结果";
            });
        });

        Console.WriteLine($"  工厂执行了 {calls} 次（理想是 1 次）");
        Console.WriteLine($"  字典里最终只有 1 个值：{dict.Count}");
        Console.WriteLine("  → 工厂里不能有副作用（写日志、开连接、扣库存）");
        Console.WriteLine();
    }

    /// <summary>
    /// Demo3：value 是可变的普通对象 —— 字典再安全也救不了。
    /// </summary>
    static void Demo3_MutableValue()
    {
        Console.WriteLine("=== 3. value 是可变对象 → 依然会丢 ===");

        var dict = new ConcurrentDictionary<string, MutableState>();
        dict.GetOrAdd("dev-1", _ => new MutableState());

        const int THREADS = 8;
        const int PER_THREAD = 100_000;

        Parallel.For(0, THREADS, _ =>
        {
            for (int i = 0; i < PER_THREAD; i++)
            {
                // ❌ 字典操作本身是原子的，但这里改的是 value 内部的字段，
                //    ConcurentDictionary 完全管不着 → 一样会丢
                dict["dev-1"].Count++;
            }
        });

        Console.WriteLine($"  期望 {THREADS * PER_THREAD:N0}，实际 {dict["dev-1"].Count:N0}");
        Console.WriteLine("  → 字典线程安全 ≠ 字典里的对象线程安全");
    }
}

/// <summary>可变的状态对象，用来演示 demo3 的坑</summary>
class MutableState
{
    public int Count;
}