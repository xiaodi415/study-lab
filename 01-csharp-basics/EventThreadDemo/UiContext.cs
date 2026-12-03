using System;
using System.Collections.Concurrent;
using System.Threading;

/// <summary>
/// 模拟 UI 线程的同步上下文（脚手架）。
/// 真实场景里由 WinForms/WPF 的消息循环扮演这个角色。
/// </summary>
class UiContext : SynchronizationContext
{
    private readonly ConcurrentQueue<(SendOrPostCallback cb, object? state)> _queue = new();

    // Post = 把回调「投递」到 UI 线程队列，不阻塞调用方
    public override void Post(SendOrPostCallback d, object? state)
        => _queue.Enqueue((d, state));

    // 在 UI 线程上把队列里的回调全部执行掉
    public void RunPending()
    {
        while (_queue.TryDequeue(out var item))
            item.cb(item.state);
    }
}