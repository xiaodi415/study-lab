using System.IO.Ports;
using Collector.Core;

namespace Collector.Devices;

/// <summary>
/// 串口自定义协议设备，实现 IDevice。
/// 读的时候从字节流里找 AA 55 帧头，收齐一帧后解析 float。
/// </summary>
public sealed class SerialDevice : IDevice
{
    private readonly string _portName;
    private readonly int _baudRate;
    private SerialPort? _port;

    public SerialDevice(string name, string portName, int baudRate = 9600)
    {
        Name = name;
        _portName = portName;
        _baudRate = baudRate;
    }

    public string Name { get; }

    public bool IsConnected => _port?.IsOpen == true;

    public Task ConnectAsync(CancellationToken ct = default)
    {
        if (_port is { IsOpen: true }) return Task.CompletedTask;

        _port = new SerialPort(_portName, _baudRate, Parity.None, 8, StopBits.One)
        {
            ReadTimeout = 1000,
            WriteTimeout = 1000
        };
        _port.Open();       // 真正打开串口
        return Task.CompletedTask;
    }

    public async Task<PointValue[]> ReadAsync(CancellationToken ct = default)
    {
        if (_port is null || !_port.IsOpen)
            throw new InvalidOperationException("串口尚未打开");

        float value = await ReadFrameAsync(ct);
        return new[] { new PointValue(Name, "value", value, DateTime.Now) };
    }

    /// <summary>从串口字节流里解析出一帧</summary>
    private async Task<float> ReadFrameAsync(CancellationToken ct)
    {
        var buffer = new List<byte>();      // 累积收到的字节
        var chunk = new byte[64];           // 一次读一批

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            int read;
            try
            {
                read = await _port!.BaseStream.ReadAsync(chunk, 0, chunk.Length, ct);
            }
            catch (TimeoutException)
            {
                continue;                   // 读超时，继续等
            }

            for (int i = 0; i < read; i++) buffer.Add(chunk[i]);

            while (buffer.Count >= 2)
            {
                // 帧头不对：丢掉 1 字节，继续向后找 AA 55（重新同步）
                if (buffer[0] != SerialFrameCodec.Header1 ||
                    buffer[1] != SerialFrameCodec.Header2)
                {
                    buffer.RemoveAt(0);
                    continue;
                }

                if (buffer.Count < 3) break;    // 长度还没收到

                int len = buffer[2];
                int frameLength = 2 + 1 + len + 1;
                if (buffer.Count < frameLength) break;   // 帧还没收完整

                var frame = buffer.GetRange(0, frameLength).ToArray();
                if (SerialFrameCodec.TryDecode(frame, out float value, out _))
                {
                    buffer.RemoveRange(0, frameLength);
                    return value;           // 解析成功，返回
                }

                // 校验失败：丢掉帧头 1 字节，继续找下一个帧头
                buffer.RemoveAt(0);
            }

            if (buffer.Count > 4096) buffer.Clear();   // 防御垃圾数据无限堆积
        }
    }

    public Task DisconnectAsync()
    {
        if (_port is not null)
        {
            try
            {
                if (_port.IsOpen) _port.Close();
            }
            finally
            {
                _port.Dispose();
                _port = null;
            }
        }
        return Task.CompletedTask;
    }
}