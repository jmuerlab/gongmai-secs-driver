using System;
using System.Threading;
using Gongmai.SecsDriver;

namespace BasicEquipment
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            string modelPath = args.Length > 0 ? args[0] : "examples/equipment_model.yaml";
            string licensePath = args.Length > 1 ? args[1] : "trial/license.lcl2";

            Console.WriteLine($"Gongmai SECS/GEM C# SDK (ABI v{SecsDriver.AbiVersion})");
            Console.WriteLine($"Hardware Fingerprint: {SecsDriver.GetFingerprint()}");

            using (var driver = new SecsDriver(new SecsInitOptions
            {
                ModelConfigPath = modelPath,
                LicenseFilePath = licensePath,
                StateDbPath = "./secs_state.db",
                RecipeDir = "./recipes",
                SmlLogDir = "./logs"
            }))
            {
                Console.WriteLine($"Verified License: {driver.GetLicenseInfoJson()}");

                driver.SetCallbacks(new SecsCallbacks
                {
                    OnControlStateChanged = (from, to) =>
                        Console.WriteLine($"[CTRL] {from} -> {to}"),
                    OnRemoteCommand = (rcmd, objspec, paramsJson, paramsItem) =>
                    {
                        Console.WriteLine($"[RCMD] {rcmd} params={paramsJson} count={paramsItem.Count}");
                        return 0; // HCACK=0 (Accepted)
                    },
                    OnEcidValidate = (ecid, curVal, newVal) => 0,
                    OnTerminalDisplay = (tid, linesJson) =>
                    {
                        Console.WriteLine($"[TERM {tid}] {linesJson}");
                        return 0; // ACKC10=0 (Accepted)
                    },
                    OnDateTimeSet = timeStr =>
                    {
                        Console.WriteLine($"[S2F31] {timeStr}");
                        return 0; // TIACK=0 (Accepted)
                    }
                });

                driver.SetVar(1001, 25.5);
                driver.Start();
                Console.WriteLine($"HSMS Equipment listening on {driver.GetBoundAddr()}");

                using (SecsItem sample = SecsItem.List().Add(SecsItem.U1(1)).Add(SecsItem.Ascii("OK")))
                {
                    Console.WriteLine("Sample SML:\n" + sample.ToSml());
                }

                driver.TriggerEvent(4001, "{\"1002\":\"WAFER-001\"}");
                Thread.Sleep(2000);
                driver.Stop();
            }

            return 0;
        }
    }
}
