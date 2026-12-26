#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "secs_driver.h"

static void on_ctrl_changed(void* user_data, int32_t from_state, int32_t to_state) {
    (void)user_data;
    printf("[CTRL] %d -> %d\n", (int)from_state, (int)to_state);
}

static uint8_t on_remote_cmd(void* user_data, const char* rcmd, const char* objspec,
                             const char* params_json, const secs_item_t* params_item) {
    (void)user_data;
    (void)objspec;
    printf("[RCMD] %s params=%s count=%u\n",
           rcmd ? rcmd : "",
           params_json ? params_json : "{}",
           params_item ? (unsigned)secs_item_count(params_item) : 0u);
    return 0; /* HCACK=0 (Accepted) */
}

static uint8_t on_ecid_validate(void* user_data, uint32_t ecid,
                                const char* cur_val, const char* new_val) {
    (void)user_data;
    printf("[ECID] %u: %s -> %s\n", (unsigned)ecid,
           cur_val ? cur_val : "", new_val ? new_val : "");
    return 0; /* EAC=0 (Accepted) */
}

static uint8_t on_terminal_display(void* user_data, uint8_t tid, const char* lines_json) {
    (void)user_data;
    printf("[TERM %u] %s\n", (unsigned)tid, lines_json ? lines_json : "[]");
    return 0; /* ACKC10=0 (Accepted) */
}

int main(int argc, char** argv) {
    const char* model_path = (argc > 1) ? argv[1] : "examples/equipment_model.yaml";
    const char* license_path = (argc > 2) ? argv[2] : "trial/license.lcl2";

    printf("Gongmai SECS/GEM C99 SDK (ABI v%u)\n", (unsigned)secs_abi_version());

    char* fp = NULL;
    if (secs_get_fingerprint(&fp) == SECS_OK && fp != NULL) {
        printf("Hardware Fingerprint: %s\n", fp);
        secs_free(fp);
    }

    secs_init_options_t opts;
    memset(&opts, 0, sizeof(opts));
    opts.abi_version = SECS_ABI_VERSION;
    opts.struct_size = (uint32_t)sizeof(opts);
    opts.model_config_path = model_path;
    opts.license_file_path = license_path;
    opts.address_override = "127.0.0.1:0";
    opts.state_db_path = "./secs_state.db";
    opts.recipe_dir = "./recipes";
    opts.sml_log_dir = "./logs";

    uint64_t handle = 0;
    int32_t rc = secs_create(&opts, &handle);
    if (rc != SECS_OK) {
        char* err = secs_last_error(0);
        fprintf(stderr, "secs_create failed (%d): %s\n", (int)rc, err ? err : "");
        secs_free(err);
        return EXIT_FAILURE;
    }

    char* lic_json = NULL;
    if (secs_get_license_info(handle, &lic_json) == SECS_OK && lic_json != NULL) {
        printf("Verified License: %s\n", lic_json);
        secs_free(lic_json);
    }

    secs_callbacks_t cbs;
    memset(&cbs, 0, sizeof(cbs));
    cbs.abi_version = SECS_ABI_VERSION;
    cbs.struct_size = (uint32_t)sizeof(cbs);
    cbs.on_control_state_changed = on_ctrl_changed;
    cbs.on_remote_command = on_remote_cmd;
    cbs.on_ecid_validate = on_ecid_validate;
    cbs.on_terminal_display = on_terminal_display;

    rc = secs_set_callbacks(handle, &cbs);
    if (rc != SECS_OK) {
        fprintf(stderr, "secs_set_callbacks failed: %d\n", (int)rc);
        secs_destroy(handle);
        return EXIT_FAILURE;
    }

    /* Track 1 scalar variable update */
    (void)secs_set_var_f64(handle, 1001, 25.5);

    /* Track 2 zero-JSON native SECS-II Item tree */
    secs_item_t* root = secs_item_new_list();
    if (root != NULL) {
        (void)secs_item_list_append(root, secs_item_new_uint(SECS_FMT_U1, 1));
        (void)secs_item_list_append(root, secs_item_new_ascii("OK", 2));
        char* sml = NULL;
        if (secs_item_to_sml(root, &sml) == SECS_OK && sml != NULL) {
            printf("Sample SML:\n%s\n", sml);
            secs_free(sml);
        }
        secs_item_free(root);
    }

    rc = secs_start(handle);
    if (rc != SECS_OK) {
        char* err = secs_last_error(handle);
        fprintf(stderr, "secs_start failed (%d): %s\n", (int)rc, err ? err : "");
        secs_free(err);
        secs_destroy(handle);
        return EXIT_FAILURE;
    }

    char* addr = NULL;
    if (secs_get_bound_addr(handle, &addr) == SECS_OK && addr != NULL) {
        printf("HSMS Equipment listening on: %s\n", addr);
        secs_free(addr);
    }

    (void)secs_stop(handle);
    (void)secs_destroy(handle);
    return EXIT_SUCCESS;
}
