using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Collector.Core
{
    /// <summary>
    /// 采集调度器：并发采集 + SemaphoreSlim 限流。
    /// 只依赖 IDevice，不关心是 Modbus 还是串口。
    /// </summary>
    public sealed class CollectorService:IDisposable
    {
        private readonly IReadOnlyList<IDevice> _devices;
        private readonly SemaphoreSlim _limiter;

        public CollectorService(IReadOnlyList<IDevice> devices, int maxConcurrency = 5)
        {
            _devices = devices;
            // 限流器：同一时刻最多允许 maxConcurrency 个设备在采集
            _limiter = new SemaphoreSlim(maxConcurrency, maxConcurrency);
        }
        /// <summary>采集一轮所有设备，返回每台设备的结果</summary>
        public async Task<DeviceReadResult[]> CollectOnceAsync(CancellationToken ct = default)
        {
            // 为每台设备创建一个任务；真正的并发数由 _limiter 控制
            var tasks = _devices.Select(d => CollectDeviceAsync(d, ct)).ToArray();
            return await Task.WhenAll(tasks);
        }

        private async Task<DeviceReadResult> CollectDeviceAsync(IDevice device, CancellationToken ct)
        {
            // 拿许可：最多 maxConcurrency 个任务能通过这一行
            await _limiter.WaitAsync(ct);

            try
            {
                await device.ConnectAsync(ct);
                PointValue[] points = await device.ReadAsync(ct);
                return new DeviceReadResult(device.Name, points, null);
            }
            catch (OperationCanceledException)
            {
                throw;   // 取消要往外抛，让 WhenAll 感知
            }
            catch (Exception ex)
            {
                // 单台失败只记录，不影响其他设备
                return new DeviceReadResult(device.Name, Array.Empty<PointValue>(), ex.Message);
            }
            finally
            {
                try
                {
                    await device.DisconnectAsync();
                }
                catch
                {
                    // 断开失败不覆盖原来的结果
                }
                finally
                {
                    // 无论成功、失败、取消，许可都必须归还
                    _limiter.Release();
                }
            }
        }

        public void Dispose() => _limiter.Dispose();
    }
}
