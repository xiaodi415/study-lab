namespace Collector.Core;

/// <summary>设备状态变化时的事件参数</summary>
public sealed class DeviceStateChangedEventArgs : EventArgs
{
    public DeviceStateChangedEventArgs(
        string deviceName,
        DeviceState oldState,
        DeviceState newState,
        string? error,
        int retryDelaySeconds,
        DateTime timestamp)
    {
        DeviceName = deviceName;
        OldState = oldState;
        NewState = newState;
        Error = error;
        RetryDelaySeconds = retryDelaySeconds;
        Timestamp = timestamp;
    }

    public string DeviceName { get; }
    public DeviceState OldState { get; }
    public DeviceState NewState { get; }

    /// <summary>进入 Error 时的错误信息；其他状态为 null</summary>
    public string? Error { get; }

    /// <summary>进入 Error 后要等待几秒再重试；其他状态为 0</summary>
    public int RetryDelaySeconds { get; }

    public DateTime Timestamp { get; }
}