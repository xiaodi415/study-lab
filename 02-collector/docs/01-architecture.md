\# 数据采集系统 · 架构设计



\## 1. 一句话定位



面向产线工控机的多协议设备数据采集系统：\*\*采集 → 本地可靠缓存 → 上传 MES → 实时监控界面\*\*。



\## 2. 四层划分



| 层 | 项目 | 职责 | 不做什么 |

|---|---|---|---|

| 协议层 | Collector.Devices | 实现 IDevice：连接、读取、断开、解析报文 | 不做调度、不碰数据库 |

| 采集层 | Collector.Core | 调度、限流、状态机、重连、取消、通道缓冲；定义 IDevice / PointValue 抽象 | 不关心 UI 和落库细节 |

| 存储层 | Collector.Storage | SQLite 批量写入、上传 MES、幂等、断点续传 | 不关心数据怎么采的 |

| 展示层 | Collector.Host | WPF：设备列表、状态灯、曲线、报警、日志、启停 | 不写业务逻辑 |



\## 3. 架构图



```mermaid

flowchart TD

&#x20;   subgraph Host\["展示层 Collector.Host WPF"]

&#x20;       UI1\["设备列表 / 状态灯"]

&#x20;       UI2\["实时曲线 ScottPlot"]

&#x20;       UI3\["报警 / 日志面板"]

&#x20;       UI4\["开始 / 停止"]

&#x20;   end



&#x20;   subgraph Core\["采集层 Collector.Core"]

&#x20;       S\["CollectorService<br/>Task + SemaphoreSlim"]

&#x20;       SM\["设备状态机<br/>Disconnected/Connecting/Connected/Error"]

&#x20;       CFG\["配置加载<br/>appsettings.json → DeviceOptions"]

&#x20;       CH\["Channel\&lt;PointValue\&gt;<br/>有界 1000"]

&#x20;   end



&#x20;   subgraph Devices\["协议层 Collector.Devices"]

&#x20;       ID\["IDevice"]

&#x20;       MT\["ModbusTcpDevice<br/>HslCommunication"]

&#x20;       SD\["SerialDevice<br/>自定义帧"]

&#x20;       SIM\["ModbusTcpSimulator<br/>NModbus"]

&#x20;   end



&#x20;   subgraph Storage\["存储层 Collector.Storage"]

&#x20;       DB\[("SQLite<br/>point\_data")]

&#x20;       DP\["Dapper 批量写入"]

&#x20;       UP\["上传队列 + 幂等键"]

&#x20;       MES\["Mock MES<br/>POST /api/upload"]

&#x20;   end



&#x20;   UI4 --> S

&#x20;   CFG --> S

&#x20;   S --> SM

&#x20;   SM --> ID

&#x20;   ID --> MT

&#x20;   ID --> SD

&#x20;   MT --> SIM

&#x20;   S --> CH

&#x20;   CH --> DP

&#x20;   DP --> DB

&#x20;   DB --> UP

&#x20;   UP --> MES

&#x20;   S -.事件/进度.-> UI1

&#x20;   S -.状态/报警.-> UI3

&#x20;   CH -.实时数据.-> UI2

```



\## 4. 数据流



1\. 采集调度触发一轮采集

2\. 采集层按配置创建 `IDevice`，用 `SemaphoreSlim(5)` 限流

3\. 设备读到的数据转为 `PointValue`，写入有界 `Channel(1000)`

4\. 独立消费者从 `Channel` 批量取出 → Dapper 写入 SQLite

5\. 上传器从 SQLite 读 `uploaded=0` 的记录 → POST 到 MES；成功后标记 `uploaded=1`

6\. 采集层发事件 → WPF 通过 `Dispatcher` / `Progress<T>` 更新界面



\## 5. 依赖方向



```

Host → Devices / Storage / Core

Devices → Core

Storage → Core

Core → 无依赖（纯抽象）

```



`Core` 定义 `IDevice`、`IDataStore`、`PointValue`；设备实现和存储实现都依赖它。\*\*换协议或换库不影响主流程。\*\*



\## 6. 线程模型



| 工作 | 用到的 |

|---|---|

| 并发采集 | `Task` + `SemaphoreSlim(5)` |

| 采集/落库解耦 | 有界 `Channel` + 独立消费者 Task |

| 可停止 | `CancellationToken`（停止按钮 / 超时） |

| 状态统计 | `ConcurrentDictionary` + `Interlocked` |

| UI 更新 | 事件 + `Progress<T>` / `Dispatcher` |

