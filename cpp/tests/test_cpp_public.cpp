// Public C++17 SDK acceptance test running against the official production
// shared library and the bundled offline trial license (`trial/license.lcl2`).

#include <cassert>
#include <cstdlib>
#include <filesystem>
#include <iostream>
#include <string>
#include <vector>

#include "secs_driver.hpp"

using namespace gongmai::secs;
namespace fs = std::filesystem;

static fs::path find_repo_file(const fs::path& rel) {
    fs::path cur = fs::current_path();
    for (int i = 0; i < 6; ++i) {
        fs::path cand = cur / rel;
        if (fs::exists(cand)) {
            return cand;
        }
        if (!cur.has_parent_path() || cur.parent_path() == cur) {
            break;
        }
        cur = cur.parent_path();
    }
    return rel;
}

static void test_secs_item_raii() {
    auto root = SecsItem::List()
                    .Add(SecsItem::U1(7))
                    .Add(SecsItem::Ascii("CPP-PUBLIC-OK"))
                    .Add(SecsItem::Binary({0xDE, 0xAD, 0xBE, 0xEF}))
                    .Add(SecsItem::Bool(true))
                    .Add(SecsItem::I4(-42))
                    .Add(SecsItem::F8(3.125));

    assert(root.valid());
    assert(root.format() == Format::List);
    assert(root.count() == 6);
    assert(root.at(0).as_u64() == 7);
    assert(root.at(1).as_string() == "CPP-PUBLIC-OK");
    auto bin = root.at(2).as_bytes();
    assert(bin.size() == 4 && bin[0] == 0xDE && bin[3] == 0xEF);
    assert(root.at(3).as_bool() == true);
    assert(root.at(4).as_i64() == -42);
    assert(root.at(5).as_f64() == 3.125);

    std::string json = root.to_json();
    assert(json.find("CPP-PUBLIC-OK") != std::string::npos);

    auto roundtrip = SecsItem::FromJson(json);
    assert(roundtrip.count() == 6);
    assert(roundtrip.to_sml().find("CPP-PUBLIC-OK") != std::string::npos);

    std::cout << "[PASS] C++17 SecsItem RAII, zero-cursor read, JSON & SML\n";
}

static void test_fail_closed_and_fingerprint() {
    assert(SecsDriver::AbiVersion() == SECS_ABI_VERSION);
    std::string fp = SecsDriver::GetFingerprint();
    assert(fp.size() == 64);

    // Missing license must Fail-Closed.
    bool got_lic_req = false;
    try {
        InitOptions empty_opts;
        SecsDriver drv(empty_opts);
    } catch (const SecsError& ex) {
        got_lic_req = (ex.code() == ErrorCode::LicenseRequired);
    }
    assert(got_lic_req);

    std::cout << "[PASS] C++17 ABI v" << SecsDriver::AbiVersion()
              << ", fingerprint (" << fp.substr(0, 12) << "...), Fail-Closed guard\n";
}

static void test_official_trial_lifecycle(const fs::path& model_path, const fs::path& trial_path) {
    fs::path tmp_dir = fs::temp_directory_path() / "gongmai_cpp_public_test";
    std::error_code ec;
    fs::remove_all(tmp_dir, ec);
    fs::create_directories(tmp_dir, ec);

    // MDLN override in model config must be rejected.
    bool mdln_rejected = false;
    try {
        InitOptions bad_opts;
        bad_opts.model_config_inline =
            "version: 1\nmdln: FAKE-MDLN\nsoft_rev: \"1.0.0\"\n"
            "transport:\n  mode: passive\n  address: \"127.0.0.1:0\"\n";
        bad_opts.license_file_path = trial_path.string();
        SecsDriver bad_drv(bad_opts);
    } catch (const SecsError& ex) {
        mdln_rejected = (ex.code() == ErrorCode::ModelInvalid);
    }
    assert(mdln_rejected);

    InitOptions opts;
    opts.model_config_path = model_path.string();
    opts.license_file_path = trial_path.string();
    opts.address_override  = "127.0.0.1:0";
    opts.state_db_path     = (tmp_dir / "state.db").string();
    opts.recipe_dir        = (tmp_dir / "recipes").string();
    opts.sml_log_dir       = (tmp_dir / "logs").string();

    {
        SecsDriver drv(opts);
        std::string lic_info = drv.LicenseInfo();
        assert(lic_info.find("GONGMAI-TRIAL") != std::string::npos);

        Callbacks cbs;
        cbs.on_remote_command = [](const std::string&, const std::string&,
                                   const std::string&, const SecsItem&) -> uint8_t { return 0; };
        cbs.on_ecid_validate = [](uint32_t, const std::string&, const std::string&) -> uint8_t { return 0; };
        cbs.on_terminal_display = [](uint8_t, const std::string&) -> uint8_t { return 0; };
        cbs.on_date_time_set = [](const std::string&) -> uint8_t { return 0; };
        cbs.on_custom_message = [](uint8_t, uint8_t, bool, uint32_t,
                                   const SecsItem&, const std::string&,
                                   SecsItem& /*out_reply*/) -> int32_t { return 1; };
        drv.SetCallbacks(std::move(cbs));
        drv.RegisterCustomHandler(101, 101, true);
        drv.RegisterCustomHandler(101, 101, false);

        drv.SetVar(1001, 25.5);
        drv.SetVar(1001, SecsItem::F4(88.25f));
        drv.RecipePut("PUBLIC-RCP", {'R', 'C', 'P', '-', 'O', 'K'});
        auto got = drv.RecipeGet("PUBLIC-RCP");
        assert(std::string(got.begin(), got.end()) == "RCP-OK");
        assert(drv.RecipeListJson().find("PUBLIC-RCP") != std::string::npos);

        drv.Start();
        assert(!drv.BoundAddr().empty());
        assert(!drv.IsConnected());
        assert(drv.GetMetricsJson().find("GONGMAI-TRIAL") != std::string::npos);
        assert(!drv.GetSpoolStatusJson().empty());
        drv.PurgeSpool();
        drv.SetCommsEnabled(false);
        drv.SetCommsEnabled(true);
        drv.Stop();
    }

    fs::remove_all(tmp_dir, ec);
    std::cout << "[PASS] C++17 Official trial license lifecycle, authoritative MDLN & operational APIs\n";
}

int main(int argc, char** argv) {
    try {
        fs::path model_path = (argc > 1) ? fs::path(argv[1]) : find_repo_file("examples/equipment_model.yaml");
        fs::path trial_path = (argc > 2) ? fs::path(argv[2]) : find_repo_file("trial/license.lcl2");

        test_secs_item_raii();
        test_fail_closed_and_fingerprint();
        test_official_trial_lifecycle(model_path, trial_path);
        std::cout << "ALL C++17 PUBLIC SDK TESTS PASSED!\n";
        return EXIT_SUCCESS;
    } catch (const std::exception& ex) {
        std::cerr << "FAILED: " << ex.what() << "\n";
        return EXIT_FAILURE;
    }
}
