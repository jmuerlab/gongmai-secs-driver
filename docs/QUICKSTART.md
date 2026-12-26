# Gongmai SECS/GEM Driver 15 分钟快速接入与离线授权手册

**简体中文** | [English](./QUICKSTART.en.md)

> **适用版本**：V1.0 GA — C ABI `v1`（`SECS_ABI_VERSION = 1`，**66 个 `SECS_API` 导出符号**）  
> **适用协议**：SEMI E5（SECS-II）、SEMI E30（GEM）、SEMI E37（HSMS-SS Passive / Active）  
> **适用语言**：C99 / C++17 / Python 3.9+ / C#（`.NET 8` & `.NET Framework 4.7.2+`）

本手册面向半导体设备厂商（OEM）上位机研发团队与现场交付工程师，帮助您在 **15 分钟内** 完成 Gongmai SECS/GEM Driver 动态库部署、晶圆厂纯离线授权导入、设备模型配置、上位机代码集成、`secsctl` 14 项 SEMI GEM 合规一键自检以及 Windows 真机出厂验收。

### V1.0 商业交付范围与版本路线边界

- **V1.0 GA 包含**：HSMS-SS（TCP/IP Passive / Active）+ SEMI E5 / E30 / E37 标准 GEM 全量能力 + 双向自定义 SxFy + `S2F31` 主机校时业务回调（`on_date_time_set`）+ 设备主动发起 `S2F17`/`S2F25`/`S7F1`/`S7F3`/`S7F5`/`S7F27` + 66 符号 C ABI v1（含 Windows MSVC `.def`/`.lib`）+ C++17 / Python 3 / C# 开源 SDK + Schema v2 纯离线授权 + `secsctl` 14 项 GEM 合规自检 + Windows 一键验收脚本 `scripts/verify_windows.ps1`。
- **V1.1 规划**：SECS-I RS-232 串口物理层驱动、发布流水线自动 EV Authenticode 代码签名、可视化 YAML 设备模型配置器。
- **V1.2 规划**：GEM300（SEMI E39 / E40 / E87 / E90 / E94 / E142 / E157 / E171）C ABI 业务回调与控制器状态机。

---

## 一、获取与放置原生动态库

从 [GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases) 下载对应平台产物并解压到 `native/` 目录（Linux/macOS 可直接运行 `./scripts/download_native.sh v1.0.0` 自动下载并校验 SHA256）：

| 目标平台 | 原生动态库文件 | 配套交付文件 | 说明 |
| :--- | :--- | :--- | :--- |
| Windows x64 | `secsdriver_x64.dll` | `secsdriver_x64.lib` + `secsdriver_x64.def` + `secs_driver.h` + `secsctl.exe` | 64 位 MSVC C/C++、C#、Python 上位机 |
| Windows x86 | `secsdriver_x86.dll` | `secsdriver_x86.lib` + `secsdriver_x86.def` + `secs_driver.h` + `secsctl.exe` | 既有 32 位设备上位机（严格 `cdecl`，零 `@N` 修饰） |
| Linux amd64 | `libsecsdriver.so` | `secs_driver.h` + `secsctl` | Linux 工控机与边缘主机 |
| macOS arm64 | `libsecsdriver.dylib` | `secs_driver.h` + `secsctl` | 研发本机联调 |

### Windows MSVC / .NET 加载说明

1. **Windows C / C++（MSVC）**：
   - Release 包内已随附与 DLL 符号 100% 对齐的导入库 `secsdriver_x64.lib` / `secsdriver_x86.lib` 与 `.def` 文件。
   - 在 Visual Studio / CMake 中直接链接对应架构 `.lib` 并将对应 `.dll` 放到可执行文件同目录即可。
   - 如需在特定 MSVC 工具链本地重建导入库：`lib /def:secsdriver_x64.def /machine:x64 /out:secsdriver_x64.lib`（32 位用 `/machine:x86`）。
2. **Windows `.NET 8` vs `.NET Framework 4.7.2+`（`netstandard2.0`）**：
   - **`.NET 8`**：内置 `NativeLibrary.SetDllImportResolver`，自动按序查找 `SECS_DRIVER_LIB`、`{BaseDir}`、`runtimes/win-{arch}/native/`、`native/`、`dist/`，自动识别 `secsdriver_x64.dll` / `secsdriver_x86.dll` / `secsdriver.dll`。
   - **`.NET Framework 4.7.2+`**：启动时自动按序尝试预载 `SECS_DRIVER_LIB` → `runtimes/win-{arch}/native/secsdriver.dll` → `{arch}/secsdriver.dll` → `{BaseDir}/secsdriver.dll`。推荐将对应位数的 `secsdriver_x64.dll` / `secsdriver_x86.dll` 重命名为 `secsdriver.dll` 放入上述目录，或调用 `NativeMethods.PreloadWindowsLibrary(@"C:\path\to\secsdriver_x64.dll")`。

---

## 二、纯离线授权部署流程（适配涉密 FAB 内网）

驱动采用 **强制持证启动（Fail-Closed）** 与 **纯离线非对称验签** 架构：
- **正式商业授权零外联**：纯本地加密验签，不发起任何外网连接或 DNS 请求；
- **设备型号（`MDLN`）权威防篡改**：S1F2 / S1F13 / S1F14 回报给工厂 Host/EAP 的 `MDLN` 严格解析自已验签的离线授权密文，禁止在模型 YAML/JSON 或代码中填写或篡改；
- **离线密文格式**：Schema v2 **Compact Base62** 离线凭证（常用后缀 `.lcl2` / `.cred`，**无字面 `"LCL2."` 前缀**，自动容忍首尾空白与换行符）；
- **内置试用授权**：本仓库 [`trial/license.lcl2`](../trial/license.lcl2) 为官方长期离线试用密文（`MDLN=GONGMAI-TRIAL`，不绑硬件，有效期至 `2027-12-31`），可直接用于评估与联调。

### 正式生产授权三步签发

```bash
# 1. 在目标设备工控机采集 64 位硬件指纹或导出 LCQ2 离线申请码
./secsctl fingerprint
./secsctl license export-req -cdkey "<授权序列号>" -model 101 > request.lcq2

# 2. 提交给商务支持签发正式离线密文 license.lcl2

# 3. 方式 A（推荐）：初始化时直接指定 license_file_path = "./license.lcl2"
#    方式 B：预导入到持久化授权目录
./secsctl license import -file ./license.lcl2 -dir ./license_data
```

---

## 三、声明式设备模型与校验

参考 [`examples/equipment_model.yaml`](../examples/equipment_model.yaml) 定义通信参数、SVID/DVID/ECID、告警、事件与报告链接（切勿填写 `mdln` 字段），并在启动前执行静态校验：

```bash
./secsctl validate -file examples/equipment_model.yaml
```

完整字段说明见 [`MODEL_SCHEMA.md`](./MODEL_SCHEMA.md)。

---

## 四、多语言 15 分钟快速集成

### 4.1 C# / .NET（.NET 8 & .NET Framework 4.7.2+）

```csharp
using System;
using Gongmai.SecsDriver;

using var driver = new SecsDriver(new SecsInitOptions
{
    ModelConfigPath = "examples/equipment_model.yaml",
    LicenseFilePath = "trial/license.lcl2",
    StateDbPath     = "./data/secs_state.db",
    RecipeDir       = "./data/recipes",
    SmlLogDir       = "./logs/sml"
});

driver.SetCallbacks(new SecsCallbacks
{
    OnRemoteCommand = (rcmd, objspec, paramsJson, paramsItem) => 0,
    OnEcidValidate = (ecid, curVal, newVal) => 0,
    OnTerminalDisplay = (tid, linesJson) => 0,
    OnDateTimeSet = timeStr => 0,
    OnOnlineRequestGate = procState => procState != SecsProcessState.Executing
});

driver.SetVar(1001, 25.5);
driver.Start();
driver.TriggerEvent(4001, "{\"1002\":\"WAFER-001\"}");
driver.Stop();
```

### 4.2 C++17（单头文件 RAII）

```cpp
#include "secs_driver.hpp"
using namespace gongmai::secs;

int main() {
    InitOptions opts;
    opts.model_config_path = "examples/equipment_model.yaml";
    opts.license_file_path = "trial/license.lcl2";
    opts.state_db_path     = "./data/secs_state.db";

    SecsDriver driver(opts);
    Callbacks cbs;
    cbs.on_remote_command = [](const std::string&, const std::string&,
                               const std::string&, const SecsItem&) -> uint8_t { return 0; };
    cbs.on_date_time_set = [](const std::string&) -> uint8_t { return 0; };
    driver.SetCallbacks(std::move(cbs));

    driver.SetVar(1001, SecsItem::F4(25.5f));
    driver.Start();
    driver.TriggerEvent(4001, R"({"1002":"WAFER-001"})");
    driver.Stop();
}
```

### 4.3 Python 3（零依赖 `ctypes`）

```python
from secsdriver import SecsDriver

with SecsDriver(
    model_config_path="examples/equipment_model.yaml",
    license_file_path="trial/license.lcl2",
    state_db_path="./data/secs_state.db",
) as drv:
    drv.set_callbacks(
        on_remote_command=lambda rcmd, obj, pjson, pitem: 0,
        on_ecid_validate=lambda ecid, cur, new: 0,
        on_terminal_display=lambda tid, lines: 0,
        on_date_time_set=lambda ts: 0,
    )
    drv.set_var(1001, 25.5)
    drv.start()
    drv.trigger_event(4001, {"1002": "WAFER-001"})
    drv.stop()
```

---

## 五、14 项 SEMI GEM 合规自检与 Windows 出厂验收

### 5.1 任意语言上位机启动后执行 `secsctl host-check`

```bash
./native/secsctl host-check -addr 127.0.0.1:5000 -device-id 0 -svid 1001 -ecid 2001 -rcmd START
# 支持 -json 输出供自动化产线 CI 归档
```

### 5.2 Windows 10/11（x64/x86）一键验收与代码签名

```powershell
# 验收 x64 交付包 + 14 项 GEM 合规自检 + .NET 单元测试
powershell -ExecutionPolicy Bypass -File scripts\verify_windows.ps1 -Arch x64 -DistDir native

# 可选：对 DLL 与 secsctl.exe 执行企业 Authenticode 签名并验签
powershell -ExecutionPolicy Bypass -File scripts\verify_windows.ps1 -Arch both -DistDir native `
  -SignCertPfx C:\certs\oem.pfx -TimestampUrl http://timestamp.digicert.com
```
