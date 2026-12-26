using Collector.Core;

namespace Collector.Devices;

/// <summary>
/// 设备工厂：Core 只依赖 IDeviceFactory，根据 Protocol 字段切换具体实现。
/// 以后加 OPC UA / MQTT，只改这一个 switch。
/// </summary>
public sealed class DeviceFactory : IDeviceFactory
{
    public IDevice Create(DeviceConfig config)
    {
        return config.Protocol.ToLowerInvariant() switch
        {
            "modbus-tcp" => new ModbusTcpDevice(
                config.Name,
                config.Host,
                config.Port,
                config.SlaveId,
                config.StartAddress,
                (ushort)(config.Points.Count > 0 ? config.Points.Count : 10)),

            "serial" => new SerialDevice(
                config.Name,
                config.PortName,
                config.BaudRate),

            _ => throw new NotSupportedException($"不支持的协议: {config.Protocol}")
        };
    }
}