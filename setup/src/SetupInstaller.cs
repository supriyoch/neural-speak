using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Management;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace DPDFNetMic.Setup
{
    public class SetupOptions
    {
        public string TargetDir;
        public List<string> Models = new List<string>();
        public bool NoShortcuts;
        public bool NoRegistry;
        public bool NoCableTune;
    }

    public class DeviceInfo
    {
        public string[] Inputs = new string[0];
        public string[] Outputs = new string[0];
        public string DefaultInput = "";
        public string DefaultOutput = "";
    }

    public class InstallResult
    {
        public bool CablePresent;
        public string CableOutput = "";
        public string InputDevice = "";
        public string DefaultModel = "";
        public List<string> Downloaded = new List<string>();
    }

    public static class SetupInstaller
    {
        public const string Version = "1.0.0";
        public const string VbCableZipUrl = "https://download.vb-audio.com/Download_CABLE/VBCABLE_Driver_Pack46.zip";
        public const string VbCableZipName = "VBCABLE_Driver_Pack46.zip";
        public const string VbCableFolderName = "VBCABLE_Driver_Pack46";
        public const string AppExeName = "NeuralSpeak.exe";
        public const string AppDisplayName = "Neural Speak";
        public const string PendingFlagFileName = "setup-pending.flag";
        /// <summary>VB-CABLE internal latency target: 3 x 512-sample shared-mode buffer (about 32 ms at 48 kHz).</summary>
        public const int LowLatencySamples = 1536;

        /// <summary>Unzips the official VB-CABLE pack into destDir (files unmodified) and returns VBCABLE_Setup_x64.exe.</summary>
        private static string ExtractVbCable(string zipPath, string destDir)
        {
            Directory.CreateDirectory(destDir);
            string root = Path.GetFullPath(destDir);
            if (!root.EndsWith(Path.DirectorySeparatorChar.ToString())) root += Path.DirectorySeparatorChar;
            using (ZipArchive zip = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry e in zip.Entries)
                {
                    string rel = e.FullName.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                    string dest = Path.GetFullPath(Path.Combine(destDir, rel));
                    if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.IsNullOrEmpty(e.Name))
                    {
                        Directory.CreateDirectory(dest);
                    }
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        if (File.Exists(dest)) File.Delete(dest);
                        e.ExtractToFile(dest, true);
                    }
                }
            }
            string exe = Path.Combine(destDir, "VBCABLE_Setup_x64.exe");
            if (!File.Exists(exe)) throw new IOException("VBCABLE_Setup_x64.exe was not found in the downloaded pack.");
            return exe;
        }

        /// <summary>
        /// Saves the official VB-CABLE pack (unmodified) to destDir\VBCABLE_Driver_Pack46.zip.
        /// VB-Audio's licence allows redistributing the package AS IS but not integrating
        /// its driver installation into another installer, so the user runs its setup manually.
        /// </summary>
        private static string DownloadVbCable(string destDir)
        {
            Directory.CreateDirectory(destDir);
            string dest = Path.Combine(destDir, VbCableZipName);
            string tmp = dest + ".part";
            try
            {
                try { System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12; } catch { }
                System.Net.HttpWebRequest req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(VbCableZipUrl);
                req.UserAgent = "NeuralSpeakSetup/1.0";
                req.AllowAutoRedirect = true;
                req.Timeout = 30000;
                req.ReadWriteTimeout = 60000;
                using (System.Net.HttpWebResponse resp = (System.Net.HttpWebResponse)req.GetResponse())
                using (Stream input = resp.GetResponseStream())
                using (FileStream output = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    input.CopyTo(output);
                }
                FileInfo fi = new FileInfo(tmp);
                if (fi.Length < 500000) throw new IOException("Downloaded VB-CABLE pack is too small (" + fi.Length + " bytes).");
                if (File.Exists(dest)) File.Delete(dest);
                File.Move(tmp, dest);
                return dest;
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                throw;
            }
        }

        /// <summary>
        /// Automatic VB-CABLE preparation: downloads the official unmodified pack, unpacks it to
        /// Downloads\\VBCABLE_Driver_Pack46, deletes the zip and opens Explorer with
        /// VBCABLE_Setup_x64.exe selected. The user runs VB-CABLE's own setup (licence).
        /// </summary>
        public static string PrepareVbCable(string downloadsDir, Action<string> status, Action<int> progress)
        {
            Action<string> log = delegate(string m) { if (status != null) status(m); };
            Action<int> prog = delegate(int v) { if (progress != null) progress(v); };
            log("Downloading the virtual audio setup…");
            prog(8);
            string zip = DownloadVbCable(downloadsDir);
            prog(55);
            string folder = Path.Combine(downloadsDir, VbCableFolderName);
            string exe = ExtractVbCable(zip, folder);
            prog(92);
            try { File.Delete(zip); } catch { }
            OpenInExplorer(exe);
            prog(100);
            return exe;
        }

        public static void OpenInExplorer(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true });
                else if (!string.IsNullOrEmpty(path))
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
            }
            catch { }
        }

        public static string VbCableSetupPath(string downloadsDir)
        {
            return Path.Combine(downloadsDir, VbCableFolderName, "VBCABLE_Setup_x64.exe");
        }

        private static Stream Resource(string name)
        {
            Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (s == null) throw new InvalidOperationException("Missing embedded payload: " + name);
            return s;
        }

        public static string DefaultTargetDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs", "NeuralSpeak");
            }
        }

        public static InstallResult Run(SetupOptions o, Action<string> status, Action<int> progress, Action<int> modelPercent = null)
        {
            Action<string> log = delegate(string m) { if (status != null) status(m); };
            Action<int> prog = delegate(int v) { if (progress != null) progress(v); };
            Action<int> mpct = delegate(int v) { if (modelPercent != null) modelPercent(v); };
            if (o.Models == null) o.Models = new List<string>();
            if (o.Models.Count == 0)
            {
                foreach (ModelOption m in Models.All) o.Models.Add(m.Id);
            }
            InstallResult result = new InstallResult();
            string target = o.TargetDir;
            Directory.CreateDirectory(target);
            KillRunning(target);

            // 1. app files
            log("Installing application files…");
            prog(2);
            ExtractResource("app.exe", Path.Combine(target, AppExeName));
            ExtractResource("bridge.py", Path.Combine(target, "bridge.py"));
            prog(6);

            // 2. runtime
            log("Unpacking the Python runtime…");
            string runtimeDir = Path.Combine(target, "runtime");
            try { if (Directory.Exists(runtimeDir)) Directory.Delete(runtimeDir, true); } catch { }
            Directory.CreateDirectory(runtimeDir);
            int entries = 0, done = 0;
            using (Stream rs = Resource("runtime.zip"))
            using (ZipArchive zip = new ZipArchive(rs, ZipArchiveMode.Read))
            {
                entries = zip.Entries.Count;
                foreach (ZipArchiveEntry e in zip.Entries)
                {
                    done++;
                    string rel = e.FullName.Replace('/', Path.DirectorySeparatorChar);
                    string dest = Path.Combine(runtimeDir, rel);
                    if (string.IsNullOrEmpty(e.Name))
                    {
                        Directory.CreateDirectory(dest);
                    }
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        e.ExtractToFile(dest, true);
                    }
                    if ((done % 25) == 0 || done == entries)
                        prog(6 + (int)(29.0 * done / Math.Max(1, entries)));
                }
            }
            prog(36);

            // 3. devices + virtual cable detection
            log("Detecting audio devices…");
            DeviceInfo info = QueryDevices(target);
            string cable = PickCableOutput(info.Outputs);
            result.CablePresent = !string.IsNullOrEmpty(cable);
            result.CableOutput = cable ?? "";
            string input = PickInput(info);
            result.InputDevice = input;
            prog(40);

            // 3b. optimize the virtual cable's internal latency (needs admin; skipped in tests)
            if (!string.IsNullOrEmpty(cable) && !o.NoCableTune)
            {
                log("Optimizing VB-CABLE latency…");
                try { ApplyCableLowLatency(cable, null); } catch { }
            }

            // 4. download selected models that are not in the cache yet
            long totalBytes = 0;
            long doneBytes = 0;
            List<ModelOption> missing = new List<ModelOption>();
            foreach (string id in o.Models)
            {
                ModelOption m = FindModel(id);
                if (m == null) continue;
                if (!ModelStore.IsInstalled(m.Id))
                {
                    missing.Add(m);
                    totalBytes += (long)(m.SizeMb * 1048576.0);
                }
            }
            mpct(0);
            if (missing.Count == 0)
            {
                mpct(100);
            }
            else
            {
                log("Downloading voice models…");
                foreach (ModelOption m in missing)
                {
                    log("Downloading " + m.Label + " (" + m.SizeLabel + ")…");
                    long baseBytes = doneBytes;
                    long modelBytes = (long)(m.SizeMb * 1048576.0);
                    ModelStore.Download(m.Id, delegate(long got, long total)
                    {
                        long t = total > 0 ? total : modelBytes;
                        double fraction = totalBytes > 0 ? (double)(baseBytes + Math.Min(got, t)) / totalBytes : 1.0;
                        prog(40 + (int)(50.0 * Math.Min(1.0, fraction)));
                        mpct((int)Math.Min(100, Math.Round(100.0 * fraction)));
                    });
                    doneBytes += modelBytes;
                    result.Downloaded.Add(m.Id);
                    if (totalBytes > 0)
                        mpct((int)Math.Min(100, Math.Round(100.0 * doneBytes / totalBytes)));
                }
            }
            prog(90);
            if (missing.Count > 0) log("Finishing up…");

            // 5. settings, uninstaller, readme
            Settings settings = new Settings();
            settings.Model = PickDefaultModel(o.Models);
            result.DefaultModel = settings.Model;
            settings.InputDevice = input;
            settings.OutputDevice = result.CablePresent ? cable : Settings.DefaultOutput;
            settings.Listen = false;
            settings.ListenDevice = "";
            settings.GainDb = 0.0;
            settings.Save(Path.Combine(target, "settings.json"));
            File.WriteAllText(Path.Combine(target, "uninstall.ps1"), UninstallScript(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(target, "README.txt"), ReadmeText(settings.InputDevice, settings.OutputDevice), new UTF8Encoding(false));
            if (result.CablePresent) ClearPendingSetup(target); else WritePendingSetup(target);
            prog(94);

            // 6. shortcuts + registry
            if (!o.NoShortcuts)
            {
                log("Creating shortcuts…");
                CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppDisplayName + ".lnk"),
                    Path.Combine(target, AppExeName), target);
                CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppDisplayName + ".lnk"),
                    Path.Combine(target, AppExeName), target);
                RemoveLegacyShortcuts();
            }
            if (!o.NoRegistry)
            {
                log("Registering uninstaller…");
                WriteUninstallRegistry(target);
            }
            prog(100);
            log(result.CablePresent
                ? "Installed — everything is ready."
                : "App installed — virtual audio cable (VB-CABLE) not detected yet.");
            return result;
        }

        private static ModelOption FindModel(string id)
        {
            foreach (ModelOption m in Models.All) if (m.Id == id) return m;
            return null;
        }

        private static string PickDefaultModel(List<string> selected)
        {
            if (selected == null) return Settings.DefaultModel;
            if (selected.Contains("dpdfnet2_48khz_hr")) return "dpdfnet2_48khz_hr";
            if (selected.Contains("baseline")) return "baseline";
            if (selected.Count > 0) return selected[0];
            return Settings.DefaultModel;
        }

        private static void ExtractResource(string resourceName, string dest)
        {
            using (Stream s = Resource(resourceName))
            using (FileStream fs = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                s.CopyTo(fs);
            }
        }

        private static void KillRunning(string target)
        {
            try
            {
                foreach (Process p in Process.GetProcessesByName("NeuralSpeak"))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                }
                foreach (Process p in Process.GetProcessesByName("DPDFNetMic"))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                }
            }
            catch { }
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name='python.exe'"))
                {
                    foreach (ManagementObject mo in searcher.Get())
                    {
                        string cl = mo["CommandLine"] as string;
                        if (cl != null &&
                            cl.IndexOf(target, StringComparison.OrdinalIgnoreCase) >= 0 &&
                            cl.IndexOf("bridge.py", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            try { Process.GetProcessById(Convert.ToInt32(mo["ProcessId"])).Kill(); } catch { }
                        }
                    }
                }
            }
            catch { }
            System.Threading.Thread.Sleep(400);
        }

        private static DeviceInfo QueryDevices(string targetDir)
        {
            DeviceInfo info = new DeviceInfo();
            string py = Path.Combine(targetDir, "runtime", "python.exe");
            string bridge = Path.Combine(targetDir, "bridge.py");
            if (!File.Exists(py) || !File.Exists(bridge)) return info;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = py,
                    Arguments = "-u \"" + bridge + "\" --list-devices",
                    WorkingDirectory = targetDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                };
                StringBuilder sb = new StringBuilder();
                using (Process p = new Process { StartInfo = psi })
                {
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) sb.AppendLine(e.Data); };
                    p.Start();
                    p.BeginOutputReadLine();
                    if (!p.WaitForExit(30000)) { try { p.Kill(); } catch { } return info; }
                    p.WaitForExit();
                }
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> d = ser.Deserialize<Dictionary<string, object>>(sb.ToString().Trim());
                info.Inputs = ToStrings(d, "inputs");
                info.Outputs = ToStrings(d, "outputs");
                object v;
                if (d != null && d.TryGetValue("default_output", out v)) info.DefaultOutput = (v as string) ?? "";
                if (d != null && d.TryGetValue("default_input", out v)) info.DefaultInput = (v as string) ?? "";
            }
            catch { }
            return info;
        }

        private static string[] ToStrings(Dictionary<string, object> d, string key)
        {
            List<string> list = new List<string>();
            object v;
            if (d != null && d.TryGetValue(key, out v) && !(v is string))
            {
                System.Collections.IEnumerable en = v as System.Collections.IEnumerable;
                if (en != null)
                {
                    foreach (object o in en)
                    {
                        string s = o as string;
                        if (!string.IsNullOrEmpty(s)) list.Add(s);
                    }
                }
            }
            return list.ToArray();
        }

        private static string PickCableOutput(string[] outputs)
        {
            if (outputs == null) return null;
            foreach (string s in outputs) if (s == "CABLE Input (VB-Audio Virtual Cable)") return s;
            foreach (string s in outputs) if (s.StartsWith("CABLE-C Input", StringComparison.OrdinalIgnoreCase)) return s;
            foreach (string s in outputs)
                if (s.IndexOf("CABLE", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    s.IndexOf("Input", StringComparison.OrdinalIgnoreCase) >= 0) return s;
            return null;
        }

        private static string PickInput(DeviceInfo info)
        {
            string input = info.DefaultInput;
            if (string.IsNullOrEmpty(input) || input.IndexOf("CABLE", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                input = "";
                foreach (string s in info.Inputs)
                {
                    if (s.IndexOf("CABLE", StringComparison.OrdinalIgnoreCase) < 0) { input = s; break; }
                }
            }
            if (string.IsNullOrEmpty(input) && info.Inputs.Length > 0) input = info.Inputs[0];
            return input ?? "";
        }

        private static void CreateShortcut(string lnkPath, string exePath, string workDir)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(lnkPath));
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object sh = Activator.CreateInstance(t);
                object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnkPath });
                Type lt = lnk.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { exePath });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { workDir });
                lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { exePath + ",0" });
                                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { "Neural Speak microphone control" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
            }
            catch { }
        }

        private static void WritePendingSetup(string targetDir)
        {
            try { File.WriteAllText(Path.Combine(targetDir, PendingFlagFileName), "pending\r\n"); } catch { }
        }

        private static void ClearPendingSetup(string targetDir)
        {
            try
            {
                string flag = Path.Combine(targetDir, PendingFlagFileName);
                if (File.Exists(flag)) File.Delete(flag);
            }
            catch { }
        }

        private static void RemoveLegacyShortcuts()
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                foreach (string lnk in new string[]
                {
                    Path.Combine(desktop, "DPDFNet Mic.lnk"),
                    Path.Combine(desktop, "Finish DPDFNet Mic Setup.lnk"),
                    Path.Combine(programs, "DPDFNet Mic.lnk"),
                })
                {
                    if (File.Exists(lnk)) File.Delete(lnk);
                }
            }
            catch { }
        }

        private static string CableLatencyValueName(string cableName, out string serviceName)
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

        /// <summary>
        /// Lowers the VB-CABLE internal latency to LowLatencySamples in HKLM and restarts its
        /// audio device so it takes effect (requires Administrator; returns false otherwise).
        /// </summary>
        private static bool ApplyCableLowLatency(string cableName, Action<string> status)
        {
            Action<string> log = delegate(string m) { if (status != null) status(m); };
            try
            {
                string svc;
                string valName = CableLatencyValueName(cableName, out svc);
                if (valName == null) { log("Cable latency: unrecognised cable endpoint, skipped."); return false; }
                using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\VB-Audio\Cable"))
                {
                    if (key == null) return false;
                    object cur = key.GetValue(valName);
                    int curInt = -1;
                    try { if (cur != null) curInt = Convert.ToInt32(cur); } catch { }
                    if (curInt > 0 && curInt <= LowLatencySamples)
                    {
                        log("Cable latency already " + curInt + " samples.");
                    }
                    else
                    {
                        key.SetValue(valName, LowLatencySamples, RegistryValueKind.DWord);
                        log("Cable latency set to " + LowLatencySamples + " samples.");
                    }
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
                    log("Restarted the virtual cable device.");
                }
                return true;
            }
            catch (Exception ex)
            {
                log("Cable latency not applied: " + ex.Message);
                return false;
            }
        }

        private static void WriteUninstallRegistry(string target)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\NeuralSpeak"))
            {
                k.SetValue("DisplayName", AppDisplayName);
                k.SetValue("DisplayVersion", Version);
                k.SetValue("Publisher", AppDisplayName);
                k.SetValue("InstallLocation", target);
                k.SetValue("DisplayIcon", Path.Combine(target, AppExeName));
                k.SetValue("UninstallString",
                    "powershell.exe -NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(target, "uninstall.ps1") + "\"");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", 180000, RegistryValueKind.DWord);
            }
        }

        private static string UninstallScript()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("$ErrorActionPreference = 'SilentlyContinue'");
            sb.AppendLine("$dir = Split-Path -Parent $MyInvocation.MyCommand.Path");
            sb.AppendLine("Get-Process NeuralSpeak,DPDFNetMic | Stop-Process -Force");
            sb.AppendLine("Get-CimInstance Win32_Process -Filter \"Name='python.exe'\" | Where-Object { $_.CommandLine -like \"*$dir*\" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }");
            sb.AppendLine("Remove-Item -LiteralPath (Join-Path ([Environment]::GetFolderPath('Desktop')) 'Neural Speak.lnk') -Force");
            sb.AppendLine("Remove-Item -LiteralPath (Join-Path ([Environment]::GetFolderPath('Desktop')) 'DPDFNet Mic.lnk') -Force");
            sb.AppendLine("Remove-Item -LiteralPath (Join-Path ([Environment]::GetFolderPath('Desktop')) 'Finish DPDFNet Mic Setup.lnk') -Force");
            sb.AppendLine("Remove-Item -LiteralPath (Join-Path ([Environment]::GetFolderPath('Programs')) 'Neural Speak.lnk') -Force");
            sb.AppendLine("Remove-Item -LiteralPath (Join-Path ([Environment]::GetFolderPath('Programs')) 'DPDFNet Mic.lnk') -Force");
            sb.AppendLine("Remove-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Run' -Name 'Neural Speak'");
            sb.AppendLine("Remove-ItemProperty -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Run' -Name 'DPDFNet Mic'");
            sb.AppendLine("Remove-Item -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\NeuralSpeak' -Recurse -Force");
            sb.AppendLine("Remove-Item -Path 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\DPDFNetMic' -Recurse -Force");
            sb.AppendLine("Remove-Item -Recurse -Force (Join-Path $env:LOCALAPPDATA 'dpdfnet')");
            sb.AppendLine("Start-Process -WindowStyle Hidden cmd.exe -ArgumentList '/c','ping','127.0.0.1','-n','2','>nul','&','rmdir','/s','/q',\"`\"$dir`\"\"");
            return sb.ToString();
        }

        private static string ReadmeText(string input, string output)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Neural Speak");
            sb.AppendLine("=============");
            sb.AppendLine();
            sb.AppendLine("1. Open Neural Speak from the desktop shortcut and click Enable.");
            sb.AppendLine("2. Neural Speak is already set to use \"" + input + "\" as your microphone and \"" + output + "\" as the virtual microphone.");
            sb.AppendLine("3. In Discord, Zoom, Google Meet, Teams or any other app, choose the virtual microphone shown in");
            sb.AppendLine("   the app's \"In other apps\" card (for example \"CABLE-C Output\").");
            sb.AppendLine("4. Pick how much background noise to remove with the Mode dropdown in General.");
            sb.AppendLine();
            sb.AppendLine("Voice shaping: turn on Tune my voice in the Voice page to use the Bass, Treble and Pitch knobs");
            sb.AppendLine("and presets such as Rich voice. All six modes are downloaded by the installer.");
            sb.AppendLine();
            sb.AppendLine("The virtual audio cable is VB-CABLE by VB-Audio Software (www.vb-cable.com, donationware).");
            sb.AppendLine("If VB-CABLE was not installed yet, setup downloaded the official pack to");
            sb.AppendLine("Downloads\\VBCABLE_Driver_Pack46 and opened it for you. Run VBCABLE_Setup_x64.exe, click Yes,");
            sb.AppendLine("click Install Driver, restart Windows, then open Neural Speak from the desktop shortcut —");
            sb.AppendLine("the app finishes the cable setup automatically.");
            return sb.ToString();
        }
    }
}
