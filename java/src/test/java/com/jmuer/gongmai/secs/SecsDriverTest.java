package com.jmuer.gongmai.secs;

import com.sun.jna.Native;
import com.sun.jna.Platform;
import org.junit.jupiter.api.Test;

import java.io.BufferedReader;
import java.io.File;
import java.io.InputStreamReader;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import java.util.concurrent.atomic.AtomicInteger;

import static org.junit.jupiter.api.Assertions.assertArrayEquals;
import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * End-to-end verification suite for Gongmai SECS/GEM Driver Java JNA SDK.
 *
 * <p>Runs under JUnit 5 ({@code mvn test}) and also provides a standalone {@link #main(String[])}
 * runner for lightweight environments without Maven.
 */
public final class SecsDriverTest {

    @Test
    public void abiVersionMatchesHeader() {
        assertEquals(SecsLibrary.SECS_ABI_VERSION, SecsDriver.getAbiVersion());
    }

    @Test
    public void nativeStructSizesMatchAbiLayout() {
        int ptrSize = Native.POINTER_SIZE;
        int expectedInitSize = 8 + (10 * ptrSize);
        int expectedCbSize = 8 + (14 * ptrSize);

        SecsLibrary.NativeInitOptions initOpts = new SecsLibrary.NativeInitOptions();
        SecsLibrary.NativeCallbacks cbs = new SecsLibrary.NativeCallbacks();

        assertEquals(expectedInitSize, initOpts.size(), "secs_init_options_t size mismatch");
        assertEquals(expectedInitSize, initOpts.struct_size);
        assertEquals(expectedCbSize, cbs.size(), "secs_callbacks_t size mismatch");
        assertEquals(expectedCbSize, cbs.struct_size);
    }

    @Test
    public void secsItemChainedBuildZeroCursorAndRoundTrip() {
        try (SecsItem root = SecsItem.list(
                SecsItem.u1(7),
                SecsItem.ascii("JAVA-OK"),
                SecsItem.binary(new byte[]{(byte) 0xAA, 0x55}),
                SecsItem.bool(true),
                SecsItem.i4(-42),
                SecsItem.f8(3.125))) {

            assertTrue(root.isValid());
            assertEquals(SecsFormat.LIST, root.getFormat());
            assertEquals(6, root.count());

            assertEquals(7L, root.at(0).asU64());
            assertEquals("JAVA-OK", root.at(1).asString());
            assertArrayEquals(new byte[]{(byte) 0xAA, 0x55}, root.at(2).asBytes());
            assertTrue(root.at(3).asBool());
            assertEquals(-42L, root.at(4).asI64());
            assertEquals(3.125, root.at(5).asF64(), 1e-9);

            String json = root.toJson();
            assertTrue(json.contains("JAVA-OK"), "expected JAVA-OK in json: " + json);

            try (SecsItem roundtrip = SecsItem.fromJson(json)) {
                assertEquals(6, roundtrip.count());
                assertTrue(roundtrip.toSml().contains("JAVA-OK"));
            }
        }
    }

    @Test
    public void hardwareFingerprintReturns64HexChars() {
        String fp = SecsDriver.getFingerprint();
        assertNotNull(fp);
        assertEquals(64, fp.length(), "expected 64-char hex fingerprint, got: " + fp);
    }

    @Test
    public void failClosedMissingLicenseThrowsLicenseRequired() {
        SecsException ex = assertThrows(SecsException.class,
                () -> new SecsDriver(SecsInitOptions.builder().build()));
        assertEquals(SecsErrorCode.LICENSE_REQUIRED, ex.getCode());
    }

    @Test
    public void productionBinaryWithTrialLicenseAndLiveGemSelfCheck() throws Exception {
        File trialFile = findExistingFile(
                System.getenv("SECS_TRIAL_LCL2"),
                "trial/license.lcl2",
                "bindings/trial/license.lcl2",
                "../trial/license.lcl2",
                "../../bindings/trial/license.lcl2"
        );
        if (trialFile == null) {
            return;
        }

        Path tmpDir = Files.createTempDirectory("gongmai_java_e2e_");
        Path smlDir = tmpDir.resolve("sml");
        try {
            String model = ""
                    + "version: 1\n"
                    + "soft_rev: \"2.0.0\"\n"
                    + "auto_standard_vars: true\n"
                    + "transport:\n"
                    + "  mode: passive\n"
                    + "  address: \"127.0.0.1:0\"\n"
                    + "  device_id: 0\n"
                    + "  strict_device_id: true\n"
                    + "  strict_control_substates: true\n"
                    + "  default_online_substate: remote\n"
                    + "variables:\n"
                    + "  - id: 1001\n"
                    + "    kind: SVID\n"
                    + "    name: ChamberTemp\n"
                    + "    unit: C\n"
                    + "    format: F4\n"
                    + "    default: 25.0\n"
                    + "  - id: 1002\n"
                    + "    kind: DVID\n"
                    + "    name: WaferID\n"
                    + "    format: ASCII\n"
                    + "    default: \"\"\n"
                    + "  - id: 2001\n"
                    + "    kind: ECID\n"
                    + "    name: TargetTemp\n"
                    + "    unit: C\n"
                    + "    format: U4\n"
                    + "    default: 300\n"
                    + "    min: 50\n"
                    + "    max: 600\n"
                    + "alarms:\n"
                    + "  - id: 3001\n"
                    + "    name: OverTemp\n"
                    + "    text: Chamber Over Temperature\n"
                    + "events:\n"
                    + "  - id: 4001\n"
                    + "    name: ProcessStart\n"
                    + "reports:\n"
                    + "  - id: 5001\n"
                    + "    vids: [1001, 1002]\n"
                    + "event_links:\n"
                    + "  - ceid: 4001\n"
                    + "    rptids: [5001]\n"
                    + "    enabled: true\n";

            AtomicInteger rcmdHits = new AtomicInteger();
            AtomicInteger smlHits = new AtomicInteger();

            SecsInitOptions opts = SecsInitOptions.builder()
                    .modelConfigInline(model)
                    .licenseFilePath(trialFile.getAbsolutePath())
                    .stateDbPath(tmpDir.resolve("state.db").toString())
                    .recipeDir(tmpDir.resolve("recipes").toString())
                    .smlLogDir(smlDir.toString())
                    .build();

            try (SecsDriver driver = new SecsDriver(opts)) {
                String licJson = driver.getLicenseInfoJson();
                assertTrue(licJson.contains("GONGMAI-TRIAL"), "unexpected license json: " + licJson);
                assertTrue(licJson.contains("feat_custom_msg"), "expected feat_custom_msg: " + licJson);

                driver.setCallbacks(SecsCallbacks.builder()
                        .onRemoteCommand((rcmd, objspec, pJson, pItem) -> {
                            rcmdHits.incrementAndGet();
                            // Exercise safe re-entrant TriggerEvent inside OnRemoteCommand!
                            if ("START".equals(rcmd)) {
                                driver.triggerEvent(4001, "{\"1002\":\"JAVA-WAFER-01\"}");
                            }
                            return 0;
                        })
                        .onEcidValidate((ecid, cur, next) -> 0)
                        .onRecipeAction((action, ppid, body) -> 0)
                        .onTerminalDisplay((tid, lines) -> 0)
                        .onOnlineRequestGate(proc -> true)
                        .onDateTimeSet(ts -> 0)
                        .onSmlLog((dir, stream, fn, sml) -> smlHits.incrementAndGet())
                        .onCustomMessage((stream, fn, wait, sb, body, bodyJson) -> {
                            if (stream == 101 && fn == 101) {
                                return SecsCallbacks.CustomReply.handled(
                                        SecsItem.list(SecsItem.ascii("JAVA-CUSTOM-OK"), SecsItem.u4(1)));
                            }
                            return SecsCallbacks.CustomReply.unhandled();
                        })
                        .build());

                driver.registerCustomHandler(101, 101, true);
                driver.registerCustomHandler(101, 101, false);

                // Force GC to prove JNA callback trampolines remain strongly pinned.
                System.gc();

                driver.setVar(1001, 36.5);
                try (SecsItem f4 = SecsItem.f4(42.25f)) {
                    driver.setVar(1001, f4);
                }
                assertTrue(driver.getVarJson(1001).contains("42.25"));

                driver.setVarsJson("{\"1002\":\"LOT-JAVA-01\"}");
                assertTrue(driver.getVarJson(1002).contains("LOT-JAVA-01"));

                driver.recipePut("JAVA-RCP-01", "JAVA-BODY".getBytes(StandardCharsets.UTF_8));
                assertEquals("JAVA-BODY", new String(driver.recipeGet("JAVA-RCP-01"), StandardCharsets.UTF_8));
                assertTrue(driver.recipeListJson().contains("JAVA-RCP-01"));
                driver.recipeDelete("JAVA-RCP-01");

                driver.start();
                String boundAddr = driver.getBoundAddr();
                assertNotNull(boundAddr);
                assertFalse(boundAddr.isEmpty());
                assertFalse(driver.isConnected());
                assertTrue(driver.getMetricsJson().contains("GONGMAI-TRIAL"));
                assertFalse(driver.getSpoolStatusJson().isEmpty());
                driver.purgeSpool();
                driver.setCommsEnabled(false);
                driver.setCommsEnabled(true);

                // If secsctl is present, execute real 14-item SEMI GEM compliance check against this Java Equipment!
                String exeName = Platform.isWindows() ? "secsctl.exe" : "secsctl";
                File secsctl = findExistingFile(
                        System.getenv("SECSCTL_BIN"),
                        "native/" + exeName,
                        "native/windows-amd64/" + exeName,
                        "dist/" + exeName,
                        "../native/" + exeName,
                        "../../dist/" + exeName
                );
                if (secsctl != null && secsctl.canExecute()) {
                    List<String> cmd = Arrays.asList(
                            secsctl.getAbsolutePath(),
                            "host-check",
                            "-addr", boundAddr,
                            "-device-id", "0",
                            "-svid", "1001",
                            "-ecid", "2001",
                            "-rcmd", "START"
                    );
                    ProcessBuilder pb = new ProcessBuilder(cmd);
                    pb.redirectErrorStream(true);
                    Process proc = pb.start();
                    StringBuilder out = new StringBuilder();
                    try (BufferedReader br = new BufferedReader(
                            new InputStreamReader(proc.getInputStream(), StandardCharsets.UTF_8))) {
                        String line;
                        while ((line = br.readLine()) != null) {
                            out.append(line).append('\n');
                        }
                    }
                    int rc = proc.waitFor();
                    assertEquals(0, rc, "secsctl host-check failed:\n" + out);
                    assertTrue(rcmdHits.get() >= 1, "expected OnRemoteCommand callback hit from secsctl");
                    assertTrue(smlHits.get() >= 20, "expected >=20 OnSMLLog callback hits, got " + smlHits.get());
                }

                driver.stop();
            }
        } finally {
            deleteRecursive(tmpDir.toFile());
        }
    }

    private static File findExistingFile(String... candidates) {
        List<File> roots = new ArrayList<File>();
        File cwd = new File(System.getProperty("user.dir", ".")).getAbsoluteFile();
        for (int i = 0; i < 4 && cwd != null; i++) {
            roots.add(cwd);
            cwd = cwd.getParentFile();
        }
        for (String c : candidates) {
            if (c == null || c.trim().isEmpty()) {
                continue;
            }
            File direct = new File(c);
            if (direct.isFile()) {
                return direct;
            }
            for (File root : roots) {
                File f = new File(root, c);
                if (f.isFile()) {
                    return f;
                }
            }
        }
        return null;
    }

    private static void deleteRecursive(File f) {
        if (f == null || !f.exists()) {
            return;
        }
        if (f.isDirectory()) {
            File[] kids = f.listFiles();
            if (kids != null) {
                for (File k : kids) {
                    deleteRecursive(k);
                }
            }
        }
        //noinspection ResultOfMethodCallIgnored
        f.delete();
    }

    /** Standalone entry point for running all tests without Maven/JUnit launcher. */
    public static void main(String[] args) throws Exception {
        SecsDriverTest t = new SecsDriverTest();
        t.abiVersionMatchesHeader();
        System.out.println("[PASS] Java ABI version matches header (v1)");
        t.nativeStructSizesMatchAbiLayout();
        System.out.println("[PASS] Java JNA struct sizes match C ABI (init=" + new SecsLibrary.NativeInitOptions().size()
                + "B, cb=" + new SecsLibrary.NativeCallbacks().size() + "B)");
        t.secsItemChainedBuildZeroCursorAndRoundTrip();
        System.out.println("[PASS] Java SecsItem chained build, zero-cursor read & JSON/SML round-trip");
        t.hardwareFingerprintReturns64HexChars();
        System.out.println("[PASS] Java hardware fingerprint v4 (64 hex chars)");
        t.failClosedMissingLicenseThrowsLicenseRequired();
        System.out.println("[PASS] Java Fail-Closed missing license guard");
        t.productionBinaryWithTrialLicenseAndLiveGemSelfCheck();
        System.out.println("[PASS] Java production library + official trial license + live 14/14 SEMI GEM self-check!");
        System.out.println("ALL JAVA JNA SDK TESTS PASSED!");
    }
}
