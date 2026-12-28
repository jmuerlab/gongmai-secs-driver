<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://cdn.jsdelivr.net/gh/jmuerlab/gongmai-secs-driver@main/docs/brand/icons/logo-horizontal-dark.svg" />
    <img alt="GONGMAI SECS Driver — 工脉半导体 SECS/GEM 商业化设备端驱动 SDK" src="https://cdn.jsdelivr.net/gh/jmuerlab/gongmai-secs-driver@main/docs/brand/icons/logo-horizontal-light.svg" width="520" />
  </picture>
</p>

<p align="center">
  <a href="./docs/C_ABI_REFERENCE.md"><img alt="C ABI v1" src="https://img.shields.io/badge/C%20ABI-v1%20%2866%20Symbols%29-2574FF" /></a>
  <a href="#五secsgem-快速科普1-分钟看懂核心概念"><img alt="SEMI E5 E30 E37" src="https://img.shields.io/badge/SEMI-E5%20%7C%20E30%20%7C%20E37-0EA5E9" /></a>
  <a href="./LICENSE"><img alt="SDK Wrappers MIT" src="https://img.shields.io/badge/SDK%20Wrappers-MIT-10B981" /></a>
  <a href="https://docs.jmuer.cn/gongmai/secs-driver/"><img alt="官方文档中心" src="https://img.shields.io/badge/官方文档-docs.jmuer.cn-2574FF" /></a>
  <a href="https://www.jmuer.cn/"><img alt="家睦科技官网" src="https://img.shields.io/badge/官网-www.jmuer.cn-0F172A" /></a>
  <a href="https://github.com/jmuerlab/gongmai-secs-driver/releases"><img alt="Native Binaries" src="https://img.shields.io/github/v/release/jmuerlab/gongmai-secs-driver?include_prereleases&label=Native%20Binaries&color=0F172A" /></a>
  <a href="https://github.com/jmuerlab/gongmai-secs-driver"><img alt="GitHub Stars" src="https://img.shields.io/github/stars/jmuerlab/gongmai-secs-driver?style=social" /></a>
</p>

<p align="center">
  <strong>简体中文</strong> ｜ <a href="./README.en.md">English</a>
</p>

# GONGMAI SECS Driver — 工脉半导体 SECS/GEM 商业化设备端驱动 SDK

> 🌐 **家睦科技官网**：[https://www.jmuer.cn](https://www.jmuer.cn/) ｜ 📚 **官方文档中心**：[https://docs.jmuer.cn/gongmai/secs-driver/](https://docs.jmuer.cn/gongmai/secs-driver/) ｜ 📦 **预编译动态库下载**：[GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases)

**Gongmai SECS/GEM Driver** 是由[家睦科技（JMUER）](https://www.jmuer.cn/)打造的商业级半导体设备端 **SECS/GEM（SEMI E5 / E30 / E37）** 中间件 SDK。

底层采用高性能 Go 协议内核编译为全平台原生 **C ABI v1 动态库**（Windows x64/x86 `.dll` + MSVC `.lib`/`.def`、Linux `.so`、macOS `.dylib`），本仓库以 **MIT 协议开源**发布冻结的 **66 符号 C 头文件**以及官方 **C++17 / Python 3 / C#（`.NET 8` & `.NET Framework 4.7.2+`） / Java 8+（JNA）** SDK、示例、14 项合规测试套件与官方长期离线试用凭证（`trial/license.lcl2`），助力半导体设备厂商 **15 分钟完成晶圆厂（FAB）Host / EAP 接入**。

---

## 一、我们帮您解决什么问题？

在半导体设备接入晶圆厂 EAP / MES 系统的过程中，传统 SECS/GEM 驱动通常让上位机研发团队陷入“高学习成本、易出死锁、难跨平台、难运维”的困境。Gongmai SECS/GEM Driver 针对性解决了 5 大核心痛点：

| 常见研发与交付痛点 | 传统 SECS 驱动现状 | Gongmai SECS/GEM Driver 解法 |
| :--- | :--- | :--- |
| **1. 上手门槛极高、代码冗长** | 需手工注册上百条报文处理函数，动辄数千行胶水代码 | **声明式 YAML/JSON 设备模型 + ~20 行业务代码**即可跑通完整 GEM 生命周期 |
| **2. 漏回 Secondary 引发 T3 超时与回调死锁** | 需手动维护 `nMsgId` 映射表再反调 `Rsp*`，漏回即卡死；回调内发事件易与读循环自锁 | **同步返回值决策回调**（返回 `HCACK/EAC/ACKC7` 即由内核自动回填 `SystemBytes` 回复）；内置回调重入队列，回调内直接调用 `TriggerEvent`/`SetAlarm` **绝不死锁**且保证 `S2F42` 先于 `S6F11` 发出 |
| **3. SECS-II 嵌套游标极易错位与泄漏** | 层层 `MakeObject → Set* → CloseObject`，嵌套稍深就内存泄漏或游标错位 | **三轨数据接口**：轨 1 高频标量直通（零序列化）+ 轨 2 零游标原生 `SecsItem` 树 + 轨 3 声明式 Typed-JSON |
| **4. 现场联调盲人摸象、缺验收手段** | 日志单行截断或格式混乱，只能进厂后靠 FAB EAP 反复试错 | 内置每日滚动**完整无截断的多行标准 SEMI SML 日志** + 随包提供 `secsctl host-check` **14 项 SEMI GEM 厂内一键自检** |
| **5. 平台锁死与加密狗运维噩梦** | 强绑定 Windows 桌面 + 实体 USB 加密狗易丢易损、涉密内网无法在线激活 | **Windows x64/x86 + Linux amd64 + macOS arm64** 全平台原生动态库；纯离线加密授权（零外联）、权威 `MDLN` 防篡改、**OT 运行期永不 `os.Exit`/崩进程** |

---

## 产品工作原理与晶圆厂协同闭环

```mermaid
flowchart LR
    subgraph OEM["半导体设备上位机 (C# / Java / C++17 / Python / C99)"]
        A["1. 声明式设备模型\nequipment_model.yaml\nSVID / DVID / ECID / ALID / CEID"] --> B["2. 多语言零依赖 SDK\n~20 行接入 · 同步返回值决策回调"]
    end

    subgraph Core["GONGMAI SECS Driver 原生内核 (C ABI v1 · 66 符号)"]
        C["SEMI E5 / E30 / E37 协议引擎\nHSMS-SS · 回调重入防死锁 · 三轨数据 API"]
        D["工业级韧性与合规组件\nSQLite WAL Spool · 多行标准 SML 日志 · 离线授权验签"]
        C <--> D
    end

    subgraph FAB["晶圆厂 Host / EAP 系统"]
        E["S1 建链 · S2 动态订阅/指令 · S5 报警\nS6 事件/Trace/Spool · S7 配方 · S10 终端"]
    end

    B -- "FFI 零依赖调用\n(.dll / .so / .dylib)" --> C
    C <-- "HSMS-SS (TCP/IP)\nSEMI E5·E30·E37" --> E
```

---

## 二、面向哪些用户与典型场景？

- **半导体设备制造商（OEM）上位机研发团队**：单晶生长炉、蚀刻、薄膜沉积、涂胶显影、量测检测、分选与封测等机台厂商，使用 **C#（WPF / WinForms / .NET 8 / .NET Framework 4.7.2+）**、**Java 8/11/17/21+（JNA 直连动态库）**、**C/C++（Qt / MFC / CMake）**、**Python 3**，或通过 66 符号纯 C ABI 对接 **LabVIEW / Delphi / Rust**，快速交付符合 SEMI 标准的 FAB 接入能力。
- **存量机台跨平台升级与国产化替代**：支持将老旧 Windows 32 位 / 64 位上位机平滑升级，或无缝迁移至 Linux 工控机与边缘主机，一套 YAML 设备模型与同一套 API 跨端通用。
- **设备出厂 FAT 验收与现场交付工程师**：无需等待客户晶圆厂 EAP 环境就绪，在出厂前即可通过 `secsctl validate` 静态校验模型、用 `secsctl host-check` 跑通 14 项 GEM 合规测试，并留存标准多行 SEMI SML 通信审计日志直接交付 FAB 对账。

---

## 三、用户如何快速接入？（3 步 15 分钟跑通）

### 第 1 步：克隆仓库并下载对应平台原生动态库

```bash
git clone https://github.com/jmuerlab/gongmai-secs-driver.git
cd gongmai-secs-driver

# Linux / macOS（自动识别架构，从 GitHub Releases 下载并校验 SHA256）
./scripts/download_native.sh v1.0.0
```

Windows 用户请从 [GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases) 下载对应架构包解压至 `native/` 目录（含 `.dll`、MSVC `.lib`/`.def`、`secs_driver.h` 与 `secsctl.exe`）：

| 平台 | Release 压缩包 | 包含文件 |
| :--- | :--- | :--- |
| Windows x64 | `gongmai-secs-driver-*-windows-amd64.zip` | `secsdriver_x64.dll`、`secsdriver_x64.lib`、`secsdriver_x64.def`、`secs_driver.h`、`secsctl.exe` |
| Windows x86 | `gongmai-secs-driver-*-windows-386.zip` | `secsdriver_x86.dll`、`secsdriver_x86.lib`、`secsdriver_x86.def`、`secs_driver.h`、`secsctl.exe` |
| Linux amd64 | `gongmai-secs-driver-*-linux-amd64.tar.gz` | `libsecsdriver.so`、`secs_driver.h`、`secsctl` |
| macOS arm64 | `gongmai-secs-driver-*-darwin-arm64.tar.gz` | `libsecsdriver.dylib`、`secs_driver.h`、`secsctl` |

### 第 2 步：配置并校验设备模型（YAML / JSON）

使用模板 [`examples/equipment_model.yaml`](./examples/equipment_model.yaml) 定义您的 SVID / DVID / ECID、告警（ALID）、事件（CEID）与报告（RPTID），启动前一键静态校验：

```bash
./native/secsctl validate -file examples/equipment_model.yaml
```

### 第 3 步：集成到您的上位机（直接用内置试用授权 `trial/license.lcl2` 运行）

<details open>
<summary><b>C# / .NET（.NET 8 & .NET Framework 4.7.2+）— ~20 行接入</b></summary>

```csharp
using Gongmai.SecsDriver;

using var driver = new SecsDriver(new SecsInitOptions
{
    ModelConfigPath = "examples/equipment_model.yaml",
    LicenseFilePath = "trial/license.lcl2",   // 仓库内置离线试用凭证
    StateDbPath     = "./data/secs_state.db", // SQLite WAL 断电持久化
    RecipeDir       = "./data/recipes",       // 配方外置原子存储
    SmlLogDir       = "./logs/sml"            // 每日滚动多行标准 SML 日志
});

driver.SetCallbacks(new SecsCallbacks
{
    // 返回值即 HCACK（0=接受），内核自动回复 S2F42；回调内可直接触发事件且保证 S2F42 先于 S6F11
    OnRemoteCommand = (rcmd, objspec, paramsJson, paramsItem) =>
    {
        if (rcmd == "START")
        {
            driver.SetProcessState(SecsProcessState.Executing);
            driver.TriggerEvent(4001, "{\"1002\":\"WAFER-001\"}");
            return 0;
        }
        return 1;
    },
    OnEcidValidate    = (ecid, curVal, newVal) => 0,
    OnTerminalDisplay = (tid, linesJson) => 0,
    OnDateTimeSet     = timeStr => 0,
});

driver.SetVar(1001, 25.5); // 轨 1：高频标量更新
driver.Start();
```

</details>

<details>
<summary><b>Python 3（零第三方依赖 ctypes）</b></summary>

```python
from secsdriver import ProcessState, SecsDriver, SecsItem

with SecsDriver(
    model_config_path="examples/equipment_model.yaml",
    license_file_path="trial/license.lcl2",
    state_db_path="./data/secs_state.db",
    sml_log_dir="./logs/sml",
) as drv:
    drv.set_callbacks(
        on_remote_command=lambda rcmd, obj, pjson, pitem: 0 if rcmd == "START" else 1,
        on_ecid_validate=lambda ecid, cur, new: 0,
        on_terminal_display=lambda tid, lines: 0,
        on_date_time_set=lambda ts: 0,
    )
    drv.set_var(1001, 25.5)            # 轨 1：高频标量
    drv.set_var(1001, SecsItem.f4(26)) # 轨 2：原生 SECS-II Item
    drv.start()
    drv.trigger_event(4001, {"1002": "WAFER-001"})
```

</details>

<details>
<summary><b>Java 8 / 11 / 17 / 21+（JNA 直连现有动态库，Maven 工程）</b></summary>

```java
import com.jmuer.gongmai.secs.*;

SecsInitOptions opts = SecsInitOptions.builder()
        .modelConfigPath("examples/equipment_model.yaml")
        .licenseFilePath("trial/license.lcl2")
        .stateDbPath("./data/secs_state.db")
        .smlLogDir("./logs/sml")
        .build();

try (SecsDriver driver = new SecsDriver(opts)) {
    driver.setCallbacks(SecsCallbacks.builder()
            .onRemoteCommand((rcmd, objspec, pJson, pItem) -> {
                if ("START".equals(rcmd)) {
                    driver.setProcessState(SecsProcessState.EXECUTING);
                    driver.triggerEvent(4001, "{\"1002\":\"WAFER-JAVA-01\"}");
                    return 0; // HCACK=0，内核先回 S2F42 再发 S6F11
                }
                return 1;
            })
            .onDateTimeSet(ts -> 0)
            .build());
    driver.setVar(1001, 25.5);
    driver.start();
}
```

```bash
# 运行 Java SDK 单元测试与 14 项 SEMI GEM 实机自检
mvn -f java/pom.xml test
```

</details>

<details>
<summary><b>C++17（Header-Only RAII）& C99 原生 ABI</b></summary>

```cpp
#include "secs_driver.hpp"
using namespace gongmai::secs;

InitOptions opts;
opts.model_config_path = "examples/equipment_model.yaml";
opts.license_file_path = "trial/license.lcl2";
opts.sml_log_dir       = "./logs/sml";

SecsDriver driver(opts);
Callbacks cbs;
cbs.on_remote_command = [](const std::string& rcmd, const std::string&,
                           const std::string&, const SecsItem&) -> uint8_t {
    return rcmd == "START" ? 0 : 1;
};
driver.SetCallbacks(std::move(cbs));
driver.SetVar(1001, SecsItem::F4(25.5f));
driver.Start();
```

一键运行随仓示例与 **14 项 SEMI GEM 合规自检**：

```bash
# Linux / macOS 公开验收（含 secsctl host-check 14/14）
PYTHONPATH=python python3 python/tests/test_python_public.py

# Windows 10/11 真机一键验收（含产物校验 + 14 项 GEM 自检 + .NET 单元测试）
powershell -ExecutionPolicy Bypass -File scripts\verify_windows.ps1 -Arch x64 -DistDir native
```

</details>

---

## 四、如何获取授权？（开发评估 vs 晶圆厂正式部署）

驱动采用 **强制持证启动（Fail-Closed）** 与 **纯离线非对称验签**，完全适配涉密晶圆厂物理断网环境：

| 授权类型 | 适用阶段 | 绑定模式与特性 | 获取方式 |
| :--- | :--- | :--- | :--- |
| **官方离线试用授权** | 研发评估 / 厂内 POC / CI 联调 | 仓库内置 [`trial/license.lcl2`](./trial/license.lcl2)，不绑硬件指纹，固定 `MDLN=GONGMAI-TRIAL`，零外联开箱即用 | 直接随仓库使用，无需申请 |
| **正式商业离线授权** | 设备量产出货 / 晶圆厂产线部署 | 支持**按单台设备硬件指纹绑定**或**按设备型号授权**（永久离线、零外联、签发您的专属权威 `MDLN` 三层防篡改、OT 永不 `os.Exit` 安全降级） | 按下方 3 步导出指纹/申请码并联系商务签发 |

### 正式离线授权 3 步签发流程

```bash
# 1. 在目标机台工控机采集 64 位硬件指纹，或导出加密离线申请码（LCQ2）
./native/secsctl fingerprint
./native/secsctl license export-req -cdkey "<商务发放的序列号>" -model <设备型号代码> > request.lcq2

# 2. 通过官网商务渠道提交 request.lcq2，获取签发后的专属离线凭证 license.lcl2

# 3. 方式 A（推荐）：初始化直接传入 license_file_path = "./license.lcl2"
#    方式 B：预导入至持久化授权目录后传入 license_data_dir = "./license_data"
./native/secsctl license import -file ./license.lcl2 -dir ./license_data
```

- 🌐 **商务咨询与正式授权申请**：访问家睦科技官网 [https://www.jmuer.cn/about](https://www.jmuer.cn/about) 或查看官方文档 [设备模型与离线授权指南](https://docs.jmuer.cn/gongmai/secs-driver/model-and-license)。

---

## 五、SECS/GEM 快速科普（1 分钟看懂核心概念）

如果您是第一次接触半导体晶圆厂（FAB）机台联网，只需先记住这 **三层标准** 与 **六类核心对象**：

```text
┌────────────────────────────────────────────────────────────────────┐
│  SEMI E30 (GEM)   业务契约：建链、控权、数据采集、事件、报警、配方、Spool │
├────────────────────────────────────────────────────────────────────┤
│  SEMI E5 (SECS-II) 报文语义：SxFy 消息结构（List / ASCII / U4 / F4…）│
├────────────────────────────────────────────────────────────────────┤
│  SEMI E37 (HSMS-SS) 传输层：基于 TCP/IP 的长连接、Select 与 Linktest  │
└────────────────────────────────────────────────────────────────────┘
```

| 术语 | 中文含义 | 典型用途与对应报文 |
| :--- | :--- | :--- |
| **SVID** | 状态变量（Status Variable） | 实时工艺参数（温度、真空度、MFC 流量、状态机），供 Host 通过 `S1F3/4` 点查或 `S2F23→S6F1` 周期 Trace |
| **DVID** | 数据变量（Data Variable） | 仅在特定事件发生瞬间有意义的上下文数据（如当前 `LotID`、`WaferID`、`AlarmID`），随 `S6F11` 事件携带 |
| **ECID** | 设备常量（Equipment Constant） | 可配置参数（如超时时间、时间格式），支持 Host 通过 `S2F13/14` 查询、`S2F15/16` 修改、`S2F29/30` 查上下限 |
| **ALID** | 报警编号（Alarm ID） | 机台告警置位/清除通过 `S5F1/2` 上报，Host 可用 `S5F3/4` 启停、`S5F5/6/7/8` 查询清单 |
| **CEID / RPTID** | 采集事件 / 报告（Event / Report） | 机台节点事件（进料、开始生长、换步、出炉）通过 `S6F11/12` 上报；Host 可用 `S2F33/35/37` 动态定义 `RPTID` 并绑定到 `CEID` |
| **PPID / RCMD** | 配方 ID / 远程指令 | Host 通过 `S7F1~28` 管理配方，再通过 `S2F41/42`（或 `S2F49/50`）下发 `PP-SELECT` / `START` / `PAUSE` / `STOP` 控制机台 |

📖 **想系统掌握 SECS/GEM？** 我们专门编写了面向设备上位机工程师的零基础图文科普手册：
👉 **[《SECS/GEM 协议零基础入门与工程实战科普》](./docs/SECS_GEM_PRIMER.md)**（涵盖完整晶圆生产交互时序、SML 报文怎么读、GEM 三大状态机与现场排障速查）。

---

## 六、多语言生态与文档导航

### 语言绑定目录

| 语言 / 形态 | 仓库目录 | 目标运行时 / 工具链 | 第三方依赖 |
| :--- | :--- | :--- | :---: |
| **C99 原生 ABI** | [`abi/`](./abi/) | GCC / Clang / MSVC（可直接供 LabVIEW / Delphi / Rust / Java JNA 绑定） | 零依赖 |
| **C++17** | [`cpp/`](./cpp/) | Header-only RAII（GCC / Clang / MSVC + CMake） | 零依赖 |
| **Python 3** | [`python/`](./python/) | Python 3.9+（标准库 `ctypes`） | 零依赖 |
| **C# / .NET** | [`csharp/`](./csharp/) | `.NET 8` & `.NET Framework 4.7.2+`（`netstandard2.0`） | 零依赖 |
| **Java 8+（JNA）** | [`java/`](./java/) | Java 8 / 11 / 17 / 21+（Maven，直连现有 `.dll`/`.so`/`.dylib`） | 仅 `jna` |

### 官方链接与文档中心

- 🌐 **家睦科技官方网站**：[https://www.jmuer.cn](https://www.jmuer.cn/)
- 📚 **在线官方文档中心（含 AI 检索）**：[https://docs.jmuer.cn/gongmai/secs-driver/](https://docs.jmuer.cn/gongmai/secs-driver/)
- 📖 **本仓配套技术文档**：
  - [SECS/GEM 协议零基础入门与工程实战科普](./docs/SECS_GEM_PRIMER.md)
  - [15 分钟快速接入与离线授权手册](./docs/QUICKSTART.md)
  - [C ABI v1（66 符号）完整参考手册](./docs/C_ABI_REFERENCE.md)
  - [声明式设备模型 YAML/JSON 规范](./docs/MODEL_SCHEMA.md)
  - [Release 产物与 SHA256 校验清单](./docs/RELEASE_ASSETS.md)

---

## 七、V1.0 GA 商业能力与版本路线

| 版本 | 状态 | 能力范围 |
| :--- | :---: | :--- |
| **V1.0 GA** | **当前发布** | HSMS-SS（TCP/IP Passive/Active）+ SEMI E5/E30/E37 全量标准 GEM（含 `S2F33/35/37` 动态订阅、`S2F41/49/21` 远程指令、`S2F23→S6F1` Trace、全量 `S5` 报警、`S7` 双向无格式/格式化配方与删除、`S6F23` 断线 Spool Purge/Transmit、`S9` 异常、`S10` 终端、`S2F31` 校时回调、双向自定义 `SxFy`）+ 66 符号 C ABI v1 + 四语言 SDK + 多行标准 SEMI SML 日志 + 离线授权 + `secsctl` 14 项合规套件 + `verify_windows.ps1` |
| **V1.1** | 规划中 | SECS-I（RS-232 串口）驱动、发布流水线自动 EV Authenticode 签名、可视化 YAML 设备模型配置器 |
| **V1.2** | 规划中 | GEM300（E39/E40/E87/E90/E94/E142/E157/E171）C ABI 业务回调与控制器状态机 |

---

## 开源许可与商业运行时说明

- 本仓库所有 SDK 源码、C ABI 头文件、示例与文档基于 **[MIT License](./LICENSE)** 开源。
- 预编译原生动态库与 `secsctl` 工具遵循商业运行时许可，详见 **[LICENSE-RUNTIME.md](./LICENSE-RUNTIME.md)**。
