# Changelog

All notable changes to **Gongmai SECS/GEM Driver SDK** will be documented in this file.

## [v1.0.0] - 2026-12-26

### Added
- **Frozen C ABI v1 (`SECS_ABI_VERSION = 1`)**: 66 `SECS_API` exported `cdecl` symbols and 16-field `secs_callbacks_t` covering SEMI E5 (SECS-II), SEMI E30 (GEM), and SEMI E37 (HSMS-SS Passive / Active).
- **Three-Track Data Interface**:
  - Track 1: Zero-allocation scalar variable updates (`i64`, `u64`, `f64`, `bool`, `str`, `bin`) & atomic JSON batch update.
  - Track 2: Zero-JSON native `secs_item_t` / `SecsItem` tree builder & zero-cursor reader (`at(i)` / `[i]`) + JSON/SML conversion.
  - Track 3: Declarative Typed-JSON custom message & transient event DVID interface.
- **Full Bidirectional & Equipment-Initiated GEM Operations**:
  - Synchronous return-code decision callbacks (`OnRemoteCommand`, `OnEcidValidate`, `OnRecipeAction`, `OnTerminalDisplay`, `OnOnlineRequestGate`, `OnDateTimeSet` S2F31, `OnCustomMessage` inbound custom SxFy).
  - Active Equipment requests: `RequestDateTime` (S2F17), `SendLoopback` (S2F25), `RecipeInquireLoad` (S7F1), `RecipeUpload` (S7F3), `RecipeDownload` (S7F5), `RecipeVerifySend` (S7F27), `SendCustomItem` / `SendCustomJson`.
  - Operational APIs: `IsConnected`, `SetCommsEnabled`, `GetSpoolStatus`, `PurgeSpool`, `GetMetrics`, `RecipeList`.
- **Multi-Language Zero-Dependency Open-Source SDKs**:
  - Pure C99 header & example (`abi/`)
  - C++17 Header-only RAII SDK (`cpp/`)
  - Python 3.9+ `ctypes` SDK (`python/`)
  - C# / .NET (`net8.0` & `netstandard2.0` for `.NET Framework 4.7.2+`) SDK (`csharp/`)
- **Multi-Platform Release Binaries & Turnkey Verification**:
  - Windows x64 & x86 (`.dll`, MSVC `.def`/`.lib`, `secsctl.exe`) with automated 66/66 PE symbol parity verification (`missing=0, mangled=0`).
  - Linux amd64 (`libsecsdriver.so`, `secsctl`) & macOS arm64 (`libsecsdriver.dylib`, `secsctl`).
  - Official unbound offline evaluation credential (`trial/license.lcl2`, `MDLN=GONGMAI-TRIAL`).
  - Turnkey Windows acceptance & optional Authenticode signing script (`scripts/verify_windows.ps1`).
