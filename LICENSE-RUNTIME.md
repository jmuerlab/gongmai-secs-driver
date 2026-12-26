# 原生商业运行时与离线授权边界说明 / Commercial Native Runtime & Offline License Notice

**简体中文** | [English](#english)

## 1. MIT 开源许可适用范围

本仓库中的 [MIT License](./LICENSE) 适用于 `jmuerlab/gongmai-secs-driver` 内公开发布的全部源码与文档，包括：

- C ABI v1 头文件（`abi/include/secs_driver.h`）与纯 C 示例；
- C++17（`cpp/`）、Python 3（`python/`）与 C# / .NET（`csharp/`）SDK 封装源码、示例与公开测试套件；
- 声明式设备模型模板（`examples/`）、辅助脚本（`scripts/`）与中英双语文档（`docs/`）。

您可以在商业或闭源设备上位机软件中自由引用、修改与分发上述 MIT 开源 SDK 封装代码。

## 2. 闭源原生动态库与命令行工具

通过 [GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases) 分发的预编译原生动态库与命令行工具，包括：

- `secsdriver_x64.dll`、`secsdriver_x86.dll`（及配套 `.lib` / `.def`）
- `libsecsdriver.so`（Linux）
- `libsecsdriver.dylib`（macOS）
- `secsctl` / `secsctl.exe`

属于 JmuerLab 专有商业二进制运行时，受单独的商业授权协议约束，并在启动阶段强制执行 **Fail-Closed 离线非对称加密验签**。

## 3. 试用授权与正式生产授权

- **官方离线试用授权（`trial/license.lcl2`）**：随本仓库附带，供工程评估、POC 联调、CI 测试与 14 项 SEMI GEM 合规验证使用（`MDLN=GONGMAI-TRIAL`，不绑硬件，有效期至 `2027-12-31 UTC`），不可用于量产产线部署。
- **正式商业生产授权**：签发永久离线密文（支持按单台设备硬件指纹 v4 绑定或按设备型号授权），内嵌您的权威设备型号 `MDLN`，零外联网络访问（`telemetry_enabled=false`），并提供 OT 运行期不停机安全降级保护。

---

<a id="english"></a>

## English

### 1. Scope of the MIT License

The [MIT License](./LICENSE) applies strictly to the open-source source code and documentation published in `jmuerlab/gongmai-secs-driver` (C ABI header, C++17/Python 3/C# wrappers, examples, public tests, scripts, and docs). You may freely embed and redistribute these wrappers inside commercial or closed-source equipment software.

### 2. Proprietary Native Runtime Binaries

Precompiled native shared libraries and CLI tools distributed via [GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases) (`secsdriver_x64.dll`, `secsdriver_x86.dll`, `libsecsdriver.so`, `libsecsdriver.dylib`, `secsctl` / `secsctl.exe`) are proprietary commercial binaries owned by JmuerLab and enforce Fail-Closed offline cryptographic license verification.

### 3. Trial vs. Commercial Production Licenses

- **Official Trial License (`trial/license.lcl2`)**: Hardware-unbound evaluation credential (`MDLN=GONGMAI-TRIAL`, valid through `2027-12-31 UTC`) for engineering evaluation, CI, and GEM compliance testing only.
- **Commercial Production Licenses**: Permanent air-gapped offline credentials (device-bound or model-bound) with your authoritative equipment `MDLN`, zero outbound network access (`telemetry_enabled=false`), and OT non-stop runtime protection.
