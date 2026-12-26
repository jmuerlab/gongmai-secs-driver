# GitHub Release 产物清单与校验说明

**简体中文** | [English](./RELEASE_ASSETS.en.md)

每个正式版本（如 `v1.0.0`）在 **[GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases)** 发布以下 4 个平台预编译包与统一校验文件 `SHA256SUMS.txt`：

| 文件名 | 目标平台 | 包含文件 | 适用场景 |
| :--- | :--- | :--- | :--- |
| `gongmai-secs-driver-<ver>-windows-amd64.zip` | Windows x64 | `secsdriver_x64.dll`、`secsdriver_x64.lib`、`secsdriver_x64.def`、`secs_driver.h`、`secsctl.exe` | 64 位 Windows 上位机（MSVC C/C++、C# .NET 8 / .NET Framework x64、Python x64） |
| `gongmai-secs-driver-<ver>-windows-386.zip` | Windows x86 (32-bit) | `secsdriver_x86.dll`、`secsdriver_x86.lib`、`secsdriver_x86.def`、`secs_driver.h`、`secsctl.exe` | 32 位既有 Windows 工控机上位机（严格 `cdecl`，66/66 符号零 `@N` 修饰） |
| `gongmai-secs-driver-<ver>-linux-amd64.tar.gz` | Linux x86_64 | `libsecsdriver.so`、`secs_driver.h`、`secsctl` | Linux 工控机、容器及边缘网关 |
| `gongmai-secs-driver-<ver>-darwin-arm64.tar.gz` | macOS Apple Silicon | `libsecsdriver.dylib`、`secs_driver.h`、`secsctl` | macOS 开发联调环境 |
| `SHA256SUMS.txt` | 全平台 | 所有压缩包的 SHA-256 摘要 | 下载完整性校验 |

## 完整性校验示例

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

## 发版质量门禁

所有 Release 二进制在发布前均须通过：
1. **符号 100% 精确一致**：Windows x64/x86 `.def` 与 `abi/include/secs_driver.h` 精确匹配 **66/66** `SECS_API` 符号（`missing=0 extra=0 mangled=0`）；
2. **全平台安全扫描**：生产动态库与 `secsctl` 二进制无测试钩子残留、无明文配置串泄露；
3. **真实试用授权端到端回归**：使用本仓 [`trial/license.lcl2`](../trial/license.lcl2) 跑通 C99、C++17、Python 3、`.NET 8` C# 与 14 项 `secsctl host-check` 合规检查。
