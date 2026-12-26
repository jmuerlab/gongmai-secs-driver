# SECS/GEM 协议零基础入门与工程实战科普

**简体中文** | [English](./SECS_GEM_PRIMER.en.md)

> 🌐 官网：[https://www.jmuer.cn](https://www.jmuer.cn/) ｜ 📚 官方文档中心：[https://docs.jmuer.cn/gongmai/secs-driver/](https://docs.jmuer.cn/gongmai/secs-driver/) ｜ ⭐ 开源 SDK：[jmuerlab/gongmai-secs-driver](https://github.com/jmuerlab/gongmai-secs-driver)

本文面向**首次承接晶圆厂（FAB）联网需求的半导体设备上位机工程师**，用通俗的工程视角在 10 分钟内理清 SECS/GEM 的协议体系、核心概念、SML 日志读法、典型工艺交互时序与现场高频排障要点。

---

## 一、为什么半导体设备必须支持 SECS/GEM？

在现代半导体晶圆厂（FAB）里，产线上有数百台来自不同厂商的设备（单晶炉、蚀刻、薄膜、光刻、量测、测试分选等）。工厂的自动化控制中枢称为 **Host / EAP（Equipment Automation Program）**，它需要统一完成：

1. **防呆防错**：自动核对批次号（LotID）与工艺配方（Recipe），防止操作员选错配方导致整批晶圆报废；
2. **远程自动调度**：远程下发 `PP-SELECT` / `START` / `PAUSE` / `STOP`，实现无人化/少人化产线；
3. **实时质量监控（FDC / SPC）**：秒级采集温度、真空度、气体流量等关键传感器数据，异常即时预警；
4. **全链路追溯**：精确记录每一片/每一炉晶圆的开始时间、结束时间、报警历史与工艺结果。

**SECS/GEM** 就是 SEMI（国际半导体产业协会）制定的全球统一“机台 ↔ 工厂”通信语言。

---

## 二、SECS/GEM 的三层协议架构

工程中常把 SECS/GEM 连在一起叫，实际上它由 3 个清晰分层的 SEMI 标准组成：

| 层次 | 标准号 | 定位与职责 | 类比理解 |
| :--- | :--- | :--- | :--- |
| **传输层** | **SEMI E37（HSMS-SS）** | 基于 TCP/IP 的长连接管理：谁监听（Passive）、谁拨号（Active）、会话握手（`Select.req/rsp`）、心跳保活（`Linktest.req/rsp`）、超时定时器（T3/T5/T6/T7/T8） | 类似 TCP + 心跳保活层 |
| **编解码层** | **SEMI E5（SECS-II）** | 定义每一条消息的编号规则 `SxFy`（Stream/Function）与强类型二进制树结构（`L`、`A`、`B`、`U1..U8`、`I1..I8`、`F4/F8`、`BOOLEAN`） | 类似强类型二进制 JSON/Protobuf |
| **业务模型层** | **SEMI E30（GEM）** | 规定一台标准设备必须具备的状态机（通信态/控制态/工艺态）与 12 项核心能力（变量查询、事件报告、Trace、报警、配方、远程指令、断线 Spooling 等） | 类似业务接口契约规范 |

> **名词辨析**：早期老旧机台传输层使用 RS-232 串口，称为 **SEMI E4（SECS-I）**；如今 95% 以上新建及改造晶圆厂均采用基于以太网的 **HSMS-SS（SEMI E37）**。

---

## 三、看懂 SxFy 与 SML 日志（工程联调必备）

### 3.1 `SxFy` 命名规律
- **`S`（Stream，流）**：表示业务大类（常用 Stream 如下表）。
- **`F`（Function，功能号）**：
  - **奇数（Primary）** = 请求消息（如 `S1F13`、`S2F41`、`S6F11`），通常带 **`W`（Wait Bit）** 表示要求对端回复；
  - **偶数（Secondary）** = 响应消息（总是 `Primary + 1`，如 `S1F14`、`S2F42`、`S6F12`），且必须原样回填请求帧的 **`SystemBytes`** 事务号；
  - **`F0`** = 中止事务（Transaction Abort）。

| Stream | 业务主题 | 最常用报文对 |
| :---: | :--- | :--- |
| **S1** | 设备状态与在线建链 | `S1F1/2`（Are You There）、`S1F3/4`（查 SVID）、`S1F11/12`（查 SVID 清单）、`S1F13/14`（建立通信）、`S1F15/16`（切离线）、`S1F17/18`（切在线） |
| **S2** | 设备控制、常量、订阅与远程指令 | `S2F13~16`（读写 ECID）、`S2F17/18` & `S2F31/32`（校时）、`S2F23/24`（启停 Trace）、`S2F33/35/37`（定义/绑定/启用事件报告）、`S2F41/42` & `S2F49/50`（远程指令）、`S2F43/44`（Spool 配置） |
| **S5** | 报警管理 | `S5F1/2`（报警置位/清除上报）、`S5F3/4`（启停报警）、`S5F5/6`（查全量报警）、`S5F7/8`（查已启用报警） |
| **S6** | 数据采集、事件上报与 Spool 回放 | `S6F1/2`（周期 Trace 上报）、`S6F11/12`（事件报告上报）、`S6F15/16`（按 CEID 拉取）、`S6F19/20`（按 RPTID 拉取）、`S6F23/24`（断线 Spool 补发或清空） |
| **S7** | 配方（Process Program）管理 | `S7F1/2`（下载询问）、`S7F3/4`（无格式配方传输）、`S7F5/6`（拉取配方）、`S7F17/18`（删除配方）、`S7F19/20`（查配方列表）、`S7F23~28`（格式化配方与校验） |
| **S9** | 协议异常上报 | `S9F1`（DeviceID 错）、`S9F3`（不支持的 Stream）、`S9F5`（不支持的 Function）、`S9F7`（报文格式非法）、`S9F9`（事务超时） |
| **S10** | 终端消息（Terminal Display） | `S10F1/2`（设备发消息给 Host）、`S10F3/4` & `S10F5/6`（Host 弹窗通知机台操作员） |

### 3.2 如何阅读标准多行 SEMI SML 日志

SML（SECS Message Language）是 SECS-II 二进制报文的文本可读表示。Gongmai SECS/GEM Driver 会自动按天输出标准多行缩进 SML 日志：

```text
[2026-12-26T09:28:09.076Z] RECV S2F41 W DevID=0 Sys=0x00000019
<L [2]
  <A [9] "PP-SELECT">
  <L [2]
    <L [2]
      <A [5] "LOTID">
      <A [19] "LOT-20261226-01">
    >
    <L [2]
      <A [4] "PPID">
      <A [15] "GROWTH-STD-V2">
    >
  >
>.

[2026-12-26T09:28:09.076Z] SEND S2F42 DevID=0 Sys=0x00000019
<L [2]
  <B [1] 0x00>
  <L [0]>
>.
```

逐项解读：
- `RECV` / `SEND`：以**设备端**为视角（`RECV` = Host 发给设备，`SEND` = 设备发给 Host）。
- `S2F41 W`：Stream 2 Function 41，`W` 表示要求回复；`Sys=0x00000019` 是事务号，下方 `S2F42` 带相同 `Sys` 即为配对回复。
- `<L [2] ...>`：包含 2 个子元素的列表（List）；`<A [9] "PP-SELECT">` 是长度 9 的 ASCII 字符串；`<B [1] 0x00>` 是 1 字节二进制（此处 `HCACK=0x00` 表示“指令已确认接受”）；末尾的 `.` 为标准 SML 结束符。

---

## 四、GEM 三大核心状态机与 6 类数据对象

### 4.1 三大状态机
1. **通信状态机（CommState）**：`DISABLED` → `NOT_COMMUNICATING` → `COMMUNICATING`（完成 `S1F13/14` 握手进入）。
2. **控制状态机（ControlState）**：
   - `OFFLINE`（离线：机台独立作业，不响应 Host 远程指令）
   - `ONLINE_LOCAL`（在线本地：向 Host 上报数据与事件，但**拒绝 Host 远程控制指令**，标准回复 `HCACK=6`）
   - `ONLINE_REMOTE`（在线远程：完全接受 Host 下发配方、选配方与远程启停指令）
3. **工艺状态机（ProcessState）**：由机台工艺决定（典型为 `INIT` → `IDLE` → `READY` → `EXECUTING` → `PAUSED` → `IDLE`）。

### 4.2 六类业务对象（建模清单）
- **SVID（Status Variable）**：随时可读的实时状态值（如温度、真空度、控制态、工艺态）。
- **DVID（Data Variable）**：事件发生时的瞬态上下文（如当前 `LotID`、触发报警的 `ALID`）。
- **ECID（Equipment Constant）**：可由 Host 通过 `S2F15` 修改的配置项，支持配置 `min`/`max` 上下限。
- **ALID（Alarm ID）**：设备报警定义；报警置位（`ALCD=0x80`）与清除（`ALCD=0x00`）均通过 `S5F1` 上报。
- **RPTID（Report ID）**：一组 `VID`（SVID/DVID/ECID）的打包模板。
- **CEID（Collection Event ID）**：机台生命周期的关键里程碑事件（如 `ProcessStart`、`StepChanged`、`ProcessEnd`）；每个 `CEID` 可关联多个 `RPTID`，触发后自动组装打包为 `S6F11` 上报。

---

## 五、真实晶圆厂一炉/一批次完整交互时序

```text
Host (FAB EAP)                                      Equipment (Gongmai SECS Driver)
     │                                                             │
     │──── 1. TCP Connect + HSMS Select.req ──────────────────────▶│
     │◀───    HSMS Select.rsp (OK) ────────────────────────────────│
     │──── 2. S1F13 (Establish Comms) ────────────────────────────▶│
     │◀───    S1F14 (COMMACK=0, MDLN, SOFTREV) ────────────────────│
     │                                                             │
     │──── 3. EAP 开机动态订阅四连 ────────────────────────────────▶│
     │        S2F37(全禁) → S2F33(定义RPTID) → S2F35(绑CEID) → S2F37(全启)
     │        + S2F43(配置断线 Spool Stream 5/6) + S5F3(启用报警)   │
     │                                                             │
     │──── 4. S7F1/S7F3 (下发工艺配方) / S7F19 (校对配方目录) ─────▶│
     │◀───    S7F2/S7F4 (ACK=0) / S7F20 (配方列表) ────────────────│
     │                                                             │
     │──── 5. S2F41 (LOTSETUP / PP-SELECT / START) ───────────────▶│
     │◀───    S2F42 (HCACK=0, 先回 Secondary!) ────────────────────│
     │◀───    S6F11 (CEID: ProcessStart + RPTID 快照) ─────────────│
     │────    S6F12 (ACKC6=0) ────────────────────────────────────▶│
     │                                                             │
     │──── 6. S2F23 (开启周期 Trace) ─────────────────────────────▶│
     │◀───    S6F1 (按周期上报多路实时传感器) ──────────────────────│
     │◀───    S5F1 (若发生告警：置位/清除即时上报) ──────────────────│
     │                                                             │
     │◀─── 7. S6F11 (CEID: ProcessEnd + 成品与工艺快照) ───────────│
     │                                                             │
     │     [若中途网络闪断：事件自动写入本地 SQLite Spool]           │
     │──── 8. 重连后 S6F23 (RSDC=0) ──────────────────────────────▶│
     │◀───    S6F11 (按 FIFO 顺序无损补发全部离线事件) ─────────────│
```

---

## 六、现场联调 5 大高频坑与排障速查

1. **为什么 Host 发 `S2F41` 收到 `HCACK=6`？**
   - 设备当前处于 `ONLINE_LOCAL` 或 `OFFLINE` 态。按 SEMI E30 规范，仅 `ONLINE_REMOTE` 允许执行远程控制指令。请先确保 `S1F17` 上线且控制子态为 Remote。
2. **为什么回调里调用 `TriggerEvent` 会触发 T3 超时？**
   - 在传统驱动中，入站回调直接占用 HSMS 读线程，同步发送 `S6F11` 并等待 `S6F12` 会自锁。**Gongmai SECS/GEM Driver 已在内核内置回调重入队列**，可直接安全调用且自动保证 `S2F42` 先于 `S6F11` 发出。
3. **为什么 `S1F13/14` 或 `S1F2` 返回的 `MDLN` 不能在 YAML 里修改？**
   - 商业交付中 `MDLN` 对应设备型号授权边界，由已验签的离线授权密文权威提供；评估阶段使用 `trial/license.lcl2` 时为 `GONGMAI-TRIAL`，正式交付签发您的真实型号。
4. **为什么明明发了事件，Host 却没收到 `S6F11`？**
   - 按顺序检查：① 该 `CEID` 是否已被 `S2F37` 启用；② 该 `CEID` 是否已通过 `model.yaml` 或 `S2F35` 绑定了 `RPTID`；③ 查看 `sml_log_dir` 日志确认当前是否处于已 Selected 状态（断线期间事件会进入 Spool，重连后需 Host 下发 `S6F23` 触发补发）。
5. **如何不依赖晶圆厂 EAP 先在厂内自测通过？**
   - 运行随包附带的 `./native/secsctl host-check -addr 127.0.0.1:5000 -device-id 0 ...`，5 秒内自动跑完 14 项 SEMI GEM 标准合规用例并查看生成的标准多行 SML 日志。

---

👉 **下一步**：前往 **[15 分钟快速接入指南](./QUICKSTART.md)**，用 20 行代码跑起您的第一个 SECS/GEM 设备节点！
