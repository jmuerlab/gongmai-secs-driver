import com.jmuer.gongmai.secs.SecsCallbacks;
import com.jmuer.gongmai.secs.SecsDriver;
import com.jmuer.gongmai.secs.SecsInitOptions;
import com.jmuer.gongmai.secs.SecsItem;
import com.jmuer.gongmai.secs.SecsProcessState;

/**
 * Minimal runnable Java Equipment example (~25 lines of business logic).
 *
 * <p>Run after placing the native library into {@code native/} (or setting {@code SECS_DRIVER_LIB}):
 * <pre>
 *   java -cp target/classes:jna-5.14.0.jar BasicEquipment examples/equipment_model.yaml trial/license.lcl2
 * </pre>
 */
public final class BasicEquipment {
    public static void main(String[] args) throws Exception {
        String modelPath = args.length > 0 ? args[0] : "examples/equipment_model.yaml";
        String licensePath = args.length > 1 ? args[1] : "trial/license.lcl2";
        String addrOverride = args.length > 2 ? args[2] : null;

        SecsInitOptions.Builder builder = SecsInitOptions.builder()
                .modelConfigPath(modelPath)
                .licenseFilePath(licensePath)
                .stateDbPath("./data/secs_state.db")
                .recipeDir("./data/recipes")
                .smlLogDir("./logs/sml");
        if (addrOverride != null && !addrOverride.trim().isEmpty()) {
            builder.addressOverride(addrOverride.trim());
        }
        SecsInitOptions opts = builder.build();

        try (SecsDriver driver = new SecsDriver(opts)) {
            driver.setCallbacks(SecsCallbacks.builder()
                    .onRemoteCommand((rcmd, objspec, paramsJson, paramsItem) -> {
                        if ("START".equals(rcmd)) {
                            driver.setProcessState(SecsProcessState.EXECUTING);
                            driver.triggerEvent(4001, "{\"1002\":\"WAFER-JAVA-01\"}");
                            return 0; // HCACK=0 Confirmed
                        }
                        return 1; // HCACK=1 Unknown command
                    })
                    .onEcidValidate((ecid, curVal, newVal) -> 0)
                    .onTerminalDisplay((tid, linesJson) -> 0)
                    .onDateTimeSet(timeStr -> 0)
                    .onOnlineRequestGate(proc -> proc != SecsProcessState.EXECUTING)
                    .build());

            driver.setVar(1001, 25.5);
            try (SecsItem f4 = SecsItem.f4(26.25f)) {
                driver.setVar(1001, f4);
            }
            driver.start();
            System.out.println("Java SECS/GEM Equipment listening on " + driver.getBoundAddr()
                    + " | license=" + driver.getLicenseInfoJson());
            driver.stop();
        }
    }
}
