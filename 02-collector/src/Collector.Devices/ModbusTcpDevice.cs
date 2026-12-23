using System.Net.Sockets;
using Collector.Core;
using NModbus;

namespace Collector.Devices;

/// <summary>
/// Modbus TCP 客户端，实现统一的 IDevice 接口。
/// 内部用 NModbus 读写保持寄存器。
/// </summary>
public sealed class ModbusTcpDevice : IDevice
{
    private readonly string _host;
    private readonly int _port;
    private readonly byte _slaveId;
    private readonly ushort _startAddress;
    private readonly ushort _pointCount;

    private TcpClient? _tcp;
    private IModbusMaster? _master;

    public ModbusTcpDevice(
        string name,
        string host,
        int port,
        byte slaveId,
        ushort startAddress = 0,
        ushort pointCount = 10)
    {
        Name = name;
        _host = host;
        _port = port;
        _slaveId = slaveId;
        _startAddress = startAddress;
        _pointCount = pointCount;
    }

    public string Name { get; }

    public bool IsConnected => _tcp?.Connected == true;

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        // 建立 TCP 连接
        _tcp = new TcpClient();
        await _tcp.ConnectAsync(_host, _port, ct);

        // NModbus 工厂创建主站对象（客户端在 Modbus 里叫 master）
        _master = new ModbusFactory().CreateMaster(_tcp);
    }

    public async Task<PointValue[]> ReadAsync(CancellationToken ct = default)
    {
        if (_master is null)
            throw new InvalidOperationException("设备尚未连接");

        ct.ThrowIfCancellationRequested();

        // 读保持寄存器（功能码 03）：从站号、起始地址、数量
        ushort[] values = await _master.ReadHoldingRegistersAsync(
            _slaveId, _startAddress, _pointCount);

        ct.ThrowIfCancellationRequested();

        // 转成统一的 PointValue 数组返回
        var now = DateTime.Now;
        var result = new PointValue[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            result[i] = new PointValue(
                Device: Name,
                Point: $"4{_startAddress + i + 1:D4}",   // 0 → 40001，9 → 40010
                Value: values[i],
                Timestamp: now);
        }
        return result;
    }

    public Task DisconnectAsync()
    {
        _master?.Dispose();   // 释放 NModbus 主站
        _master = null;
        _tcp?.Dispose();      // 关闭 TCP 连接
        _tcp = null;
        return Task.CompletedTask;
    }
}