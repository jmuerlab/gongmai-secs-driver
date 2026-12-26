# SECS/GEM Protocol Primer for Equipment Engineers

[简体中文](./SECS_GEM_PRIMER.md) | **English**

> 🌐 Website: [https://www.jmuer.cn](https://www.jmuer.cn/) ｜ 📚 Official Docs: [https://docs.jmuer.cn/en/gongmai/secs-driver/](https://docs.jmuer.cn/en/gongmai/secs-driver/) ｜ ⭐ Open-Source SDK: [jmuerlab/gongmai-secs-driver](https://github.com/jmuerlab/gongmai-secs-driver)

This primer gives semiconductor equipment software engineers a practical 10-minute mental model of **SECS/GEM**—covering the 3 protocol layers, `SxFy` / SML logs, GEM state machines, core modeling entities, typical fab lot sequences, and field troubleshooting.

---

## 1. Why Fabs Require SECS/GEM

In a modern semiconductor fab, hundreds of heterogeneous tools connect to the fab's **Host / EAP (Equipment Automation Program)** to achieve:
1. **Mistake-proofing**: Automated LotID and Recipe (`PPID`) verification before processing;
2. **Remote Automation**: Host-driven `PP-SELECT`, `START`, `PAUSE`, and `STOP` commands;
3. **Real-Time FDC / SPC**: Sub-second sensor monitoring via Status Variables (`SVID`) and Trace (`S6F1`);
4. **Full Traceability**: Timestamped event history (`S6F11`), alarms (`S5F1`), and lossless disconnect Spooling (`S6F23`).

---

## 2. The Three-Layer Protocol Stack

| Layer | SEMI Standard | Role |
| :--- | :--- | :--- |
| **Transport** | **SEMI E37 (HSMS-SS)** | TCP/IP connection (Passive vs. Active), `Select.req/rsp` handshake, `Linktest` keep-alive, T3/T5/T6/T7/T8 timers |
| **Message Encoding** | **SEMI E5 (SECS-II)** | `SxFy` message IDs + strongly typed binary item trees (`L`, `A`, `B`, `U1..U8`, `I1..I8`, `F4/F8`, `BOOLEAN`) |
| **Equipment Behavior** | **SEMI E30 (GEM)** | Standard Comm/Control/Process state machines + variables, dynamic reports, events, alarms, recipes, remote commands, and spooling |

---

## 3. Understanding `SxFy` & Multi-Line SML Logs

- **Stream (`S`)** = functional group (`S1` Status/Online, `S2` Control/ECID/Reports/RCMD, `S5` Alarms, `S6` Events/Trace/Spool, `S7` Recipes, `S9` Protocol Errors, `S10` Terminal).
- **Function (`F`)**: Odd = Primary request (often with `W` Wait-Bit); Even = Secondary reply (`Primary + 1`, echoing the exact `SystemBytes`); `F0` = Transaction Abort.

Example standard multi-line SML log produced by Gongmai SECS/GEM Driver:

```text
[2026-12-26T09:28:09.076Z] RECV S2F41 W DevID=0 Sys=0x00000019
<L [2]
  <A [9] "PP-SELECT">
  <L [2]
    <L [2]
      <A [5] "LOTID">
      <A [19] "LOT-20261226-01">
    >
    <L [2]
      <A [4] "PPID">
      <A [15] "GROWTH-STD-V2">
    >
  >
>.

[2026-12-26T09:28:09.076Z] SEND S2F42 DevID=0 Sys=0x00000019
<L [2]
  <B [1] 0x00>
  <L [0]>
>.
```

---

## 4. GEM State Machines & Core Data Model

- **State Machines**:
  - **CommState**: `DISABLED` → `NOT_COMMUNICATING` → `COMMUNICATING` (`S1F13/14`).
  - **ControlState**: `OFFLINE`, `ONLINE_LOCAL` (reports data, rejects Host RCMDs with `HCACK=6`), `ONLINE_REMOTE` (accepts Host RCMDs).
  - **ProcessState**: Tool-specific (`INIT` → `IDLE` → `READY` → `EXECUTING` → `PAUSED`).
- **6 Core Entities**:
  - **SVID**: Real-time readable status variables (`S1F3/4`, `S2F23→S6F1`).
  - **DVID**: Event-scoped transient data attached to `S6F11`.
  - **ECID**: Configurable equipment constants (`S2F13~16`, `S2F29/30`).
  - **ALID**: Alarm IDs (`S5F1/2` set/clear, `S5F3/5/7`).
  - **RPTID / CEID**: Reports (`S2F33`) linked to Collection Events (`S2F35`), toggled via `S2F37`, transmitted in `S6F11`.

---

## 5. Typical Fab Commissioning Checklist

1. **Startup Subscription**: After `S1F13/14`, real fab EAPs typically run `S2F37(disable all)` → `S2F33(define reports)` → `S2F35(link CEIDs)` → `S2F37(enable)` + `S2F43(configure spooling)` + `S5F3(enable alarms)`.
2. **Pre-Ship Self-Check**: Run `./native/secsctl host-check` to verify 14 core GEM scenarios locally and inspect `sml_log_dir/secs-YYYY-MM-DD.log` before shipping to the fab.
3. **Local vs. Remote Reject**: Receiving `HCACK=6` on `S2F41` means the tool is in `ONLINE_LOCAL` or `OFFLINE`; switch to `ONLINE_REMOTE` first.

👉 **Next Step**: Follow the **[15-Minute Quickstart Guide](./QUICKSTART.en.md)** to launch your first SECS/GEM equipment controller!
