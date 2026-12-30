using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Collector.Core;

/// <summary>一次心跳尝试的结果</summary>
public sealed class HeartbeatEventArgs : EventArgs
{
    public HeartbeatEventArgs(
        string deviceName,
        bool success,
        int consecutiveFailures,
        int failureThreshold,
        string? error,
        DateTime timestamp)
    {
        DeviceName = deviceName;
        Success = success;
        ConsecutiveFailures = consecutiveFailures;
        FailureThreshold = failureThreshold;
        Error = error;
        Timestamp = timestamp;
    }

    public string DeviceName { get; }
    public bool Success { get; }

    /// <summary>本次之前连续失败了几次；成功时为 0</summary>
    public int ConsecutiveFailures { get; }

    public int FailureThreshold { get; }
    public string? Error { get; }
    public DateTime Timestamp { get; }

    /// <summary>是否已经达到离线阈值</summary>
    public bool IsOffline => !Success && ConsecutiveFailures >= FailureThreshold;
}
