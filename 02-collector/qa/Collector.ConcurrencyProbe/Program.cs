using System.Diagnostics;
using Collector.Core;

// 20 台假设备，每台采集耗时 150ms
IDevice[] devices = Enumerable.Range(1, 20)
    .Select(i => (IDevice)new FakeDevice($"DEV-{i:D2}", 150))
    .ToArray();

using var collector = new CollectorService(devices, maxConcurrency: 5);

var sw = Stopwatch.StartNew();
DeviceReadResult[] results = await collector.CollectOnceAsync();
sw.Stop();

int success = results.Count(r => r.Success);
Console.WriteLine($"采集完成：成功 {success}/{results.Length}，总耗时 {sw.ElapsedMilliseconds} ms");
Console.WriteLine($"峰值并发：{FakeDevice.Peak}");
Console.WriteLine(sw.ElapsedMilliseconds < 3000 ? "✅ 达标（< 3 秒）" : "❌ 未达标");

// 打印一台设备的结果作为示例
var first = results.First(r => r.Success);
Console.WriteLine($"示例：{first.DeviceName} → {first.Points.Length} 个点，第一个值 = {first.Points[0].Value}");

/// <summary>假设备：实现 IDevice，用 Task.Delay 模拟设备通讯耗时</summary>
sealed class FakeDevice : IDevice
{
    private static int _current;
    private static int _peak;
    private static readonly object Gate = new();

    private readonly int _delayMs;
    private readonly int _index;

    public FakeDevice(string name, int delayMs)
    {
        Name = name;
        _delayMs = delayMs;
        _index = int.Parse(name.Split('-')[1]);
    }

    public string Name { get; }
    public bool IsConnected { get; private set; }
    public static int Peak => _peak;

    public Task ConnectAsync(CancellationToken ct = default)
    {
        IsConnected = true;
        return Task.CompletedTask;
    }

    public async Task<PointValue[]> ReadAsync(CancellationToken ct = default)
    {
        // 统计当前并发和峰值
        int now = Interlocked.Increment(ref _current);
        lock (Gate)
        {
            if (now > _peak) _peak = now;
        }

        try
        {
            await Task.Delay(_delayMs, ct);   // 模拟设备通讯 150ms
        }
        finally
        {
            Interlocked.Decrement(ref _current);
        }

        return new[]
        {
            new PointValue(Name, "P1", 100 + _index, DateTime.Now)
        };
    }

    public Task DisconnectAsync()
    {
        IsConnected = false;
        return Task.CompletedTask;
    }
}