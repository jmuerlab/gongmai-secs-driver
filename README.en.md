# Gongmai SECS/GEM Driver SDK

[简体中文](./README.md) | **English**

[![C ABI](https://img.shields.io/badge/C%20ABI-v1%20(66%20Symbols)-blue)](#c-abi-v1--multi-language-ecosystem)
[![SEMI](https://img.shields.io/badge/SEMI-E5%20%7C%20E30%20%7C%20E37-0A7E3A)](#v10-ga-commercial-scope--roadmap)
[![License](https://img.shields.io/badge/SDK%20License-MIT-green)](./LICENSE)

**Gongmai SECS/GEM Driver** is a commercial-grade **SECS/GEM (SEMI E5 / E30 / E37)** middleware SDK designed for semiconductor equipment manufacturer (OEM) host/controller software.

Its high-performance Go protocol core is compiled into cross-platform native **C ABI v1 shared libraries** (Windows x64/x86 `.dll` + MSVC `.lib`/`.def`, Linux `.so`, macOS `.dylib`). This open-source repository publishes the **frozen 66-symbol C ABI header** together with zero-dependency **C++17 / Python 3 / C# (`.NET 8` & `.NET Framework 4.7.2+`)** SDK bindings, runnable examples, public acceptance tests, and an official unbound offline evaluation license (`trial/license.lcl2`), enabling equipment teams to **integrate with fab Host/EAP systems in 15 minutes**.

---

## Key Features

- **20-Line Fab Integration**: Declarative YAML/JSON equipment model + synchronous return-code decision callbacks (the runtime automatically fills `SystemBytes` and transmits Secondary replies, eliminating `nMsgId` tracking bugs and T3 timeouts).
- **Three-Track SECS-II Data APIs**:
  - **Track 1 (High-Speed Scalar Direct)**: Zero-serialization updates for high-frequency SVIDs/ECIDs;
  - **Track 2 (Native `SecsItem` Trees)**: Fluent tree builder + zero-cursor `at(i)` / `[i]` indexing + JSON/SML round-trip with zero cursor leaks;
  - **Track 3 (Declarative Typed-JSON)**: One-line atomic batch variable updates, transient event DVIDs, and custom SxFy payloads.
- **Fab-Grade Resilience**: Built-in SQLite WAL write-ahead persistence, atomic external binary recipe storage, HSMS disconnect spooling with FIFO lossless replay across process restarts, and daily rolling SML/Hex audit logs.
- **Air-Gapped Offline Licensing**: Fail-Closed offline cryptographic verification, tamper-proof authoritative equipment `MDLN` parsed exclusively from the verified license, and OT non-stop runtime protection (zero `os.Exit` / uncaught panic in shared libraries).
- **Built-in 14-Item SEMI GEM Compliance Suite**: Shipped with `secsctl host-check` covering HSMS Select/Linktest and S1/S2/S5/S6/S7/S9/S10 fab acceptance tests in one command.

---

## C ABI v1 & Multi-Language Ecosystem

| Language / Binding | Directory | Target Runtime / Toolchain | Third-Party Deps |
| :--- | :--- | :--- | :---: |
| **Native C99 ABI** | [`abi/`](./abi/) | GCC / Clang / MSVC (also ideal for LabVIEW / Delphi / Rust / Java JNA FFI) | Zero |
| **C++17** | [`cpp/`](./cpp/) | Header-only RAII (GCC / Clang / MSVC + CMake) | Zero |
| **Python 3** | [`python/`](./python/) | Python 3.9+ (stdlib `ctypes`) | Zero |
| **C# / .NET** | [`csharp/`](./csharp/) | `.NET 8` & `.NET Framework 4.7.2+` (`netstandard2.0`) | Zero |

---

## Repository Structure

```text
gongmai-secs-driver/
├── abi/          # Frozen C ABI v1 header (66 symbols), C99 example & CMakeLists
├── cpp/          # C++17 Header-only RAII SDK, example & public acceptance test
├── python/       # Zero-dependency Python 3 ctypes SDK (pyproject.toml), example & public test
├── csharp/       # C# / .NET (net8.0 + netstandard2.0) solution, example & unit tests
├── examples/     # Standard declarative equipment model template (equipment_model.yaml)
├── trial/        # Official unbound offline trial license (license.lcl2, MDLN=GONGMAI-TRIAL)
├── native/       # Target directory for precompiled binaries (downloaded from GitHub Releases)
├── scripts/      # Linux/macOS download+SHA256 script & Windows acceptance/signing script
└── docs/         # Bilingual Quickstart, 66-symbol C ABI Reference, Model Schema & Release Matrix
```

---

## Quick Start (3 Steps)

### 1. Download Native Runtime Binaries

Download the release archive for your platform from [GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases) into `native/`, or run the automated download + SHA-256 verification script:

```bash
# Linux / macOS (auto-detects OS/arch and verifies SHA-256)
./scripts/download_native.sh v1.0.0
```

| Platform | Release Archive | Included Files |
| :--- | :--- | :--- |
| Windows x64 | `gongmai-secs-driver-v1.0.0-windows-amd64.zip` | `secsdriver_x64.dll`, `secsdriver_x64.lib`, `secsdriver_x64.def`, `secs_driver.h`, `secsctl.exe` |
| Windows x86 | `gongmai-secs-driver-v1.0.0-windows-386.zip` | `secsdriver_x86.dll`, `secsdriver_x86.lib`, `secsdriver_x86.def`, `secs_driver.h`, `secsctl.exe` |
| Linux amd64 | `gongmai-secs-driver-v1.0.0-linux-amd64.tar.gz` | `libsecsdriver.so`, `secs_driver.h`, `secsctl` |
| macOS arm64 | `gongmai-secs-driver-v1.0.0-darwin-arm64.tar.gz` | `libsecsdriver.dylib`, `secs_driver.h`, `secsctl` |

### 2. Run Examples with the Bundled Offline Trial License

```bash
# Python 3 example (uses bundled trial/license.lcl2)
PYTHONPATH=python python3 python/examples/basic_equipment.py examples/equipment_model.yaml trial/license.lcl2

# C++17 example (CMake)
cmake -S cpp -B build-cpp -DSECS_ABI_LIB_DIR="$(pwd)/native"
cmake --build build-cpp
./build-cpp/basic_equipment examples/equipment_model.yaml trial/license.lcl2

# C# / .NET example
dotnet run --project csharp/examples/BasicEquipment/BasicEquipment.csproj -- examples/equipment_model.yaml trial/license.lcl2
```

### 3. Run 14-Item SEMI GEM Compliance Self-Check

```bash
# Linux / macOS public verification (includes live 14/14 secsctl host-check)
PYTHONPATH=python python3 python/tests/test_python_public.py

# Windows 10/11 turnkey acceptance (optional -SignCertPfx for Authenticode signing)
powershell -ExecutionPolicy Bypass -File scripts\verify_windows.ps1 -Arch x64 -DistDir native
```

Documentation:
- [15-Minute Quickstart & Offline Licensing Guide](./docs/QUICKSTART.en.md)
- [C ABI v1 (66 Symbols) Complete Reference](./docs/C_ABI_REFERENCE.en.md)
- [Declarative Equipment Model Schema](./docs/MODEL_SCHEMA.en.md)
- [Release Assets & Checksum Guide](./docs/RELEASE_ASSETS.en.md)

---

## V1.0 GA Commercial Scope & Roadmap

| Release | Status | Scope |
| :--- | :---: | :--- |
| **V1.0 GA** | **Current** | HSMS-SS (TCP/IP Passive/Active) + SEMI E5/E30/E37 Standard GEM + bidirectional custom SxFy + `S2F31` clock callback + equipment-initiated S2/S7 + 66-symbol C ABI v1 + C++17/Python 3/C# SDKs + Windows MSVC `.def`/`.lib` + offline licensing + `secsctl` 14-item suite + `verify_windows.ps1` |
| **V1.1** | Planned | SECS-I (RS-232 serial) driver, automated EV Authenticode release signing, visual YAML equipment model editor |
| **V1.2** | Planned | GEM300 (E39/E40/E87/E90/E94/E142/E157/E171) C ABI callbacks & controller state machines |

---

## Licensing

- All SDK source code, C ABI header, examples, and documentation in this repository are licensed under the **[MIT License](./LICENSE)**.
- Precompiled native shared libraries and CLI binaries are commercial runtime binaries governed by **[LICENSE-RUNTIME.md](./LICENSE-RUNTIME.md)**.
- For permanent production offline licenses (device-bound or model-bound with your authoritative equipment `MDLN` and zero outbound network access), please contact JmuerLab commercial support.
