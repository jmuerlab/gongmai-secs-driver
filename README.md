# Gongmai SECS/GEM Driver SDK

**简体中文** | [English](./README.en.md)

[![C ABI](https://img.shields.io/badge/C%20ABI-v1%20(66%20Symbols)-blue)](#c-abi-v1--多语言生态)
[![SEMI](https://img.shields.io/badge/SEMI-E5%20%7C%20E30%20%7C%20E37-0A7E3A)](#v10-ga-商业能力与路线边界)
[![License](https://img.shields.io/badge/SDK%20License-MIT-green)](./LICENSE)

**Gongmai SECS/GEM Driver** 是面向半导体设备制造商（OEM）上位机的商业级 **SECS/GEM（SEMI E5 / E30 / E37）** 中间件 SDK。

底层由高性能 Go 协议引擎编译为跨平台原生 **C ABI v1 动态库**（Windows x64/x86 `.dll` + MSVC `.lib`/`.def`、Linux `.so`、macOS `.dylib`），本仓库开源发布 **66 符号冻结 C ABI 头文件** 以及 **C++17 / Python 3 / C#（`.NET 8` & `.NET Framework 4.7.2+`）** 零第三方依赖官方 SDK、示例与公开验收套件，并附带官方长期离线试用授权（`trial/license.lcl2`），帮助设备研发团队 **15 分钟完成 FAB 工厂 Host/EAP 接入**。

---

## 核心特性

- **20 行代码完成 FAB 接入**：YAML/JSON 声明式设备模型 + 同步返回值决策回调（内核自动回填 `SystemBytes` 并回复 Secondary，彻底消灭传统驱动手动管理 `nMsgId` 漏回导致 T3 超时的痛点）。
- **三轨 SECS-II 数据接口**：
  - **轨 1（高频标量直通）**：零序列化开销周期刷写 SVID/ECID；
  - **轨 2（原生 `SecsItem` 树）**：链式构建 + 零游标 `at(i)` / `[i]` 读取 + JSON/SML 互转，零游标错位与泄漏；
  - **轨 3（声明式 Typed-JSON）**：一行代码原子批量更新或传递自定义报文与瞬态事件 DVID。
- **工业级断网与断电韧性**：内置 SQLite WAL 写前落盘、大配方原子外置目录、HSMS 断线 Spooling 跨进程重启 FIFO 无损回放、每日滚动 SML/Hex 审计日志。
- **涉密晶圆厂纯离线授权**：强制 Fail-Closed 离线非对称验签、权威设备型号 `MDLN` 仅由已验签密文解析（三层防篡改）、OT 运行期到期零 `os.Exit` 安全降级保护。
- **内置 14 项 SEMI GEM 合规自检工具**：配套 `secsctl host-check` 一键覆盖 HSMS Select/Linktest、S1/S2/S5/S6/S7/S9/S10 14 项工厂准入必测项。

---

## C ABI v1 & 多语言生态

| 语言 / 形态 | 目录 | 目标运行时 / 工具链 | 第三方依赖 |
| :--- | :--- | :--- | :---: |
| **C99 原生 ABI** | [`abi/`](./abi/) | GCC / Clang / MSVC（也可供 LabVIEW / Delphi / Rust / Java JNA 直接 FFI 绑定） | 零依赖 |
| **C++17** | [`cpp/`](./cpp/) | Header-only RAII（GCC / Clang / MSVC + CMake） | 零依赖 |
| **Python 3** | [`python/`](./python/) | Python 3.9+（标准库 `ctypes`） | 零依赖 |
| **C# / .NET** | [`csharp/`](./csharp/) | `.NET 8` & `.NET Framework 4.7.2+`（`netstandard2.0`） | 零依赖 |

---

## 仓库目录结构

```text
gongmai-secs-driver/
├── abi/          # 冻结 C ABI v1 头文件 (66 符号)、C99 示例与 CMake 配置
├── cpp/          # C++17 Header-only RAII SDK、示例与公开验收测试
├── python/       # Python 3 零依赖 ctypes SDK (pyproject.toml)、示例与公开验收测试
├── csharp/       # C# / .NET (net8.0 + netstandard2.0) SDK 解决方案、示例与单元测试
├── examples/     # 标准声明式设备模型模板 (equipment_model.yaml)
├── trial/        # 官方长期离线试用授权密文 (license.lcl2, MDLN=GONGMAI-TRIAL)
├── native/       # 预编译动态库与 secsctl 放置目录（从 GitHub Releases 下载）
├── scripts/      # Linux/macOS 一键下载脚本 & Windows 真机一键验收/签名脚本
└── docs/         # 快速接入手册、66 符号 C ABI 手册、模型 Schema 与发布产物清单
```

---

## 快速上手（3 步跑通）

### 1. 下载对应平台原生动态库

从 [GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases) 下载对应平台压缩包并解压至 `native/` 目录（或执行自动下载与 SHA256 校验脚本）：

```bash
# Linux / macOS（自动识别架构并校验 SHA256）
./scripts/download_native.sh v1.0.0
```

| 平台 | Release 压缩包 | 包含文件 |
| :--- | :--- | :--- |
| Windows x64 | `gongmai-secs-driver-v1.0.0-windows-amd64.zip` | `secsdriver_x64.dll`、`secsdriver_x64.lib`、`secsdriver_x64.def`、`secs_driver.h`、`secsctl.exe` |
| Windows x86 | `gongmai-secs-driver-v1.0.0-windows-386.zip` | `secsdriver_x86.dll`、`secsdriver_x86.lib`、`secsdriver_x86.def`、`secs_driver.h`、`secsctl.exe` |
| Linux amd64 | `gongmai-secs-driver-v1.0.0-linux-amd64.tar.gz` | `libsecsdriver.so`、`secs_driver.h`、`secsctl` |
| macOS arm64 | `gongmai-secs-driver-v1.0.0-darwin-arm64.tar.gz` | `libsecsdriver.dylib`、`secs_driver.h`、`secsctl` |

### 2. 使用内置试用授权运行示例（无需申请密钥）

```bash
# Python 3 示例（内置试用密文 trial/license.lcl2）
PYTHONPATH=python python3 python/examples/basic_equipment.py examples/equipment_model.yaml trial/license.lcl2

# C++17 示例（CMake）
cmake -S cpp -B build-cpp -DSECS_ABI_LIB_DIR="$(pwd)/native"
cmake --build build-cpp
./build-cpp/basic_equipment examples/equipment_model.yaml trial/license.lcl2

# C# / .NET 示例
dotnet run --project csharp/examples/BasicEquipment/BasicEquipment.csproj -- examples/equipment_model.yaml trial/license.lcl2
```

### 3. 运行 14 项 SEMI GEM 合规自检

```bash
# Linux / macOS 公开验收（含 secsctl 14 项 GEM 合规自检）
PYTHONPATH=python python3 python/tests/test_python_public.py

# Windows 10/11 真机一键验收（可选 -SignCertPfx 执行 Authenticode 签名）
powershell -ExecutionPolicy Bypass -File scripts\verify_windows.ps1 -Arch x64 -DistDir native
```

详细接入指南与 API 文档请参阅：
- [15 分钟快速接入与离线授权手册](./docs/QUICKSTART.md)
- [C ABI v1（66 符号）完整参考手册](./docs/C_ABI_REFERENCE.md)
- [设备模型 YAML/JSON 规范](./docs/MODEL_SCHEMA.md)
- [Release 产物与链接清单](./docs/RELEASE_ASSETS.md)

---

## V1.0 GA 商业能力与路线边界

| 版本 | 状态 | 能力范围 |
| :--- | :---: | :--- |
| **V1.0 GA** | **当前发布** | HSMS-SS（TCP/IP Passive/Active）+ SEMI E5/E30/E37 标准 GEM + 双向自定义 SxFy + `S2F31` 时钟回调 + 设备主动 S2/S7 请求 + 66 符号 C ABI v1 + C++17/Python 3/C# SDK + Windows MSVC `.def`/`.lib` + 离线授权 + `secsctl` 14 项合规套件 + `verify_windows.ps1` |
| **V1.1** | 规划中 | SECS-I（RS-232 串口）`ServeSerial` 驱动、发布流水线自动 EV Authenticode 签名、可视化 YAML 设备模型配置器 |
| **V1.2** | 规划中 | GEM300（E39/E40/E87/E90/E94/E142/E157/E171）C ABI 业务回调与控制器状态机 |

---

## 开源许可与商业授权

- 本仓库所有 SDK 源码、C 头文件、示例与文档基于 [MIT License](./LICENSE) 开源。
- 预编译原生动态库与命令行工具遵循商业运行时许可，详见 [LICENSE-RUNTIME.md](./LICENSE-RUNTIME.md)。
- 正式产线部署（按单台硬件指纹或设备型号签发永久离线授权、专属权威 `MDLN`、零外联）请联系商务支持获取正式离线密文。

---

<a id="english-overview"></a>

## English Overview

**Gongmai SECS/GEM Driver SDK** provides the official MIT-licensed **C ABI v1 header (66 symbols)** and zero-dependency **C++17**, **Python 3**, and **C# / .NET (`net8.0` & `netstandard2.0` for `.NET Framework 4.7.2+`)** bindings for integrating semiconductor equipment controllers with fab Host/EAP systems over **SEMI E5 / E30 / E37 (HSMS-SS)**.

1. Download the precompiled native runtime for your platform from [GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases) into `native/` (or run `./scripts/download_native.sh v1.0.0`).
2. Start evaluating immediately with the bundled unbound offline trial license [`trial/license.lcl2`](./trial/license.lcl2) (`MDLN=GONGMAI-TRIAL`).
3. Verify your equipment integration against all 14 standard SEMI GEM compliance checks using `secsctl host-check` (or `scripts/verify_windows.ps1` on Windows).

See [`docs/QUICKSTART.md`](./docs/QUICKSTART.md), [`docs/C_ABI_REFERENCE.md`](./docs/C_ABI_REFERENCE.md), and [`LICENSE-RUNTIME.md`](./LICENSE-RUNTIME.md) for full technical and licensing details.
