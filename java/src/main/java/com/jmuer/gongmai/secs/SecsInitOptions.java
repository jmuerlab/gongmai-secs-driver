package com.jmuer.gongmai.secs;

/**
 * Initialization options for {@link SecsDriver}.
 *
 * <p>Note: Equipment Model (MDLN) is strictly authoritative from the verified offline license
 * and cannot be specified or overridden here.
 */
public final class SecsInitOptions {
    private final String modelConfigPath;
    private final String modelConfigInline;
    private final String licenseCredential;
    private final String licenseFilePath;
    private final String licenseDataDir;
    private final String addressOverride;
    private final String stateDbPath;
    private final String recipeDir;
    private final String smlLogDir;
    private final String softRev;

    private SecsInitOptions(Builder b) {
        this.modelConfigPath = b.modelConfigPath;
        this.modelConfigInline = b.modelConfigInline;
        this.licenseCredential = b.licenseCredential;
        this.licenseFilePath = b.licenseFilePath;
        this.licenseDataDir = b.licenseDataDir;
        this.addressOverride = b.addressOverride;
        this.stateDbPath = b.stateDbPath;
        this.recipeDir = b.recipeDir;
        this.smlLogDir = b.smlLogDir;
        this.softRev = b.softRev;
    }

    public static Builder builder() {
        return new Builder();
    }

    SecsLibrary.NativeInitOptions toNative() {
        SecsLibrary.NativeInitOptions n = new SecsLibrary.NativeInitOptions();
        n.model_config_path = modelConfigPath;
        n.model_config_inline = modelConfigInline;
        n.license_credential = licenseCredential;
        n.license_file_path = licenseFilePath;
        n.license_data_dir = licenseDataDir;
        n.address_override = addressOverride;
        n.state_db_path = stateDbPath;
        n.recipe_dir = recipeDir;
        n.sml_log_dir = smlLogDir;
        n.soft_rev = softRev;
        return n;
    }

    public static final class Builder {
        private String modelConfigPath;
        private String modelConfigInline;
        private String licenseCredential;
        private String licenseFilePath;
        private String licenseDataDir;
        private String addressOverride;
        private String stateDbPath;
        private String recipeDir;
        private String smlLogDir;
        private String softRev;

        public Builder modelConfigPath(String v) {
            this.modelConfigPath = v;
            return this;
        }

        public Builder modelConfigInline(String v) {
            this.modelConfigInline = v;
            return this;
        }

        public Builder licenseCredential(String v) {
            this.licenseCredential = v;
            return this;
        }

        public Builder licenseFilePath(String v) {
            this.licenseFilePath = v;
            return this;
        }

        public Builder licenseDataDir(String v) {
            this.licenseDataDir = v;
            return this;
        }

        public Builder addressOverride(String v) {
            this.addressOverride = v;
            return this;
        }

        public Builder stateDbPath(String v) {
            this.stateDbPath = v;
            return this;
        }

        public Builder recipeDir(String v) {
            this.recipeDir = v;
            return this;
        }

        public Builder smlLogDir(String v) {
            this.smlLogDir = v;
            return this;
        }

        public Builder softRev(String v) {
            this.softRev = v;
            return this;
        }

        public SecsInitOptions build() {
            return new SecsInitOptions(this);
        }
    }
}
