using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Collector.Core
{
    /// <summary>设备工厂：根据配置创建具体设备</summary>
    public interface IDeviceFactory
    {
        IDevice Create(DeviceConfig config);
    }
}
