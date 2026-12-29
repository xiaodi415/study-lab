using Collector.Core;
using Collector.Devices;

// 指向本机 Modbus 模拟器
var device = new ModbusTcpDevice(
    name: "PLC-01",
    host: "127.0.0.1",
    port: 502,
    slaveId: 1,
    startAddress: 0,
    pointCount: 10);

// 每 500ms 读一次，方便观察断线和恢复
var session = new DeviceSession(device, pollInterval: TimeSpan.FromMilliseconds(500));

// 订阅状态变化，打印时间、旧状态、新状态、错误、退避
session.StateChanged += (_, e) =>
{
    string error = string.IsNullOrEmpty(e.Error) ? "" : $" | {e.Error}";
    string retry = e.RetryDelaySeconds > 0 ? $" | {e.RetryDelaySeconds}s 后重试" : "";
    Console.WriteLine($"[{e.Timestamp:HH:mm:ss.fff}] {e.DeviceName}: {e.OldState} → {e.NewState}{error}{retry}");
};

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

Console.WriteLine($"初始状态：{session.State}");
Console.WriteLine("按 Ctrl+C 停止。测试重连：关掉 Collector.Simulator 再重启。");

await session.RunAsync(cts.Token);