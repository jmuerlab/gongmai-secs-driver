# 原生动态库放置目录（`native/`） / Native Runtime Binaries Directory

**简体中文** | [English](#english)

预编译原生动态库与命令行工具（`secsdriver_x64.dll`、`secsdriver_x86.dll`、`libsecsdriver.so`、`libsecsdriver.dylib`、`secsctl` / `secsctl.exe` 以及 Windows MSVC `.def`/`.lib` 导入库）通过 **[GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases)** 发布，不提交进 Git 仓库历史。

## 一键下载与校验（Linux / macOS）

```bash
./scripts/download_native.sh v1.0.0
```

## 手动解压目录约定

从 Release 下载并完成 `SHA256SUMS.txt` 校验后，请按平台放置到本目录：

- **Linux amd64**：`native/libsecsdriver.so`、`native/secsctl`
- **macOS arm64**：`native/libsecsdriver.dylib`、`native/secsctl`
- **Windows x64**：`native/windows-amd64/secsdriver_x64.dll`、`secsdriver_x64.lib`、`secsdriver_x64.def`、`secsctl.exe`
- **Windows x86**：`native/windows-386/secsdriver_x86.dll`、`secsdriver_x86.lib`、`secsdriver_x86.def`、`secsctl.exe`

也可以直接把动态库放到您的应用程序同目录，或设置环境变量 `SECS_DRIVER_LIB` 指向绝对路径。

---

<a id="english"></a>

## English

Precompiled native binaries (`secsdriver_x64.dll`, `secsdriver_x86.dll`, `libsecsdriver.so`, `libsecsdriver.dylib`, `secsctl` / `secsctl.exe`, and Windows MSVC `.def` / `.lib` import libraries) are distributed via **[GitHub Releases](https://github.com/jmuerlab/gongmai-secs-driver/releases)** rather than committed into Git history.

```bash
# Linux / macOS automated download & SHA-256 verification
./scripts/download_native.sh v1.0.0
```

Expected layout after extraction:
- **Linux amd64**: `native/libsecsdriver.so`, `native/secsctl`
- **macOS arm64**: `native/libsecsdriver.dylib`, `native/secsctl`
- **Windows x64**: `native/windows-amd64/secsdriver_x64.dll`, `secsdriver_x64.lib`, `secsdriver_x64.def`, `secsctl.exe`
- **Windows x86**: `native/windows-386/secsdriver_x86.dll`, `secsdriver_x86.lib`, `secsdriver_x86.def`, `secsctl.exe`
