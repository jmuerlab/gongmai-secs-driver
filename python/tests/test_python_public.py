"""Public Python 3 SDK acceptance test against the official production binary & trial license."""

from __future__ import annotations

import json
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO_ROOT / "python"))

from secsdriver import ErrorCode, SecsDriver, SecsError, SecsFormat, SecsItem  # noqa: E402


def find_secsctl() -> Path | None:
    env_ctl = os.environ.get("SECS_CTL_BIN")
    if env_ctl and Path(env_ctl).is_file():
        return Path(env_ctl)
    exe = "secsctl.exe" if sys.platform == "win32" else "secsctl"
    candidates = [
        REPO_ROOT / "native" / exe,
        REPO_ROOT / "native" / "windows-amd64" / exe,
        REPO_ROOT / "native" / "windows-386" / exe,
        REPO_ROOT / "dist" / exe,
    ]
    for cand in candidates:
        if cand.is_file():
            return cand
    found = shutil.which(exe)
    return Path(found) if found else None


def test_secs_item() -> None:
    with SecsItem.list(
        SecsItem.u1(7),
        SecsItem.ascii("PY-PUBLIC-OK"),
        SecsItem.binary(b"\xde\xad\xbe\xef"),
        SecsItem.boolean(True),
        SecsItem.i4(-42),
        SecsItem.f8(3.125),
    ) as root:
        assert root.format == SecsFormat.LIST
        assert len(root) == 6
        assert root[0].as_u64() == 7
        assert root[1].as_str() == "PY-PUBLIC-OK"
        assert root[2].as_bytes() == b"\xde\xad\xbe\xef"
        assert root[3].as_bool() is True
        assert root[4].as_i64() == -42
        assert root[5].as_f64() == 3.125

        js = root.to_json()
        assert "PY-PUBLIC-OK" in js
        with SecsItem.from_json(js) as rt:
            assert len(rt) == 6
            assert "PY-PUBLIC-OK" in rt.to_sml()

    print("[PASS] Python 3 SecsItem RAII, zero-cursor indexing, JSON & SML")


def test_fail_closed_and_fingerprint() -> None:
    assert SecsDriver.abi_version() == 1
    fp = SecsDriver.get_fingerprint()
    assert len(fp) == 64

    try:
        SecsDriver()
    except SecsError as exc:
        assert exc.code == ErrorCode.LICENSE_REQUIRED
    else:
        raise AssertionError("Expected LICENSE_REQUIRED when license is missing")

    print(f"[PASS] Python 3 ABI v1, fingerprint ({fp[:12]}...), Fail-Closed guard")


def test_official_trial_and_gem_compliance() -> None:
    model_path = REPO_ROOT / "examples" / "equipment_model.yaml"
    trial_path = REPO_ROOT / "trial" / "license.lcl2"
    assert model_path.is_file(), f"Missing {model_path}"
    assert trial_path.is_file(), f"Missing {trial_path}"

    # Verify MDLN override in model YAML is strictly rejected.
    try:
        SecsDriver(
            model_config_inline=(
                "version: 1\nmdln: FORGED\nsoft_rev: '1.0.0'\n"
                "transport:\n  mode: passive\n  address: '127.0.0.1:0'\n"
            ),
            license_file_path=str(trial_path),
        )
    except SecsError as exc:
        assert exc.code == ErrorCode.MODEL_INVALID
    else:
        raise AssertionError("Expected MODEL_INVALID when mdln is specified in model config")

    with tempfile.TemporaryDirectory(prefix="gongmai_py_public_") as tmp:
        yaml_txt = model_path.read_text(encoding="utf-8").replace("0.0.0.0:5000", "127.0.0.1:0")
        with SecsDriver(
            model_config_inline=yaml_txt,
            license_file_path=str(trial_path),
            state_db_path=os.path.join(tmp, "state.db"),
            recipe_dir=os.path.join(tmp, "recipes"),
            sml_log_dir=os.path.join(tmp, "logs"),
        ) as drv:
            lic = drv.license_info()
            assert lic.get("mdln") == "GONGMAI-TRIAL", lic

            drv.set_callbacks(
                on_remote_command=lambda rcmd, obj, pjson, pitem: 0,
                on_ecid_validate=lambda ecid, cur, new: 0,
                on_recipe_action=lambda act, ppid, body: 0,
                on_terminal_display=lambda tid, lines: 0,
                on_date_time_set=lambda ts: 0,
                on_custom_message=lambda s, f, w, sb, item, js: (1, None),
            )
            drv.register_custom_handler(101, 101, True)
            drv.register_custom_handler(101, 101, False)

            drv.set_var(1001, 25.0)
            drv.recipe_put("PY-PUBLIC-RCP", b"PY-RECIPE-OK")
            assert drv.recipe_get("PY-PUBLIC-RCP") == b"PY-RECIPE-OK"
            assert "PY-PUBLIC-RCP" in drv.recipe_list()

            drv.start()
            addr = drv.bound_addr()
            assert addr and ":" in addr

            secsctl = find_secsctl()
            if secsctl is not None:
                res = subprocess.run(
                    [
                        str(secsctl),
                        "host-check",
                        "-addr",
                        addr,
                        "-device-id",
                        "0",
                        "-svid",
                        "1001",
                        "-ecid",
                        "2001",
                        "-rcmd",
                        "START",
                        "-json",
                    ],
                    capture_output=True,
                    text=True,
                    check=True,
                    timeout=30,
                )
                report = json.loads(res.stdout)
                assert report["passed"] == 14 and report["failed"] == 0, report
                print(f"[PASS] secsctl 14/14 SEMI GEM compliance check via {secsctl.name} (mdln={lic['mdln']})")
            else:
                print("[INFO] secsctl binary not found in native/; skipped live 14-item host-check")

            metrics = drv.get_metrics()
            assert metrics.get("mdln") == "GONGMAI-TRIAL", metrics
            spool = drv.get_spool_status()
            assert "actual_count" in spool
            drv.purge_spool()
            drv.set_comms_enabled(False)
            drv.set_comms_enabled(True)
            drv.stop()

    print("[PASS] Python 3 Official trial license lifecycle & operational APIs")


def main() -> None:
    test_secs_item()
    test_fail_closed_and_fingerprint()
    test_official_trial_and_gem_compliance()
    print("ALL PYTHON 3 PUBLIC SDK TESTS PASSED!")


if __name__ == "__main__":
    main()
