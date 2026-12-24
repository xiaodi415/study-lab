using System.IO.Ports;
using Collector.Core;
using Collector.Devices;

// com0com 虚拟串口对：一端读，一端发
// 如果你的端口号不同，改这两行
const string receivePort = "COM3";
const string sendPort = "COM4";
const int baudRate = 9600;

Console.WriteLine("本机串口: " + string.Join(", ", SerialPort.GetPortNames()));

// 发送端：直接打开另一个串口，往它写帧
using var sender = new SerialPort(sendPort, baudRate, Parity.None, 8, StopBits.One);
sender.Open();

// 接收端：用自己写的 SerialDevice（实现 IDevice）
IDevice device = new SerialDevice("SENSOR-01", receivePort, baudRate);
await device.ConnectAsync();

try
{
    byte[] frame = SerialFrameCodec.Encode(25.5f);
    Console.WriteLine("发送帧: " + Convert.ToHexString(frame));

    sender.Write(frame, 0, frame.Length);
    await Task.Delay(200);          // 等虚拟串口把数据送到另一端

    PointValue[] points = await device.ReadAsync();
    foreach (var p in points)
        Console.WriteLine($"{p.Device} {p.Point} = {p.Value:F2} @ {p.Timestamp:HH:mm:ss.fff}");
}
finally
{
    await device.DisconnectAsync();
}