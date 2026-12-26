# 声明式设备模型规范（YAML / JSON Schema）

**简体中文** | [English](./MODEL_SCHEMA.en.md)

设备模型文件描述机台的 HSMS-SS 传输配置、变量表（SVID / DVID / ECID）、告警（ALID）、事件（CEID）、报告（RPTID）与状态联动事件，支持 **YAML** 与 **JSON** 两种格式。

完整模板请参考 [`examples/equipment_model.yaml`](../examples/equipment_model.yaml)。

---

## 安全红线：严禁填写 `mdln` / `model`

- 设备回报给工厂 Host/EAP 的 `MDLN` 严格解析自已验签的离线授权密文（如试用授权为 `GONGMAI-TRIAL`）。
- 若在模型配置文件中出现 `mdln` 或 `model` 字段，`secs_create` 与 `secsctl validate` 会直接拒绝并返回 `SECS_ERR_MODEL_INVALID (-20)`。

---

## 顶层字段说明

| 字段 | 类型 | 必填 | 说明 |
| :--- | :---: | :---: | :--- |
| `version` | `int` | 是 | 模型规范版本号，当前固定为 `1` |
| `soft_rev` | `string` | 否 | 上位机软件版本（`<= 20` 字符，用于 `S1F2` / `S1F14`） |
| `auto_standard_vars` | `bool` | 否 | 是否自动注入 SEMI E30 标准 SVID（Clock、ControlState、Spool、MDLN 等），推荐 `true` |
| `transport` | `object` | 是 | HSMS-SS 传输与会话参数 |
| `variables` | `array` | 否 | SVID / DVID / ECID 变量定义列表 |
| `alarms` | `array` | 否 | 告警（ALID）定义列表 |
| `events` | `array` | 否 | 采集事件（CEID）定义列表 |
| `reports` | `array` | 否 | 报告（RPTID → VIDs）定义列表 |
| `event_links` | `array` | 否 | 初始事件与报告链接（CEID → RPTIDs） |
| `state_events` | `object` | 否 | 控制态 / 工艺态跃迁自动触发的 CEID 映射 |

---

## `transport` 字段说明

| 字段 | 类型 | 默认值 | 说明 |
| :--- | :---: | :---: | :--- |
| `protocol` | `string` | `"hsms"` | 通信协议，V1.0 正式支持 `"hsms"`（HSMS-SS TCP/IP） |
| `mode` | `string` | `"passive"` | `"passive"`（设备监听等待 EAP 连接）或 `"active"`（设备主动拨号 EAP） |
| `address` | `string` | 必填 | Passive 监听地址（如 `"0.0.0.0:5000"`）或 Active 目标 Host 地址 |
| `device_id` | `uint16` | `0` | SEMI E37 SessionID / DeviceID |
| `strict_device_id` | `bool` | `true` | 严格校验报文 DeviceID，不匹配自动回复 `S9F1` |
| `enable_gem300` | `bool` | `false` | 开启 GEM300 需授权包含 `feat_gem300`（V1.2 开放 C ABI 回调） |
| `strict_control_substates` | `bool` | `true` | 严格遵循 SEMI E30 控制子状态机 |
| `default_online_substate` | `string` | `"remote"` | `"remote"` 或 `"local"` |
| `establish_comm_timeout_ms` | `int` | `5000` | S1F13 建立通信超时（ms） |
| `linktest_interval_ms` | `int` | `30000` | HSMS Linktest 心跳周期（ms） |

---

## `variables` 项字段说明

| 字段 | 类型 | 说明 |
| :--- | :---: | :--- |
| `id` | `uint32` | 全局唯一 VID |
| `kind` | `string` | `"SVID"` / `"DVID"` / `"ECID"` |
| `name` | `string` | 变量名称（供 `S1F11` / `S2F29` Namelist 返回） |
| `unit` | `string` | 物理单位（如 `"C"`、`"Pa"`） |
| `format` | `string` | SEMI E5 格式：`ASCII`、`BINARY`、`BOOL`、`I1`、`I2`、`I4`、`I8`、`U1`、`U2`、`U4`、`U8`、`F4`、`F8`、`LIST` |
| `default` | `any` | 初始默认值 |
| `min` / `max` | `number` | ECID 允许范围上下限（`S2F15` 写入时自动校验并回报 `S2F29`） |

## 静态校验命令

```bash
./native/secsctl validate -file examples/equipment_model.yaml
```
