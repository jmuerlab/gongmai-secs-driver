# 官方长期离线试用授权（`license.lcl2`） / Official Trial Offline License

**简体中文** | [English](#english)

本目录包含官方签发的离线评估授权密文（`license.lcl2`），用于快速测试与评估开源 Gongmai SECS/GEM Driver SDK（C99 / C++17 / Python 3 / C#）。

## 试用权限说明

- **授权编号**：`lic_d73b524cb9988196941c`
- **密文格式**：Schema v2 Compact Base62 离线凭证（`RSA-PSS-SHA256-2048` 签名，**无字面 `"LCL2."` 前缀**）
- **硬件绑定**：不绑定硬件指纹（可在任意 Windows / Linux / macOS 开发机运行）
- **有效期**：`2026-12-25` 至 `2027-12-31`（UTC）
- **权威设备型号（`MDLN`）**：`GONGMAI-TRIAL`（严格解析自已验签密文，不可通过配置文件或代码覆盖）
- **最大并发实例数**：`2`
- **已开启特性**：`feat_custom_msg`、`feat_secs1`、`feat_gem300`
- **遥测开关**：`telemetry_enabled=true`（试用评估属性；正式产线离线商业授权强制为 `false`，零外联）

## 快速用法

在 C / C++17 / Python 3 / C# 初始化参数中将 `license_file_path` 指向 `trial/license.lcl2` 即可启动。切勿在设备模型 YAML/JSON 中填写 `mdln` 字段——驱动会自动将 `S1F14 MDLN` 与 `SVID 14` 设为 `GONGMAI-TRIAL`。

正式量产部署（按设备指纹或型号签发永久离线授权与专属 `MDLN`），请通过 `secsctl fingerprint` 采集硬件指纹后联系商务支持签发。

---

<a id="english"></a>

## English

This directory contains an officially signed offline evaluation credential (`license.lcl2`) for testing and evaluating the open-source Gongmai SECS/GEM Driver SDKs (C99 / C++17 / Python 3 / C#).

- **License ID**: `lic_d73b524cb9988196941c`
- **Format**: Schema v2 Compact Base62 offline credential (`RSA-PSS-SHA256-2048` signed; no literal `"LCL2."` prefix)
- **Hardware Binding**: Unbound (runs on any Windows / Linux / macOS developer workstation)
- **Validity Window**: `2026-12-25` to `2027-12-31` (UTC)
- **Authoritative Equipment Model (`MDLN`)**: `GONGMAI-TRIAL` (cryptographically parsed from the verified license; cannot be overridden in config or code)
- **Max Concurrent Instances**: `2`
- **Features Enabled**: `feat_custom_msg`, `feat_secs1`, `feat_gem300`
- **Telemetry**: `telemetry_enabled=true` (evaluation flag; formal commercial production offline licenses set `telemetry_enabled=false` with zero outbound network access)

Point `license_file_path` to `trial/license.lcl2` in your initialization options and do **not** specify `mdln` in your equipment YAML/JSON model file. For commercial production deployment, contact sales with your machine fingerprint (`secsctl fingerprint`).
