using System;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 采集器：在后台线程触发事件。
/// 重点观察订阅者的代码跑在哪个线程上。
/// </summary>
class Collector
{
    // 事件：谁订阅，谁就在「触发事件的线程」上被调用
    public event Action<string>? DataReceived;

    /// <summary>
    /// 线程安全的触发方式。三个要点：
    /// ① 先拷贝快照，避免判断非空之后被别人退订
    /// ② GetInvocationList 逐个调用
    /// ③ 每个订阅者单独 try/catch，一个炸了不影响其他
    /// </summary>
    protected virtual void OnDataReceived(string data)
    {
        var handler = DataReceived;      // ① 拷贝，防止竞态
        if (handler is null) return;     // 没人订阅，直接返回

        foreach (var d in handler.GetInvocationList())   // ② 拆开逐个调
        {
            try
            {
                ((Action<string>)d)(data);
            }
            catch (Exception ex)
            {
                // ③ 隔离：某个订阅者挂了，其他订阅者照常收到
                Console.WriteLine($"  [发布者] 订阅者异常已隔离：{ex.Message}");
            }
        }
    }

    // 模拟：后台线程采集数据并触发事件
    public void Start() => Task.Run(() =>
    {
        for (int i = 1; i <= 2; i++)
        {
            Console.WriteLine($"  [采集线程 {Environment.CurrentManagedThreadId}] 触发第 {i} 次");
            OnDataReceived($"数据{i}");
            Thread.Sleep(80);
        }
    });
}

class Program
{
    static void Main()
    {
        Console.WriteLine($"主线程 ID = {Environment.CurrentManagedThreadId}\n");

        Demo1_WhichThread();
        Demo2_ExceptionIsolation();
        Demo3_MarshalToUi();
    }

    /// <summary>
    /// Demo1：事件的线程语义 —— 在哪个线程触发，回调就在哪个线程执行。
    /// </summary>
    static void Demo1_WhichThread()
    {
        Console.WriteLine("=== 1. 事件在哪个线程触发，回调就在哪个线程执行 ===");

        var c = new Collector();

        // 订阅者打印自己的线程 ID
        c.DataReceived += d =>
            Console.WriteLine($"      订阅者线程 {Environment.CurrentManagedThreadId} 收到 {d}");

        c.Start();
        Thread.Sleep(300);          // 等后台线程跑完

        Console.WriteLine("  → 订阅者线程 ≠ 主线程，因为事件是在采集线程上触发的");
        Console.WriteLine();
    }

    /// <summary>
    /// Demo2：一个订阅者抛异常，不应该影响其他订阅者。
    /// </summary>
    static void Demo2_ExceptionIsolation()
    {
        Console.WriteLine("=== 2. 订阅者异常隔离 ===");

        var c = new Collector();

        // 订阅者 A：会抛异常
        c.DataReceived += _ => throw new InvalidOperationException("订阅者A炸了");

        // 订阅者 B：正常
        c.DataReceived += d => Console.WriteLine($"      订阅者B 正常收到 {d}");

        c.Start();
        Thread.Sleep(300);

        Console.WriteLine("  → 如果不用 GetInvocationList + try/catch，B 永远收不到");
        Console.WriteLine();
    }

    /// <summary>
    /// Demo3：把回调切回 UI 线程 —— 两种做法。
    /// </summary>
    static void Demo3_MarshalToUi()
    {
        Console.WriteLine("=== 3. 跨线程回调：直接调 vs Progress<T> ===");

        // 装一个「UI 线程」上下文（真实项目里由 WinForms/WPF 提供）
        var ctx = new UiContext();
        SynchronizationContext.SetSynchronizationContext(ctx);

        int mainId = Environment.CurrentManagedThreadId;

        // ── 做法 A：普通委托，回调跑在触发线程 ──
        Action<string> raw = d =>
            Console.WriteLine($"      普通回调  线程 {Environment.CurrentManagedThreadId}（主线程 {mainId}）");

        // ── 做法 B：Progress<T>，自动切回创建时的上下文 ──
        // 关键：Progress 在「构造时」捕获当前 SynchronizationContext
        var progress = new Progress<string>(d =>
            Console.WriteLine($"      Progress 线程 {Environment.CurrentManagedThreadId}（主线程 {mainId}）"));

        // 后台线程同时用两种方式上报
        Task.Run(() =>
        {
            Console.WriteLine($"  [后台线程 {Environment.CurrentManagedThreadId}] 开始上报");
            raw("数据");
            ((IProgress<string>)progress).Report("数据");
        });

        Thread.Sleep(200);      // 等后台线程执行完（Progress 的回调还在队列里）
        ctx.RunPending();       // 在主线程上执行队列里的回调

        Console.WriteLine("  → 普通回调在后台线程；Progress 回调被切回主线程");
    }
}