<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://cdn.jsdelivr.net/gh/jmuerlab/gongmai-secs-driver@main/docs/brand/icons/logo-horizontal-dark.svg" />
    <img alt="GONGMAI SECS Driver — Commercial Semiconductor SECS/GEM Equipment SDK" src="https://cdn.jsdelivr.net/gh/jmuerlab/gongmai-secs-driver@main/docs/brand/icons/logo-horizontal-light.svg" width="520" />
  </picture>
</p>

<p align="center">
  <a href="./docs/C_ABI_REFERENCE.en.md"><img alt="C ABI v1" src="https://img.shields.io/badge/C%20ABI-v1%20%2866%20Symbols%29-2574FF" /></a>
  <a href="#5-secsgem-in-60-seconds"><img alt="SEMI E5 E30 E37" src="https://img.shields.io/badge/SEMI-E5%20%7C%20E30%20%7C%20E37-0EA5E9" /></a>
  <a href="./LICENSE"><img alt="SDK Wrappers MIT" src="https://img.shields.io/badge/SDK%20Wrappers-MIT-10B981" /></a>
  <a href="https://docs.jmuer.cn/en/gongmai/secs-driver/"><img alt="Official Docs" src="https://img.shields.io/badge/Docs-docs.jmuer.cn-2574FF" /></a>
  <a href="https://www.jmuer.cn/"><img alt="JMuer Website" src="https://img.shields.io/badge/Website-www.jmuer.cn-0F172A" /></a>
  <a href="https://github.com/jmuerlab/gongmai-secs-driver/releases"><img alt="Native Binaries" src="https://img.shields.io/github/v/release/jmuerlab/gongmai-secs-driver?include_prereleases&label=Native%20Binaries&color=0F172A" /></a>
  <a href="https://github.com/jmuerlab/gongmai-secs-driver"><img alt="GitHub Stars" src="https://img.shields.io/github/stars/jmuerlab/gongmai-secs-driver?style=social" /></a>
</p>

<p align="center">
  <a href="./README.md">简体中文</a> ｜ <strong>English</strong>
</p>

# GONGMAI SECS Driver — Commercial SECS/GEM Equipment SDK

> 🌐 **Official Website**: [https://www.jmuer.cn](https://www.jmuer.cn/) ｜ 📚 **Official Docs Hub**: [https://docs.jmuer.cn/en/gongmai/secs-driver/](https://docs.jmuer.cn/en/gongmai/secs-driver/) ｜ 📦 **Precompiled Binaries**: [GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases)

**Gongmai SECS/GEM Driver** is a commercial **SEMI E5 / E30 / E37 (SECS/GEM)** equipment-side middleware SDK built by [JMuer Technologies](https://www.jmuer.cn/) for semiconductor equipment manufacturers (OEMs).

Its high-performance Go protocol core compiles into cross-platform native **C ABI v1 shared libraries** (Windows x64/x86 `.dll` + MSVC `.lib`/`.def`, Linux `.so`, macOS `.dylib`). This MIT-licensed repository ships the **frozen 66-symbol C ABI header**, official **C++17 / Python 3 / C# (`.NET 8` & `.NET Framework 4.7.2+`) / Java 8+ (JNA)** SDK bindings, runnable examples, a 14-item GEM compliance suite, and an official unbound offline trial license (`trial/license.lcl2`), enabling equipment teams to **integrate with fab Host/EAP systems in 15 minutes**.

---

## 1. Problems We Solve

Integrating semiconductor tools with fab Host/EAP systems using legacy SECS drivers is notoriously painful. Gongmai SECS/GEM Driver eliminates the 5 biggest engineering bottlenecks:

| Common OEM Pain Point | Legacy SECS Drivers | Gongmai SECS/GEM Driver SDK |
| :--- | :--- | :--- |
| **1. High Boilerplate & Learning Curve** | Hundreds of lines of manual handler registration and message assembly | **Declarative YAML/JSON equipment model + ~20 lines of host logic** |
| **2. Missed Replies, T3 Timeouts & Deadlocks** | Manual `nMsgId` tables; missed replies stall Host; calling `TriggerEvent` inside callbacks deadlocks read loops | **Synchronous return-code callbacks** (kernel echoes `SystemBytes` & sends Secondary automatically) + built-in re-entrant FIFO queue guaranteeing **zero deadlocks** and strict SEMI E30 Secondary-before-Event ordering |
| **3. Fragile Cursor-Based SECS-II Builders** | Deep `MakeObject / Set* / CloseObject` cursor calls prone to leaks & misalignment | **3-Track Data API**: fast zero-serialization scalars + cursor-free native `SecsItem` trees + declarative Typed-JSON |
| **4. Blind Field Commissioning** | Truncated single-line logs and no built-in fab pre-check tool | Daily-rolling **complete, untruncated multi-line SEMI SML logs** + `secsctl host-check` **14-item SEMI GEM self-check** |
| **5. OS Lock-In & Fragile Hardware Dongles** | Windows-only binaries + physical USB dongles that break in cleanrooms | Native **Windows x64/x86, Linux amd64, macOS arm64** libraries; air-gapped offline cryptographic licensing, tamper-proof `MDLN`, and **OT zero-crash (`os.Exit`-free) runtime policy** |

---

## Architecture & Fab Integration Flow

```mermaid
flowchart LR
    subgraph OEM["Equipment Controller (C# / Java / C++17 / Python / C99)"]
        A["1. Declarative Model\nequipment_model.yaml\nSVID / DVID / ECID / ALID / CEID"] --> B["2. Zero-Dependency SDK\n~20 Lines · Return-Value Callbacks"]
    end

    subgraph Core["GONGMAI SECS Driver Core (C ABI v1 · 66 Symbols)"]
        C["SEMI E5 / E30 / E37 Engine\nHSMS-SS · Re-Entrant Safe · 3-Track Data API"]
        D["Fab-Grade Resilience\nSQLite WAL Spool · Multi-Line SML · Offline License"]
        C <--> D
    end

    subgraph FAB["Semiconductor Fab Host / EAP"]
        E["S1 Online · S2 Reports/RCMD · S5 Alarms\nS6 Events/Trace/Spool · S7 Recipes · S10 Terminal"]
    end

    B -- "Native C ABI FFI\n(.dll / .so / .dylib)" --> C
    C <-- "HSMS-SS (TCP/IP)\nSEMI E5·E30·E37" --> E
```

---

## 2. Target Users & Use Cases

- **Semiconductor Equipment OEM Software Teams**: Crystal growers, etch, CVD/PVD, track, metrology, prober, handler, and packaging tool controllers written in **C# (`.NET 8` / `.NET Framework 4.7.2+`)**, **C/C++ (Qt / MFC / CMake)**, **Python 3**, or FFI-bound from **LabVIEW / Delphi / Rust / Java** via the frozen 66-symbol C ABI.
- **Cross-Platform Modernization**: Upgrade legacy 32-bit/64-bit Windows equipment controllers or migrate seamlessly to Linux IPCs using a single declarative model and unified API.
- **Factory Acceptance Testing (FAT) & Field Commissioning**: Validate models with `secsctl validate`, pass 14 standard GEM checks offline with `secsctl host-check`, and archive human-readable multi-line SEMI SML audit logs before arriving on-site at the fab.

---

## 3. Quick Start (3 Steps in 15 Minutes)

### Step 1: Clone & Download Native Binaries

```bash
git clone https://github.com/jmuerlab/gongmai-secs-driver.git
cd gongmai-secs-driver

# Linux / macOS (auto-detects OS/arch, downloads from GitHub Releases & verifies SHA-256)
./scripts/download_native.sh v1.0.0
```

On **Windows**, download `gongmai-secs-driver-*-windows-amd64.zip` (or `-windows-386.zip`) from [GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases) into `native/`.

### Step 2: Validate Your Declarative Equipment Model

```bash
./native/secsctl validate -file examples/equipment_model.yaml
```

### Step 3: Integrate With the Bundled Offline Trial License (`trial/license.lcl2`)

```csharp
// C# / .NET (.NET 8 & .NET Framework 4.7.2+) — ~20 lines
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
    OnRemoteCommand = (rcmd, objspec, paramsJson, paramsItem) =>
    {
        if (rcmd == "START")
        {
            driver.SetProcessState(SecsProcessState.Executing);
            driver.TriggerEvent(4001, "{\"1002\":\"WAFER-001\"}"); // Safe re-entrant call; S2F42 sent before S6F11
            return 0;
        }
        return 1;
    },
    OnEcidValidate    = (ecid, curVal, newVal) => 0,
    OnTerminalDisplay = (tid, linesJson) => 0,
    OnDateTimeSet     = timeStr => 0,
});

driver.SetVar(1001, 25.5);
driver.Start();
```

Run the bundled 14-item SEMI GEM self-check:

```bash
# Linux / macOS (includes live 14/14 secsctl host-check)
PYTHONPATH=python python3 python/tests/test_python_public.py

# Windows 10/11 turnkey acceptance
powershell -ExecutionPolicy Bypass -File scripts\verify_windows.ps1 -Arch x64 -DistDir native
```

---

## 4. How to Obtain a License (Evaluation vs. Production)

Gongmai SECS/GEM Driver uses **Fail-Closed** startup and **100% air-gapped offline cryptographic verification**:

- **Free Evaluation (Bundled)**: Use [`trial/license.lcl2`](./trial/license.lcl2) immediately out of the box (`MDLN=GONGMAI-TRIAL`, unbound hardware fingerprint, zero network calls).
- **Commercial Production Licenses**: Available as **per-device hardware-bound** or **per-equipment-model** permanent offline licenses carrying your authoritative equipment `MDLN` (tamper-proof across YAML & runtime APIs, zero outbound internet access, OT zero-crash runtime degradation):

```bash
# 1. Collect hardware fingerprint or export encrypted offline request (LCQ2) on target IPC
./native/secsctl fingerprint
./native/secsctl license export-req -cdkey "<SERIAL-KEY>" -model <MODEL-ID> > request.lcq2

# 2. Submit request.lcq2 via JMuer commercial support to receive signed license.lcl2

# 3. Point license_file_path = "./license.lcl2" (or pre-import via `secsctl license import`)
```

- 🌐 **Commercial & Licensing Inquiries**: Visit [https://www.jmuer.cn/about](https://www.jmuer.cn/about) or see [Equipment Model & Offline Licensing](https://docs.jmuer.cn/en/gongmai/secs-driver/model-and-license).

---

## 5. SECS/GEM in 60 Seconds

New to semiconductor fab connectivity? SECS/GEM consists of **three protocol layers**:
- **SEMI E37 (HSMS-SS)**: TCP/IP transport, `Select.req/rsp` session handshake, and `Linktest` keep-alive.
- **SEMI E5 (SECS-II)**: Typed binary message tree (`S<Stream>F<Function>`) with Lists, ASCII, Binary, Integers, and Floats.
- **SEMI E30 (GEM)**: Standard equipment behavior—variables (**SVID** / **DVID** / **ECID**), dynamic reports (**RPTID** via `S2F33`), collection events (**CEID** via `S6F11`), alarms (**ALID** via `S5F1`), recipes (**PPID** via `S7`), remote commands (**RCMD** via `S2F41`/`S2F49`), and disconnect **Spooling** (`S6F23`).

📖 **New to SECS/GEM?** Read our complete engineer-friendly primer:
👉 **[SECS/GEM Protocol Primer for Equipment Engineers](./docs/SECS_GEM_PRIMER.en.md)**

---

## 6. Multi-Language Bindings & Documentation Hub

| Language / Layer | Directory | Runtime / Toolchain | External Deps |
| :--- | :--- | :--- | :---: |
| **Native C99 ABI** | [`abi/`](./abi/) | GCC / Clang / MSVC (LabVIEW / Delphi / Rust / Java JNA FFI ready) | Zero |
| **C++17** | [`cpp/`](./cpp/) | Header-only RAII (GCC / Clang / MSVC + CMake) | Zero |
| **Python 3** | [`python/`](./python/) | Python 3.9+ (stdlib `ctypes`) | Zero |
| **C# / .NET** | [`csharp/`](./csharp/) | `.NET 8` & `.NET Framework 4.7.2+` (`netstandard2.0`) | Zero |
| **Java 8+ (JNA)** | [`java/`](./java/) | Java 8 / 11 / 17 / 21+ (Maven, directly loads existing `.dll`/`.so`/`.dylib`) | `jna` only |

### Official Links & Technical Guides

- 🌐 **JMuer Official Website**: [https://www.jmuer.cn](https://www.jmuer.cn/)
- 📚 **Online Documentation Center**: [https://docs.jmuer.cn/en/gongmai/secs-driver/](https://docs.jmuer.cn/en/gongmai/secs-driver/)
- 📖 **Repository Guides**:
  - [SECS/GEM Protocol Primer for Equipment Engineers](./docs/SECS_GEM_PRIMER.en.md)
  - [15-Minute Quickstart & Offline Licensing Guide](./docs/QUICKSTART.en.md)
  - [C ABI v1 (66 Symbols) Complete Reference](./docs/C_ABI_REFERENCE.en.md)
  - [Declarative Equipment Model Schema](./docs/MODEL_SCHEMA.en.md)
  - [Release Assets & Checksum Guide](./docs/RELEASE_ASSETS.en.md)

---

## 7. V1.0 GA Scope & Roadmap

| Release | Status | Scope |
| :--- | :---: | :--- |
| **V1.0 GA** | **Current** | HSMS-SS (Passive/Active) + full SEMI E5/E30/E37 GEM (`S2F33/35/37`, `S2F41/49/21`, `S2F23→S6F1`, `S5`, bidirectional `S7` + delete, `S6F23` Spool Purge/Transmit, `S9`, `S10`, `S2F31`, bidirectional custom `SxFy`) + 66-symbol C ABI v1 + 4-language SDK + multi-line SEMI SML audit logs + offline licensing + `secsctl` 14-item suite + `verify_windows.ps1` |
| **V1.1** | Planned | SECS-I (RS-232 serial) driver, automated EV Authenticode signing, visual YAML model editor |
| **V1.2** | Planned | GEM300 (E39/E40/E87/E90/E94/E142/E157/E171) C ABI callbacks & controller state machines |

---

## Licensing

- All SDK source code, C ABI header, examples, and documentation are licensed under the **[MIT License](./LICENSE)**.
- Precompiled native libraries and `secsctl` binaries are governed by **[LICENSE-RUNTIME.md](./LICENSE-RUNTIME.md)**.
