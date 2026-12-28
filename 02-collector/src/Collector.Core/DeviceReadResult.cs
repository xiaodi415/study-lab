namespace Collector.Core;

/// <summary>
/// 单个设备一次采集的结果。
/// 成功时 Error 为 null；失败时 Error 是异常信息，不向外抛。
/// </summary>
public sealed record DeviceReadResult(
    string DeviceName,
    PointValue[] Points,
    string? Error)
{
    public bool Success => Error is null;
}