\# 项目一 · MVP 范围



\## 1. MVP 边界（一句话）



\*\*2 种协议（Modbus TCP + 自定义串口）× 1 张本地表 × 1 个上传接口 × 1 个 WPF 界面。\*\*



\## 2. 包含（In Scope）



| 模块 | 内容 | 验收标准 |

|---|---|---|

| 协议 | Modbus TCP 客户端（HslCommunication） | 读 10 个保持寄存器 |

| 协议 | 自定义串口帧（帧头 + 长度 + 数据 + CRC） | com0com 自环解析一帧 |

| 模拟 | 自写 Modbus TCP 从站（NModbus） | 能读能写 |

| 采集 | 并发 + `SemaphoreSlim(5)` 限流 | 20 设备 < 3 秒 |

| 容错 | 四态状态机 + 指数退避 1/2/4/8s | 拔线 30s 内自动恢复 |

| 容错 | 心跳 / 连续 3 次失败判离线 | 日志可还原状态 |

| 停止 | `CancellationToken` 优雅停止 | 无残留线程 |

| 存储 | SQLite `point\_data`，Dapper 批量写入 | 1000 条/秒不堆积 |

| 解耦 | 有界 `Channel(1000)` | 队列长度稳定 |

| 上传 | Mock MES `POST /api/upload` | 返回 200 |

| 可靠 | 幂等键 `(device, point, ts)` 唯一索引 + 重试 3 次 | 重复上传不入库 |

| 续传 | 启动扫 `uploaded=0` 补传 | 重启能补 |

| 界面 | WPF：设备列表、状态灯、开始/停止 | 可操作 |

| 界面 | ScottPlot 实时曲线 | 曲线滚动 |

| 界面 | 报警：阈值 + event + 报警面板 | 超阈值提示 |



\## 3. 不包含（Out of Scope）



\- OPC UA / MQTT / S7 / Modbus RTU（后续扩展）

\- 用户登录 / 权限 / 多租户

\- 分布式 / 集群 / 高可用

\- 真实 MES 对接（用 Mock 代替）

\- 历史数据归档与清理策略

\- 移动端 / Web 端



\## 4. 验收标准（量化）



| 指标 | 目标 |

|---|---|

| 采集吞吐 | 1000 条/秒，压测 5 分钟无丢数据 |

| 并发设备 | 至少 20 台模拟设备 |

| 断线恢复 | 30 秒内自动重连 |

| 上传可靠 | 重启后未上传记录全部补传，不重复 |

| 停止 | 点击停止后无残留后台任务 |



\## 5. 技术选型



\- .NET 9 + WPF（Host）

\- HslCommunication（Modbus TCP 客户端）

\- NModbus（自写从站模拟器）

\- System.IO.Ports（串口）

\- SQLite + Dapper

\- System.Threading.Channels

\- ScottPlot（实时曲线）

\- Serilog（日志）

\- xUnit（测试）



\## 6. 风险与应对



| 风险 | 应对 |

|---|---|

| 时间不够（30 分钟/天） | 先跑通「采集 → SQLite」最小闭环，界面可后补 |

| 没有真实硬件 | 自写 Modbus 从站 + com0com 虚拟串口 |

| 任务多 | 砍功能不砍复盘 |

