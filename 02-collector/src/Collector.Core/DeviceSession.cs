namespace Collector.Core;

/// <summary>
/// 一台设备的会话：
/// Disconnected → Connecting → Connected
/// 连续心跳失败达到阈值后进入 Error，等待退避后重连。
/// </summary>
public sealed class DeviceSession
{
    private readonly IDevice _device;
    private readonly TimeSpan _pollInterval;
    private readonly int[] _backoffSeconds;
    private readonly int _failureThreshold;
    private readonly object _gate = new();

    private DeviceState _state = DeviceState.Disconnected;
    private int _backoffIndex;
    private int _consecutiveFailures;

    public DeviceSession(
        IDevice device,
        TimeSpan? pollInterval = null,
        int[]? backoffSeconds = null,
        int failureThreshold = 3)
    {
        _device = device;
        _pollInterval = pollInterval ?? TimeSpan.FromSeconds(1);
        _backoffSeconds = backoffSeconds ?? new[] { 1, 2, 4, 8 };
        _failureThreshold = failureThreshold;

        if (_backoffSeconds.Length == 0)
            throw new ArgumentException("退避序列不能为空", nameof(backoffSeconds));

        if (failureThreshold <= 0)
            throw new ArgumentException("失败阈值必须大于 0", nameof(failureThreshold));
    }

    public string DeviceName => _device.Name;

    public DeviceState State
    {
        get { lock (_gate) return _state; }
    }

    /// <summary>当前连续心跳失败次数</summary>
    public int ConsecutiveFailures => Volatile.Read(ref _consecutiveFailures);

    public int FailureThreshold => _failureThreshold;

    /// <summary>状态变化时触发</summary>
    public event EventHandler<DeviceStateChangedEventArgs>? StateChanged;

    /// <summary>心跳失败或恢复时触发；正常成功不触发，避免刷屏</summary>
    public event EventHandler<HeartbeatEventArgs>? HeartbeatChecked;

    public async Task RunAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                // ① 未连接：先连接
                if (State != DeviceState.Connected)
                {
                    SetState(DeviceState.Connecting);

                    try
                    {
                        await _device.ConnectAsync(ct);
                        Interlocked.Exchange(ref _consecutiveFailures, 0);
                        SetState(DeviceState.Connected);
                        _backoffIndex = 0;   // 连上了，退避重置为 1s
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        int delaySeconds = NextBackoffSeconds();
                        SetState(DeviceState.Error, ex.Message, delaySeconds);
                        await DisconnectSafeAsync();
                        await Task.Delay(TimeSpan.FromSeconds(delaySeconds), ct);
                        continue;
                    }
                }

                // ② 已连接：读一次当作心跳
                try
                {
                    await _device.ReadAsync(ct);

                    // 之前有失败、这次成功 → 说明恢复了，清零并记一条日志
                    int previous = Interlocked.Exchange(ref _consecutiveFailures, 0);
                    if (previous > 0)
                        RaiseHeartbeat(success: true, failures: 0, error: null);

                    await Task.Delay(_pollInterval, ct);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // 心跳失败：先累加，不到阈值不判离线
                    int failures = Interlocked.Increment(ref _consecutiveFailures);
                    RaiseHeartbeat(success: false, failures, ex.Message);

                    if (failures < _failureThreshold)
                    {
                        // 仍在线，等下一个心跳周期再试
                        await Task.Delay(_pollInterval, ct);
                        continue;
                    }

                    // 达到阈值：判定离线
                    int delaySeconds = NextBackoffSeconds();
                    SetState(
                        DeviceState.Error,
                        $"连续 {failures} 次心跳失败，判定离线：{ex.Message}",
                        delaySeconds);

                    await DisconnectSafeAsync();
                    Interlocked.Exchange(ref _consecutiveFailures, 0);
                    await Task.Delay(TimeSpan.FromSeconds(delaySeconds), ct);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // 正常停止
        }
        finally
        {
            await DisconnectSafeAsync();
            SetState(DeviceState.Disconnected);
        }
    }

    private int NextBackoffSeconds()
    {
        int index = Math.Min(_backoffIndex, _backoffSeconds.Length - 1);
        _backoffIndex = Math.Min(_backoffIndex + 1, _backoffSeconds.Length - 1);
        return _backoffSeconds[index];
    }

    private async Task DisconnectSafeAsync()
    {
        try { await _device.DisconnectAsync(); }
        catch { /* 忽略 */ }
    }

    private void SetState(DeviceState next, string? error = null, int retryDelaySeconds = 0)
    {
        DeviceState old;

        lock (_gate)
        {
            if (_state == next) return;
            old = _state;
            _state = next;
        }

        var args = new DeviceStateChangedEventArgs(
            DeviceName, old, next, error, retryDelaySeconds, DateTime.Now);

        var handler = StateChanged;
        if (handler is null) return;

        foreach (var d in handler.GetInvocationList())
        {
            try { ((EventHandler<DeviceStateChangedEventArgs>)d)(this, args); }
            catch { /* 订阅者异常不能打断状态机 */ }
        }
    }

    private void RaiseHeartbeat(bool success, int failures, string? error)
    {
        var handler = HeartbeatChecked;
        if (handler is null) return;

        var args = new HeartbeatEventArgs(
            DeviceName, success, failures, _failureThreshold, error, DateTime.Now);

        foreach (var d in handler.GetInvocationList())
        {
            try { ((EventHandler<HeartbeatEventArgs>)d)(this, args); }
            catch { /* 忽略 */ }
        }
    }
}