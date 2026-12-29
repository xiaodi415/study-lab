namespace Collector.Core;

/// <summary>
/// 一台设备的会话：
/// Disconnected → Connecting → Connected
/// 失败进入 Error，等待退避后回到 Connecting。
/// </summary>
public sealed class DeviceSession
{
    private readonly IDevice _device;
    private readonly TimeSpan _pollInterval;
    private readonly int[] _backoffSeconds;   // 退避序列：1/2/4/8 秒
    private readonly object _gate = new();

    private DeviceState _state = DeviceState.Disconnected;
    private int _backoffIndex;

    public DeviceSession(
        IDevice device,
        TimeSpan? pollInterval = null,
        int[]? backoffSeconds = null)
    {
        _device = device;
        _pollInterval = pollInterval ?? TimeSpan.FromSeconds(1);
        _backoffSeconds = backoffSeconds ?? new[] { 1, 2, 4, 8 };

        if (_backoffSeconds.Length == 0)
            throw new ArgumentException("退避序列不能为空", nameof(backoffSeconds));
    }

    public string DeviceName => _device.Name;

    public DeviceState State
    {
        get { lock (_gate) return _state; }
    }

    /// <summary>状态变化时触发；订阅者异常不会中断状态机</summary>
    public event EventHandler<DeviceStateChangedEventArgs>? StateChanged;

    /// <summary>一直运行，直到 ct 被取消</summary>
    public async Task RunAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                // ① 当前未连接：先连上
                if (State != DeviceState.Connected)
                {
                    SetState(DeviceState.Connecting);

                    try
                    {
                        await _device.ConnectAsync(ct);
                        SetState(DeviceState.Connected);
                        _backoffIndex = 0;   // 连上了，退避重置回 1 秒
                    }
                    catch (OperationCanceledException)
                    {
                        throw;               // 交给外层 catch 正常退出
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

                // ② 已连接：读一次，验证链路还活着
                try
                {
                    await _device.ReadAsync(ct);
                    await Task.Delay(_pollInterval, ct);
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
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // 正常停止，不当作错误
        }
        finally
        {
            await DisconnectSafeAsync();
            SetState(DeviceState.Disconnected);
        }
    }

    /// <summary>取下一个退避秒数；到末尾后保持最后一个值</summary>
    private int NextBackoffSeconds()
    {
        int index = Math.Min(_backoffIndex, _backoffSeconds.Length - 1);
        _backoffIndex = Math.Min(_backoffIndex + 1, _backoffSeconds.Length - 1);
        return _backoffSeconds[index];
    }

    /// <summary>断开时忽略异常，避免影响状态机</summary>
    private async Task DisconnectSafeAsync()
    {
        try { await _device.DisconnectAsync(); }
        catch { /* 断开失败不打断状态机 */ }
    }

    /// <summary>改状态并通知订阅者；同一状态不重复触发</summary>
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

        // 逐个调用，防止某个订阅者抛异常把状态机弄死
        foreach (var d in handler.GetInvocationList())
        {
            try
            {
                ((EventHandler<DeviceStateChangedEventArgs>)d)(this, args);
            }
            catch
            {
                // 忽略订阅者异常
            }
        }
    }
}