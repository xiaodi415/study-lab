namespace Collector.Core;

/// <summary>
/// 一个采集数据点（不可变）。
/// 用 record 是因为它在 Channel 里跨线程传递，不可变才安全。
/// </summary>
public record PointValue(
    string Device,        // 设备名
    string Point,         // 点位名
    double Value,         // 值
    DateTime Timestamp    // 采集时间
);