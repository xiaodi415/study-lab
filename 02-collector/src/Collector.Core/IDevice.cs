using System.Threading;
using System.Threading.Tasks;

namespace Collector.Core;

/// <summary>
/// 设备通讯的统一接口。
/// Core 只认这个接口，不关心背后是 Modbus 还是串口。
/// </summary>
public interface IDevice
{
    /// <summary>设备唯一名称（来自配置，例如 "PLC-01"）</summary>
    string Name { get; }

    /// <summary>当前是否已连接</summary>
    bool IsConnected { get; }

    /// <summary>连接设备：Modbus 实现是建 TCP，串口实现是开串口</summary>
    Task ConnectAsync(CancellationToken ct = default);

    /// <summary>读取一次点位数据，返回本设备所有点位的当前值</summary>
    Task<PointValue[]> ReadAsync(CancellationToken ct = default);

    /// <summary>断开连接（实现必须幂等，重复调用不报错）</summary>
    Task DisconnectAsync();
}