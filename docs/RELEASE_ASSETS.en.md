# GitHub Release Assets & Verification Guide

[简体中文](./RELEASE_ASSETS.md) | **English**

Every official release on **[GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases)** ships 4 precompiled platform bundles plus a unified `SHA256SUMS.txt` checksum manifest:

| Asset | Platform | Contents | Target Use Case |
| :--- | :--- | :--- | :--- |
| `gongmai-secs-driver-<ver>-windows-amd64.zip` | Windows x64 | `secsdriver_x64.dll`, `secsdriver_x64.lib`, `secsdriver_x64.def`, `secs_driver.h`, `secsctl.exe` | 64-bit Windows equipment controllers (MSVC C/C++, C# .NET 8 / .NET Framework x64, Python x64) |
| `gongmai-secs-driver-<ver>-windows-386.zip` | Windows x86 (32-bit) | `secsdriver_x86.dll`, `secsdriver_x86.lib`, `secsdriver_x86.def`, `secs_driver.h`, `secsctl.exe` | Legacy 32-bit Windows IPCs (strict `cdecl`, exact 66/66 symbols, zero `@N` mangling) |
| `gongmai-secs-driver-<ver>-linux-amd64.tar.gz` | Linux x86_64 | `libsecsdriver.so`, `secs_driver.h`, `secsctl` | Linux IPCs, containers & edge gateways |
| `gongmai-secs-driver-<ver>-darwin-arm64.tar.gz` | macOS Apple Silicon | `libsecsdriver.dylib`, `secs_driver.h`, `secsctl` | macOS developer workstations |
| `SHA256SUMS.txt` | All | SHA-256 digests for all archives above | Integrity verification |

## Integrity Verification

```bash
# Linux
sha256sum -c SHA256SUMS.txt --ignore-missing

# macOS
shasum -a 256 -c SHA256SUMS.txt --ignore-missing
```

```powershell
# Windows PowerShell
Get-FileHash .\gongmai-secs-driver-v1.0.0-windows-amd64.zip -Algorithm SHA256
```

## Release Quality Gates

Every release asset passes the following automated gates before publication:
1. **Exact 66/66 Symbol Parity**: Windows x64/x86 `.def` export tables match `abi/include/secs_driver.h` (`missing=0`, `extra=0`, `mangled=0`);
2. **Binary Security Scan**: Zero embedded plaintext profiles or internal test hooks across all production binaries;
3. **End-to-End Trial Verification**: Verified against [`trial/license.lcl2`](../trial/license.lcl2) across C99, C++17, Python 3, `.NET 8` C#, and all 14 `secsctl host-check` SEMI GEM compliance tests.
