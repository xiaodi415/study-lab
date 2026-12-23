using System.Net;
using System.Net.Sockets;
using NModbus;

// ===== 配置 =====
const byte SlaveId = 1;          // 从站号；客户端读的时候要对应
const int Port = 502;            // Modbus TCP 标准端口
const ushort RegisterCount = 10; // 10 个保持寄存器

// ① 准备初始数据：地址 0~9 对应 Modbus 40001~40010
var values = new ushort[RegisterCount];
for (int i = 0; i < RegisterCount; i++)
    values[i] = (ushort)(100 + i);   // 100, 101, ..., 109

// ② 启动 TCP 监听
var listener = new TcpListener(IPAddress.Loopback, Port);
listener.Start();

// ③ 用 NModbus 创建从站网络 + 一个从站
var factory = new ModbusFactory();
var network = factory.CreateSlaveNetwork(listener);
var slave = factory.CreateSlave(SlaveId);

// ④ 把初始值写进保持寄存器，地址从 0 开始
//    NModbus 的地址 0 = Modbus 的 40001，地址 9 = 40010
slave.DataStore.HoldingRegisters.WritePoints(0, values);

// ⑤ 把从站挂到网络上
network.AddSlave(slave);

Console.WriteLine($"Modbus TCP 从站已启动：127.0.0.1:{Port}，SlaveId={SlaveId}");
Console.WriteLine("保持寄存器 40001~40010 初始值：" + string.Join(", ", values));
Console.WriteLine("按 Ctrl+C 停止");

// ⑥ 支持 Ctrl+C 优雅退出
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;   // 阻止进程直接被杀死，让我们走正常退出流程
    cts.Cancel();
};

try
{
    // 阻塞监听，直到取消
    await network.ListenAsync(cts.Token);
}
catch (OperationCanceledException)
{
    // 正常退出
}
finally
{
    listener.Stop();
}