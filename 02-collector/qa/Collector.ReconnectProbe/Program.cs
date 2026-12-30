using Collector.Core;
using Collector.Devices;

var device = new ModbusTcpDevice(
    name: "PLC-01",
    host: "127.0.0.1",
    port: 502,
    slaveId: 1,
    startAddress: 0,
    pointCount: 10);

var session = new DeviceSession(
    device,
    pollInterval: TimeSpan.FromMilliseconds(500),
    failureThreshold: 3);

// 状态变化日志
session.StateChanged += (_, e) =>
{
    string error = string.IsNullOrEmpty(e.Error) ? "" : $" | {e.Error}";
    string retry = e.RetryDelaySeconds > 0 ? $" | {e.RetryDelaySeconds}s 后重试" : "";
    Console.WriteLine($"[{e.Timestamp:HH:mm:ss.fff}] {e.DeviceName}: {e.OldState} → {e.NewState}{error}{retry}");
    Console.WriteLine($"[{e.Timestamp:HH:mm:ss.fff}] {e.DeviceName}: {e.OldState} → {e.NewState}{error}{retry}");
};

// 心跳日志：前两次失败仍在线，第 3 次判定离线
session.HeartbeatChecked += (_, e) =>
{
    if (e.Success)
    {
        Console.WriteLine($"[{e.Timestamp:HH:mm:ss.fff}] {e.DeviceName}: 心跳恢复，失败计数清零");
        return;
    }

    string state = e.ConsecutiveFailures >= e.FailureThreshold ? "判定离线" : "仍在线";
    Console.WriteLine(
        $"[{e.Timestamp:HH:mm:ss.fff}] {e.DeviceName}: 心跳失败 {e.ConsecutiveFailures}/{e.FailureThreshold}（{state}）: {e.Error}");
};

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

Console.WriteLine(
    $"初始状态：{session.State} | 心跳阈值：{session.FailureThreshold} 次 | 退避：1/2/4/8s");
Console.WriteLine("按 Ctrl+C 停止。测试：关掉 Collector.Simulator 再重启。");

await session.RunAsync(cts.Token);