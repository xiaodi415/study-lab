using Collector.Core;
using Collector.Devices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

// ① 读 JSON 配置
var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

// ② 注册 Options（IOptions<CollectorOptions>）和工厂到 DI
var services = new ServiceCollection();
services.Configure<CollectorOptions>(configuration.GetSection("Collector"));
services.AddSingleton<IDeviceFactory, DeviceFactory>();
using var provider = services.BuildServiceProvider();

// ③ 取出配置和工厂
var options = provider.GetRequiredService<IOptions<CollectorOptions>>().Value;
var factory = provider.GetRequiredService<IDeviceFactory>();

Console.WriteLine($"配置了 {options.Devices.Count} 台设备：");

foreach (var cfg in options.Devices)
{
    IDevice device = factory.Create(cfg);   // 工厂根据 Protocol 创建具体类
    Console.WriteLine($"  {device.Name}: {device.GetType().Name}（{cfg.Protocol}）");
}

Console.WriteLine();
Console.WriteLine("读取 Modbus 设备：");

var modbusCfg = options.Devices.FirstOrDefault(d => d.Protocol == "modbus-tcp")
    ?? throw new InvalidOperationException("配置里没有 modbus-tcp 设备");

IDevice modbus = factory.Create(modbusCfg);

try
{
    await modbus.ConnectAsync();
    PointValue[] points = await modbus.ReadAsync();
    foreach (var p in points)
        Console.WriteLine($"  {p.Point} = {p.Value}");
}
finally
{
    await modbus.DisconnectAsync();
}