#include <chrono>
#include <cstdlib>
#include <iostream>
#include <string>
#include <thread>

#include "secs_driver.hpp"

using namespace gongmai::secs;

int main(int argc, char** argv) {
    try {
        std::cout << "Gongmai SECS/GEM C++17 SDK (ABI v" << SecsDriver::AbiVersion() << ")\n";
        std::cout << "Hardware Fingerprint: " << SecsDriver::GetFingerprint() << "\n";

        InitOptions opts;
        opts.model_config_path = (argc > 1) ? argv[1] : "examples/equipment_model.yaml";
        opts.license_file_path = (argc > 2) ? argv[2] : "trial/license.lcl2";
        opts.state_db_path     = "./secs_state.db";
        opts.recipe_dir        = "./recipes";
        opts.sml_log_dir       = "./logs";

        SecsDriver driver(opts);
        std::cout << "Verified License: " << driver.LicenseInfo() << "\n";

        Callbacks cbs;
        cbs.on_control_state_changed = [](ControlState from, ControlState to) {
            std::cout << "[CTRL] " << static_cast<int>(from) << " -> " << static_cast<int>(to) << "\n";
        };
        cbs.on_remote_command = [](const std::string& rcmd,
                                   const std::string& /*objspec*/,
                                   const std::string& params_json,
                                   const SecsItem& params_item) -> uint8_t {
            std::cout << "[RCMD] " << rcmd << " params=" << params_json
                      << " count=" << params_item.count() << "\n";
            return 0; // HCACK=0 (Accepted)
        };
        cbs.on_ecid_validate = [](uint32_t ecid, const std::string& cur_val, const std::string& new_val) -> uint8_t {
            std::cout << "[ECID Validate] " << ecid << ": " << cur_val << " -> " << new_val << "\n";
            return 0; // EAC=0 (Accepted)
        };
        cbs.on_terminal_display = [](uint8_t tid, const std::string& lines_json) -> uint8_t {
            std::cout << "[Terminal " << static_cast<int>(tid) << "] " << lines_json << "\n";
            return 0; // ACKC10=0 (Accepted)
        };
        cbs.on_date_time_set = [](const std::string& time_str) -> uint8_t {
            std::cout << "[S2F31 Clock] " << time_str << "\n";
            return 0; // TIACK=0 (Accepted)
        };

        driver.SetCallbacks(std::move(cbs));
        driver.SetVar(1001, 25.5);
        driver.Start();
        std::cout << "HSMS Equipment listening on: " << driver.BoundAddr() << "\n";

        // Trigger a sample GEM event with transient DVID payload.
        driver.TriggerEvent(4001, R"({"1002":"WAFER-001"})");

        // Demonstrate Track 2 zero-JSON native SECS-II item tree construction.
        auto item = SecsItem::List()
                        .Add(SecsItem::U1(1))
                        .Add(SecsItem::Ascii("OK"));
        std::cout << "Sample SML:\n" << item.to_sml() << "\n";

        std::this_thread::sleep_for(std::chrono::seconds(2));
        driver.Stop();
        return EXIT_SUCCESS;
    } catch (const SecsError& ex) {
        std::cerr << "SecsError [code=" << static_cast<int>(ex.code()) << "]: " << ex.what() << "\n";
        return EXIT_FAILURE;
    } catch (const std::exception& ex) {
        std::cerr << "Error: " << ex.what() << "\n";
        return EXIT_FAILURE;
    }
}
