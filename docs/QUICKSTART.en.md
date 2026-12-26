# Gongmai SECS/GEM Driver — 15-Minute Quickstart & Offline Licensing Guide

[简体中文](./QUICKSTART.md) | **English**

> **Version**: V1.0 GA — C ABI `v1` (`SECS_ABI_VERSION = 1`, **66 `SECS_API` exported symbols**)  
> **Standards**: SEMI E5 (SECS-II), SEMI E30 (GEM), SEMI E37 (HSMS-SS Passive / Active)  
> **Languages**: C99 / C++17 / Python 3.9+ / C# (`.NET 8` & `.NET Framework 4.7.2+`)

This guide helps semiconductor equipment OEM software engineers deploy the native Gongmai SECS/GEM Driver library, configure air-gapped offline licensing, author a declarative equipment model, integrate the SDK in 15 minutes, and run the 14-item `secsctl` SEMI GEM compliance suite.

### V1.0 GA Scope vs. Roadmap

- **V1.0 GA (Included)**: HSMS-SS (TCP/IP Passive/Active) + full SEMI E5/E30/E37 Standard GEM + bidirectional custom SxFy (`secs_send_custom_item/json` + `secs_register_custom_handler` / `on_custom_message`) + `S2F31` clock callback (`on_date_time_set`) + equipment-initiated `S2F17`/`S2F25`/`S7F1`/`S7F3`/`S7F5`/`S7F27` + 66-symbol C ABI v1 (with Windows MSVC `.def`/`.lib`) + C++17/Python 3/C# SDKs + Schema v2 offline licensing + `secsctl` 14-item GEM compliance check + `scripts/verify_windows.ps1`.
- **V1.1 (Planned)**: SECS-I RS-232 serial transport, automated EV Authenticode release signing, visual YAML model configurator.
- **V1.2 (Planned)**: GEM300 (E39/E40/E87/E90/E94/E142/E157/E171) C ABI callbacks & controllers.

---

## 1. Download & Place Native Binaries

Download the archive for your platform from [GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases) into `native/` (or run `./scripts/download_native.sh v1.0.0` on Linux/macOS):

| Platform | Shared Library | Companion Files | Notes |
| :--- | :--- | :--- | :--- |
| Windows x64 | `secsdriver_x64.dll` | `secsdriver_x64.lib`, `secsdriver_x64.def`, `secs_driver.h`, `secsctl.exe` | 64-bit MSVC C/C++, C#, Python |
| Windows x86 | `secsdriver_x86.dll` | `secsdriver_x86.lib`, `secsdriver_x86.def`, `secs_driver.h`, `secsctl.exe` | Legacy 32-bit equipment controllers (strict `cdecl`, zero `@N` mangling) |
| Linux amd64 | `libsecsdriver.so` | `secs_driver.h`, `secsctl` | Linux IPCs & containers |
| macOS arm64 | `libsecsdriver.dylib` | `secs_driver.h`, `secsctl` | Local developer workstations |

### Windows MSVC & .NET Loading Notes

1. **Windows C / C++ (MSVC)**:
   - Each Windows release archive bundles COFF import libraries (`secsdriver_x64.lib` / `secsdriver_x86.lib`) and `.def` files verified for exact 66/66 symbol parity.
   - Link against `.lib` in Visual Studio/CMake and place the matching `.dll` alongside your executable.
   - To regenerate an import library locally with a specific MSVC toolset: `lib /def:secsdriver_x64.def /machine:x64 /out:secsdriver_x64.lib` (or `/machine:x86` for 32-bit).
2. **Windows `.NET 8` vs. `.NET Framework 4.7.2+` (`netstandard2.0`)**:
   - **`.NET 8`**: Automatically resolves `SECS_DRIVER_LIB` → `{BaseDir}` → `runtimes/win-{arch}/native/` → `native/` → `dist/` for `secsdriver_x64.dll` / `secsdriver_x86.dll` / `secsdriver.dll`.
   - **`.NET Framework 4.7.2+`**: Automatically preloads `SECS_DRIVER_LIB` → `runtimes/win-{arch}/native/secsdriver.dll` → `{arch}/secsdriver.dll` → `{BaseDir}/secsdriver.dll`. Copy & rename the architecture-matched DLL to `secsdriver.dll` in one of those paths, or call `NativeMethods.PreloadWindowsLibrary(...)` at startup.

---

## 2. Air-Gapped Offline Licensing

- **Fail-Closed Offline Verification**: Formal production licenses run 100% offline with zero outbound network connections or DNS queries.
- **Authoritative `MDLN`**: The equipment model (`MDLN`) returned in `S1F2` / `S1F13` / `S1F14` is strictly parsed from the verified offline license and cannot be set or overridden in model YAML/JSON files.
- **Credential Format**: Schema v2 **Compact Base62** offline credential (typically `.lcl2` / `.cred`; **no literal `"LCL2."` prefix**; leading/trailing whitespace and newlines are automatically stripped).
- **Bundled Evaluation License**: Point `license_file_path` to [`trial/license.lcl2`](../trial/license.lcl2) (`MDLN=GONGMAI-TRIAL`, hardware-unbound, valid through `2027-12-31 UTC`) to evaluate immediately.

### Production License Issuance (3 Steps)

```bash
# 1. Collect 64-hex hardware fingerprint v4 or export an encrypted LCQ2 offline request
./secsctl fingerprint
./secsctl license export-req -cdkey "<YOUR-CDKEY>" -model 101 > request.lcq2

# 2. Submit fingerprint / request.lcq2 to commercial support to receive license.lcl2

# 3. Option A (recommended): pass license_file_path = "./license.lcl2" directly in InitOptions
#    Option B: import into a persistent license data directory
./secsctl license import -file ./license.lcl2 -dir ./license_data
```

---

## 3. Declarative Equipment Model

Define HSMS-SS transport settings, SVID/DVID/ECID variables, alarms, events, and report links in YAML or JSON (see [`examples/equipment_model.yaml`](../examples/equipment_model.yaml) and [`MODEL_SCHEMA.en.md`](./MODEL_SCHEMA.en.md)). **Never add `mdln` or `model` to the file.**

Validate before launch:

```bash
./native/secsctl validate -file examples/equipment_model.yaml
```

---

## 4. Multi-Language Integration Examples

### 4.1 C# / .NET (`.NET 8` & `.NET Framework 4.7.2+`)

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

### 4.2 C++17 (Single-Header RAII)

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

### 4.3 Python 3 (Zero-Dependency `ctypes`)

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

## 5. 14-Item SEMI GEM Compliance Check & Windows Turnkey Acceptance

```bash
# Run against any running equipment instance (supports -json for CI archiving)
./native/secsctl host-check -addr 127.0.0.1:5000 -device-id 0 -svid 1001 -ecid 2001 -rcmd START
```

```powershell
# Windows 10/11 turnkey acceptance + optional Authenticode signing
powershell -ExecutionPolicy Bypass -File scripts\verify_windows.ps1 -Arch x64 -DistDir native

powershell -ExecutionPolicy Bypass -File scripts\verify_windows.ps1 -Arch both -DistDir native `
  -SignCertPfx C:\certs\oem.pfx -TimestampUrl http://timestamp.digicert.com
```
