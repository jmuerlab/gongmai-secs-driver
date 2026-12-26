# Declarative Equipment Model Schema (YAML / JSON)

[简体中文](./MODEL_SCHEMA.md) | **English**

The equipment model file defines HSMS-SS transport parameters, variables (SVID / DVID / ECID), alarms (ALID), collection events (CEID), reports (RPTID), and automatic state-transition CEIDs. Both **YAML** and **JSON** are supported.

See [`examples/equipment_model.yaml`](../examples/equipment_model.yaml) for a complete template.

---

## Security Rule: Never Specify `mdln` or `model`

- The authoritative equipment `MDLN` reported to Host/EAP is parsed exclusively from the verified offline license credential (e.g. `GONGMAI-TRIAL` for the evaluation license).
- Including `mdln` or `model` in the model file causes `secs_create` and `secsctl validate` to fail immediately with `SECS_ERR_MODEL_INVALID (-20)`.

---

## Top-Level Fields

| Field | Type | Required | Description |
| :--- | :---: | :---: | :--- |
| `version` | `int` | Yes | Schema version; must be `1` |
| `soft_rev` | `string` | No | Equipment software revision (`<= 20` chars, reported in `S1F2`/`S1F14`) |
| `auto_standard_vars` | `bool` | No | Automatically populate standard SEMI E30 SVIDs (Clock, ControlState, Spool, MDLN, etc.); recommended `true` |
| `transport` | `object` | Yes | HSMS-SS transport & session parameters |
| `variables` | `array` | No | SVID / DVID / ECID definitions |
| `alarms` | `array` | No | Alarm (ALID) definitions |
| `events` | `array` | No | Collection event (CEID) definitions |
| `reports` | `array` | No | Report (`RPTID -> VIDs`) definitions |
| `event_links` | `array` | No | Initial `CEID -> RPTIDs` links |
| `state_events` | `object` | No | Automatic CEID triggers on Control/Process state transitions |

---

## `transport` Fields

| Field | Type | Default | Description |
| :--- | :---: | :---: | :--- |
| `protocol` | `string` | `"hsms"` | Transport protocol (`"hsms"` supported in V1.0 GA) |
| `mode` | `string` | `"passive"` | `"passive"` (listen for Host) or `"active"` (dial Host) |
| `address` | `string` | Required | Listen address (`"0.0.0.0:5000"`) or target Host address |
| `device_id` | `uint16` | `0` | SEMI E37 SessionID / DeviceID |
| `strict_device_id` | `bool` | `true` | Reject mismatched DeviceID with `S9F1` |
| `enable_gem300` | `bool` | `false` | Requires `feat_gem300` license entitlement (C ABI hooks planned in V1.2) |
| `strict_control_substates` | `bool` | `true` | Enforce strict SEMI E30 control substates |
| `default_online_substate` | `string` | `"remote"` | `"remote"` or `"local"` |
| `establish_comm_timeout_ms` | `int` | `5000` | S1F13 establish communications timeout (ms) |
| `linktest_interval_ms` | `int` | `30000` | HSMS Linktest interval (ms) |

---

## `variables` Item Fields

| Field | Type | Description |
| :--- | :---: | :--- |
| `id` | `uint32` | Unique VID |
| `kind` | `string` | `"SVID"`, `"DVID"`, or `"ECID"` |
| `name` | `string` | Variable name (returned in `S1F11` / `S2F29` namelists) |
| `unit` | `string` | Engineering unit (e.g. `"C"`, `"Pa"`) |
| `format` | `string` | SEMI E5 format: `ASCII`, `BINARY`, `BOOL`, `I1`, `I2`, `I4`, `I8`, `U1`, `U2`, `U4`, `U8`, `F4`, `F8`, `LIST` |
| `default` | `any` | Initial value |
| `min` / `max` | `number` | ECID bounds enforced on `S2F15` writes and reported in `S2F29` |

## Validation Command

```bash
./native/secsctl validate -file examples/equipment_model.yaml
```
