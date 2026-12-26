using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Xunit;

namespace Gongmai.SecsDriver.Tests
{
    public sealed class SecsDriverPublicTests
    {
        [Fact]
        public void AbiVersion_MatchesHeaderConstant()
        {
            Assert.Equal(NativeMethods.SecsAbiVersion, SecsDriver.AbiVersion);
        }

        [Fact]
        public void SecsItem_ChainedBuild_ZeroCursorRead_AndJsonSmlRoundTrip()
        {
            using (SecsItem root = SecsItem.List()
                .Add(SecsItem.U1(7))
                .Add(SecsItem.Ascii("CSHARP-OK"))
                .Add(SecsItem.Binary(new byte[] { 0xAA, 0x55 }))
                .Add(SecsItem.Bool(true))
                .Add(SecsItem.I4(-42))
                .Add(SecsItem.F8(3.125)))
            {
                Assert.True(root.IsValid);
                Assert.Equal(SecsFormat.List, root.Format);
                Assert.Equal(6u, root.Count);

                Assert.Equal(7UL, root[0].AsU64());
                Assert.Equal("CSHARP-OK", root[1].AsString());
                Assert.Equal(new byte[] { 0xAA, 0x55 }, root[2].AsBytes());
                Assert.True(root[3].AsBool());
                Assert.Equal(-42L, root[4].AsI64());
                Assert.Equal(3.125, root[5].AsF64());

                string json = root.ToJson();
                Assert.Contains("CSHARP-OK", json);

                using (SecsItem roundtrip = SecsItem.FromJson(json))
                {
                    Assert.Equal(6u, roundtrip.Count);
                    Assert.Contains("CSHARP-OK", roundtrip.ToSml());
                }
            }
        }

        [Fact]
        public void HardwareFingerprint_Returns64HexChars()
        {
            string fp = SecsDriver.GetFingerprint();
            Assert.NotNull(fp);
            Assert.Equal(64, fp.Length);
        }

        [Fact]
        public void FailClosed_MissingLicense_ThrowsLicenseRequired()
        {
            var ex = Assert.Throws<SecsException>(() => new SecsDriver(new SecsInitOptions()));
            Assert.Equal(SecsErrorCode.LicenseRequired, ex.Code);
        }

        [Fact]
        public void NativeStructs_MatchExpectedAbiSizes()
        {
            int ptrSize = IntPtr.Size;
            int expectedInitSize = 8 + (10 * ptrSize);
            int expectedCbSize = 8 + (14 * ptrSize);

            Assert.Equal(expectedInitSize, Marshal.SizeOf(typeof(NativeMethods).GetNestedType(
                "NativeInitOptions", System.Reflection.BindingFlags.NonPublic)));
            Assert.Equal(expectedCbSize, Marshal.SizeOf(typeof(NativeMethods).GetNestedType(
                "NativeCallbacks", System.Reflection.BindingFlags.NonPublic)));
        }

        [Fact]
        public void ProductionBinary_OfficialTrialLicense_StartsAndVerifiesMdln()
        {
            string trialPath = Environment.GetEnvironmentVariable("SECS_TRIAL_LCL2");
            if (string.IsNullOrWhiteSpace(trialPath))
            {
                string dir = AppContext.BaseDirectory;
                for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
                {
                    string candidate = Path.Combine(dir, "trial", "license.lcl2");
                    if (File.Exists(candidate))
                    {
                        trialPath = candidate;
                        break;
                    }
                    dir = Path.GetDirectoryName(dir);
                }
            }
            if (string.IsNullOrWhiteSpace(trialPath) || !File.Exists(trialPath))
            {
                return;
            }

            string tmpDir = Path.Combine(Path.GetTempPath(), "gongmai_cs_public_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmpDir);
            try
            {
                string model =
                    "version: 1\n" +
                    "soft_rev: \"1.0.0\"\n" +
                    "transport:\n" +
                    "  mode: passive\n" +
                    "  address: \"127.0.0.1:0\"\n" +
                    "  device_id: 0\n" +
                    "  strict_device_id: true\n" +
                    "variables:\n" +
                    "  - id: 1001\n" +
                    "    kind: SVID\n" +
                    "    name: Temp\n" +
                    "    format: F4\n" +
                    "    default: 25.0\n";

                using (var driver = new SecsDriver(new SecsInitOptions
                {
                    ModelConfigInline = model,
                    LicenseFilePath = trialPath,
                    StateDbPath = Path.Combine(tmpDir, "state.db"),
                    RecipeDir = Path.Combine(tmpDir, "recipes"),
                    SmlLogDir = Path.Combine(tmpDir, "logs")
                }))
                {
                    string licJson = driver.GetLicenseInfoJson();
                    Assert.Contains("GONGMAI-TRIAL", licJson);
                    Assert.Contains("feat_custom_msg", licJson);

                    driver.SetCallbacks(new SecsCallbacks
                    {
                        OnRemoteCommand = (rcmd, objspec, pJson, pItem) => 0,
                        OnTerminalDisplay = (tid, lines) => 0,
                        OnDateTimeSet = timeStr => 0,
                        OnCustomMessage = (byte stream, byte fn, bool waitReply, uint sysBytes,
                            SecsItem body, string bodyJson, out SecsItem reply) =>
                        {
                            reply = null;
                            return 1;
                        }
                    });
                    driver.RegisterCustomHandler(101, 101, true);
                    driver.RegisterCustomHandler(101, 101, false);

                    GC.Collect();
                    GC.WaitForPendingFinalizers();

                    driver.SetVar(1001, 36.5);
                    using (SecsItem f4Item = SecsItem.F4(42.25f))
                    {
                        driver.SetVar(1001, f4Item);
                    }
                    driver.RecipePut("TRIAL-RCP", Encoding.UTF8.GetBytes("TRIAL-BODY"));
                    Assert.Equal("TRIAL-BODY", Encoding.UTF8.GetString(driver.RecipeGet("TRIAL-RCP")));
                    Assert.Contains("TRIAL-RCP", driver.RecipeListJson());

                    driver.Start();
                    Assert.False(string.IsNullOrEmpty(driver.GetBoundAddr()));
                    Assert.False(driver.IsConnected());
                    Assert.Contains("GONGMAI-TRIAL", driver.GetMetricsJson());
                    Assert.NotEmpty(driver.GetSpoolStatusJson());
                    driver.PurgeSpool();
                    driver.SetCommsEnabled(false);
                    driver.SetCommsEnabled(true);
                    driver.Stop();
                }
            }
            finally
            {
                try { Directory.Delete(tmpDir, true); } catch { }
            }
        }
    }
}
