namespace Collector.Core;

/// <summary>设备连接状态：四态状态机用</summary>
public enum DeviceState
{
    Disconnected,   // 未连接
    Connecting,     // 正在连接
    Connected,      // 已连接
    Error           // 出错，等待重连
}