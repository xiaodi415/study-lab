using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Collector.Core
{


    /// <summary>配置根节点：对应 JSON 里的 "Collector" 节点</summary>
    public sealed class CollectorOptions
    {
        public List<DeviceConfig> Devices { get; set; } = new();
    }

    /// <summary>一台设备的配置</summary>
    public sealed class DeviceConfig
    {
        public string Name { get; set; } = "";
        public string Protocol { get; set; } = "";      // "modbus-tcp" 或 "serial"

        // Modbus TCP 用
        public string Host { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 502;
        public byte SlaveId { get; set; } = 1;
        public ushort StartAddress { get; set; } = 0;

        // 串口用
        public string PortName { get; set; } = "";
        public int BaudRate { get; set; } = 9600;

        // 点位列表：一个设备下多个点位
        public List<PointConfig> Points { get; set; } = new();
    }

    /// <summary>一个点位的配置</summary>
    public sealed class PointConfig
    {
        public string Name { get; set; } = "";
        public ushort Address { get; set; }
    }
}
