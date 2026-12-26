"""Minimal Python 3 SECS/GEM Equipment example."""

from __future__ import annotations

import sys
import time

from secsdriver import ControlState, SecsDriver, SecsItem


def main() -> None:
    model_path = sys.argv[1] if len(sys.argv) > 1 else "examples/equipment_model.yaml"
    license_path = sys.argv[2] if len(sys.argv) > 2 else "trial/license.lcl2"

    print(f"Gongmai SECS/GEM Python SDK (ABI v{SecsDriver.abi_version()})")
    print(f"Hardware Fingerprint: {SecsDriver.get_fingerprint()}")

    with SecsDriver(
        model_config_path=model_path,
        license_file_path=license_path,
        state_db_path="./secs_state.db",
        recipe_dir="./recipes",
        sml_log_dir="./logs",
    ) as drv:
        print("Verified License:", drv.license_info())

        drv.set_callbacks(
            on_control_state_changed=lambda prev, cur: print(f"[CTRL] {prev.name} -> {cur.name}"),
            on_remote_command=lambda rcmd, objspec, pjson, pitem: (
                print(f"[RCMD] {rcmd} params={pjson} count={len(pitem)}"),
                0,
            )[1],
            on_ecid_validate=lambda ecid, cur, new: 0,
            on_terminal_display=lambda tid, lines: (print(f"[TERM {tid}] {lines}"), 0)[1],
            on_date_time_set=lambda ts: (print(f"[S2F31] {ts}"), 0)[1],
        )

        drv.set_var(1001, 25.5)
        drv.start()
        print(f"HSMS Equipment listening on {drv.bound_addr()}")

        # Build a native SECS-II Item tree without JSON overhead.
        with SecsItem.list(SecsItem.u1(1), SecsItem.ascii("OK")) as sample:
            print("Sample SML:\n" + sample.to_sml())

        drv.set_control_state(ControlState.ONLINE_REMOTE)
        time.sleep(2)
        drv.stop()


if __name__ == "__main__":
    main()
