# Gongmai SECS/GEM Driver — C ABI v1 完整参考手册

**简体中文** | [English](./C_ABI_REFERENCE.en.md)

- **头文件**：[`abi/include/secs_driver.h`](../abi/include/secs_driver.h)
- **ABI 版本**：`SECS_ABI_VERSION = 1u`
- **导出符号总数**：**66 个 `SECS_API` 函数**（全平台严格 `cdecl`，Windows x86 零 `@N` / `_secs_` 修饰）
- **适用读者**：纯 C99、C++、LabVIEW、Delphi、Rust、Java（JNA / Panama）、Qt 等需要直接 FFI 绑定动态库的开发者

---

## 一、ABI 契约与内存所有权铁律

1. **版本与结构体强校验**：传入 `secs_init_options_t` 与 `secs_callbacks_t` 前必须清零并设置：
   - `abi_version = SECS_ABI_VERSION`（`1u`）
   - `struct_size = sizeof(...)`（如 x64 下 `secs_init_options_t = 88B`、`secs_callbacks_t = 120B`；x86 下分别为 `48B`、`64B`）
2. **输出字符串 / 缓冲区释放**：所有 `char** out_*` 与 `uint8_t** out_body` 由动态库堆分配，调用方必须调用 `secs_free(ptr)` 释放（切勿混用宿主的 `free()`，避免跨 CRT 堆损坏）。
3. **原生 `secs_item_t` 树所有权**：
   - 通过 `secs_item_new_*` 或 `secs_item_from_json` 创建的根节点，由调用方调用 `secs_item_free(root)` 递归释放整棵树；
   - 成功调用 `secs_item_list_append(list, child)` 后，`child` 所有权自动转移给 `list`，**禁止再单独释放 `child`**；若追加失败（返回非 0），调用方仍负责释放 `child`；
   - 回调参数中传入的 `const secs_item_t*` 属于只读借用指针，**禁止释放**；
   - `on_custom_message` 回调若返回 `0` 并写入 `*out_reply_item = reply`，所有权移交内核，由内核编码并自动 `secs_item_free`。
4. **线程安全与异常隔离**：所有导出函数均线程安全并在边界捕获 panic，绝不抛出未捕获异常或调用 `exit()` 终止宿主进程。

---

## 二、错误码定义（`secs_error_code_t`）

| 错误码 | 数值 | 含义 |
| :--- | :---: | :--- |
| `SECS_OK` | `0` | 成功 |
| `SECS_ERR_INVALID_ARG` | `-1` | 参数无效或空指针 |
| `SECS_ERR_INVALID_HANDLE` | `-2` | 句柄无效或已销毁 |
| `SECS_ERR_ABI_MISMATCH` | `-3` | `abi_version` 或 `struct_size` 不匹配 |
| `SECS_ERR_LICENSE_REQUIRED` | `-10` | 未提供有效离线授权（Fail-Closed） |
| `SECS_ERR_LICENSE_INVALID` | `-11` | 授权密文损坏、签名无效或硬件指纹不匹配 |
| `SECS_ERR_LICENSE_EXPIRED` | `-12` | 授权已过期 |
| `SECS_ERR_LICENSE_FEATURE` | `-13` | 缺少对应特性权限（如 `feat_custom_msg` / `feat_gem300` / `feat_secs1`） |
| `SECS_ERR_LICENSE_QUOTA` | `-14` | 超出 `max_instances` 并发实例配额 |
| `SECS_ERR_MODEL_INVALID` | `-20` | 模型 YAML/JSON 无效（含非法填写 `mdln`/`model` 字段） |
| `SECS_ERR_PERSIST` | `-21` | SQLite WAL 持久化或配方磁盘读写失败 |
| `SECS_ERR_NOT_STARTED` | `-30` | 驱动尚未 `secs_start` |
| `SECS_ERR_ALREADY_STARTED` | `-31` | 驱动已启动 |
| `SECS_ERR_NOT_CONNECTED` | `-32` | HSMS 尚未建立 Selected 会话 |
| `SECS_ERR_TIMEOUT` | `-33` | 协议 T3 超时 |
| `SECS_ERR_VAR_NOT_FOUND` | `-40` | VID 未定义 |
| `SECS_ERR_TYPE_MISMATCH` | `-41` | 值类型与声明格式不匹配 |
| `SECS_ERR_PROTOCOL` | `-42` | 协议级错误或对端拒绝 |
| `SECS_ERR_UNSUPPORTED` | `-60` | 当前版本暂不支持该特性 |
| `SECS_ERR_INTERNAL` | `-99` | 内部异常（调用 `secs_last_error` 查看详情） |

---

## 三、66 个导出函数分组索引

### A. 版本、内存、诊断与离线授权（7 个）
- `secs_abi_version`
- `secs_free`
- `secs_last_error`
- `secs_get_fingerprint`
- `secs_license_export_offline_req`
- `secs_license_import_file`
- `secs_get_license_info`

### B. 驱动生命周期、回调与运维指标（9 个）
- `secs_create`、`secs_set_callbacks`、`secs_start`、`secs_stop`、`secs_destroy`
- `secs_get_bound_addr`、`secs_is_connected`、`secs_set_comms_enabled`、`secs_get_metrics_json`

### C. 轨 1：高频标量与批量变量更新（9 个）
- `secs_set_var_i64`、`secs_set_var_u64`、`secs_set_var_f64`、`secs_set_var_bool`、`secs_set_var_str`、`secs_set_var_bin`
- `secs_set_var_item`（轨 2 原生 Item 更新变量）
- `secs_set_vars_json`、`secs_get_var_json`

### D. 轨 2：原生 `secs_item_t` 树构建与零游标读取（20 个）
- 构建与释放：`secs_item_new_list`、`secs_item_new_ascii`、`secs_item_new_binary`、`secs_item_new_bool`、`secs_item_new_int`、`secs_item_new_uint`、`secs_item_new_float`、`secs_item_list_append`、`secs_item_free`
- 零游标读取：`secs_item_format`、`secs_item_count`、`secs_item_at`、`secs_item_as_i64`、`secs_item_as_u64`、`secs_item_as_f64`、`secs_item_as_bool`、`secs_item_as_bytes`
- 序列化互转：`secs_item_to_json`、`secs_item_from_json`、`secs_item_to_sml`

### E. GEM 事件、告警、状态、Spool、配方、主动 S2/S7 与自定义 SxFy（21 个）
- GEM 核心：`secs_trigger_event`、`secs_set_alarm`、`secs_set_control_state`、`secs_set_process_state`、`secs_get_states`、`secs_send_terminal`
- Spool 管理：`secs_get_spool_status`、`secs_purge_spool`
- 本地配方：`secs_recipe_put`、`secs_recipe_get`、`secs_recipe_delete`、`secs_recipe_list_json`
- 设备主动发起 S2/S7：`secs_request_date_time`（S2F17）、`secs_send_loopback`（S2F25）、`secs_recipe_inquire_load`（S7F1）、`secs_recipe_upload`（S7F3）、`secs_recipe_download`（S7F5）、`secs_recipe_verify_send`（S7F27）
- 双向自定义 SxFy（需 `feat_custom_msg`）：`secs_register_custom_handler`、`secs_send_custom_item`、`secs_send_custom_json`

---

## 四、统一回调表（`secs_callbacks_t`，16 字段）

| 字段 | 触发报文 / 事件 | 同步返回值语义 |
| :--- | :--- | :--- |
| `abi_version` / `struct_size` / `user_data` | 结构头与透传上下文 | — |
| `on_comm_state_changed` | GEM 通信态切换 | `void` |
| `on_control_state_changed` | GEM 控制态切换 | `void` |
| `on_process_state_changed` | 设备工艺态切换 | `void` |
| `on_remote_command` | `S2F41` / `S2F49` / `S2F21` | 返回 `HCACK`（`0`=接受、`4`=异步执行） |
| `on_ecid_validate` | `S2F15` 写前校验 | 返回 `EAC`（`0`=通过、`1..3`=拒绝） |
| `on_ecid_changed` | `S2F15` 落盘后通知 | `void` |
| `on_recipe_action` | `S7F1`/`S7F3`/`S7F17`/`S7F23` | 返回 `ACKC7` / `PPGNT`（`0`=接受） |
| `on_terminal_display` | `S10F3` / `S10F5` | 返回 `ACKC10`（`0`=接受） |
| `on_online_request_gate` | `S1F17` 上线门禁 | 返回 `!= 0` 允许上线，`0` 拒绝 |
| `on_license_event` | 运行期授权事件 | `void`（绝不崩溃或退出进程） |
| `on_sml_log` | 实时收发 SML 审计 | `void` |
| `on_date_time_set` | `S2F31` 主机校时 | 返回 `TIACK`（`0`=接受，非 `0`=拒绝） |
| `on_custom_message` | Host 下发自定义 SxFy | `0`=已处理（可回填 `*out_reply_item`）、`1`=未处理（S9F3/S9F5）、`2`=中止（SxF0）、`<0`=错误（S9F7） |
