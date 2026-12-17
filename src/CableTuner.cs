using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace DPDFNetMic
{
    /// <summary>VB-Audio virtual cable detection + low-latency tuning shared by the app's finish-setup flow.</summary>
    public static class CableTuner
    {
        public const int LowLatencySamples = 1536;

        public static string PickCableOutput(string[] outputs)
        {
            if (outputs == null) return null;
            foreach (string s in outputs) if (s == "CABLE Input (VB-Audio Virtual Cable)") return s;
            foreach (string s in outputs) if (s.StartsWith("CABLE-C Input", StringComparison.OrdinalIgnoreCase)) return s;
            foreach (string s in outputs)
                if (s.IndexOf("CABLE", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    s.IndexOf("Input", StringComparison.OrdinalIgnoreCase) >= 0) return s;
            return null;
        }

        private static string LatencyValueName(string cableName, out string serviceName)
        {
            serviceName = null;
            if (string.IsNullOrEmpty(cableName)) return null;
            if (cableName.IndexOf("CABLE-C", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                serviceName = "VBAudio101WDMCableCMME";
                return "VBAudio101WDMCableC_Latency";
            }
            if (cableName.IndexOf("CABLE-D", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                serviceName = "VBAudio102WDMCableDMME";
                return "VBAudio102WDMCableD_Latency";
            }
            if (cableName.IndexOf("VB-Audio Virtual Cable", StringComparison.OrdinalIgnoreCase) >= 0 &&
                cableName.StartsWith("CABLE Input", StringComparison.OrdinalIgnoreCase))
            {
                serviceName = "VBAudioVACMME";
                return "VBAudioCableWDM_Latency";
            }
            return null;
        }

        /// <summary>True when the cable is already at or below LowLatencySamples (or unknown — don't prompt UAC).</summary>
        public static bool IsOptimized(string cableName)
        {
            try
            {
                string svc;
                string valName = LatencyValueName(cableName, out svc);
                if (valName == null) return true;
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\VB-Audio\Cable", false))
                {
                    if (key == null) return true;
                    object cur = key.GetValue(valName);
                    if (cur == null) return true;
                    int v = Convert.ToInt32(cur);
                    return v > 0 && v <= LowLatencySamples;
                }
            }
            catch
            {
                return true;
            }
        }

        /// <summary>Writes LowLatencySamples and restarts the cable device (requires Administrator).</summary>
        public static bool ApplyLowLatency(string cableName)
        {
            try
            {
                string svc;
                string valName = LatencyValueName(cableName, out svc);
                if (valName == null) return false;
                using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\VB-Audio\Cable"))
                {
                    if (key == null) return false;
                    object cur = key.GetValue(valName);
                    int curInt = -1;
                    try { if (cur != null) curInt = Convert.ToInt32(cur); } catch { }
                    if (!(curInt > 0 && curInt <= LowLatencySamples))
                        key.SetValue(valName, LowLatencySamples, RegistryValueKind.DWord);
                }
                string instance = "";
                try
                {
                    using (RegistryKey ek = Registry.LocalMachine.OpenSubKey(
                        @"SYSTEM\CurrentControlSet\Services\" + svc + @"\Enum", false))
                    {
                        if (ek != null) instance = (ek.GetValue("0") as string) ?? "";
                    }
                }
                catch { }
                if (!string.IsNullOrEmpty(instance))
                {
                    ProcessStartInfo psi = new ProcessStartInfo(
                        Path.Combine(Environment.SystemDirectory, "pnputil.exe"),
                        "/restart-device \"" + instance + "\"");
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    using (Process p = Process.Start(psi))
                    {
                        if (p != null)
                        {
                            p.StandardOutput.ReadToEnd();
                            p.StandardError.ReadToEnd();
                            if (!p.WaitForExit(20000)) { try { p.Kill(); } catch { } }
                        }
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
