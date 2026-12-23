using Collector.Core;
using Collector.Devices;

//通过接口调用，不直接以来ModbusTcpDevice -这就是IDevice的意义
IDevice device = new ModbusTcpDevice(
    name: " PLC-01",
    host: "127.0.0.1",
    port: 502,
    slaveId: 1,
    startAddress:0,   //起始地址 0=> 40001
    pointCount:10);
try { 
await device.ConnectAsync();
    PointValue[] points = await device.ReadAsync();

    Console.WriteLine($"{device.Name}读到{points.Length}个寄存器：");
    foreach(var p in points)
    {
        Console.WriteLine($"{ p.Point}={p.Value }");
    }
}
finally { await device.DisconnectAsync(); }