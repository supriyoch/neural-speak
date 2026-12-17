using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DPDFNetMic
{
    /// <summary>
    /// Headless checks: paths, device listing, settings, autostart entry, and a real
    /// start/stop of the bridge. Writes app-cli.log next to the exe; exit code 0 = PASS.
    /// </summary>
    public static class SelfTest
    {
        public static int Run()
        {
            StringBuilder log = new StringBuilder();
            int pass = 0, fail = 0;
            Action<string, bool, string> check = delegate(string name, bool ok, string detail)
            {
                log.AppendLine((ok ? "PASS " : "FAIL ") + name + (string.IsNullOrEmpty(detail) ? "" : " — " + detail));
                if (ok) pass++; else fail++;
            };

            try
            {
                log.AppendLine("Neural Speak selftest " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

                // 1. paths
                check("python exists", AppPaths.PythonPath != null, AppPaths.PythonPath ?? "not found");
                check("bridge.py exists", File.Exists(AppPaths.BridgeScript), AppPaths.BridgeScript);
                check("settings path", AppPaths.SettingsPath.Length > 0, AppPaths.SettingsPath);

                // 1b. every model offered in the dropdown must be cached locally and catalogued with size/notes
                foreach (ModelOption mo in Models.All)
                {
                    string f = ModelStore.ModelPath(mo.Id);
                    check("model cached: " + mo.Id, File.Exists(f), File.Exists(f) ? mo.SizeLabel : "missing " + f);
                    check("model info: " + mo.Id, mo.SizeMb > 0 && !string.IsNullOrEmpty(mo.LevelText),
                        mo.SizeLabel + " · " + mo.LevelText);
                }

                // 2. devices
                DeviceListResult dev = DeviceList.Query(20000);
                check("device query", dev.Ok && dev.Inputs.Length > 0 && dev.Outputs.Length > 0,
                    dev.Ok ? dev.Inputs.Length + " inputs, " + dev.Outputs.Length + " outputs" : dev.Error);
                if (dev.Ok)
                {
                    check("default input present", Array.IndexOf(dev.Inputs, Settings.DefaultInput) >= 0, Settings.DefaultInput);
                    check("default output present", Array.IndexOf(dev.Outputs, Settings.DefaultOutput) >= 0, Settings.DefaultOutput);
                }

                // 3. settings round trip (temp file, quotes and backslash included)
                string tmp = Path.Combine(Path.GetTempPath(), "dpdfnet-mic-selftest-" + Guid.NewGuid().ToString("N") + ".json");
                Settings s = new Settings
                {
                    Model = "dpdfnet8_48khz_hr",
                    InputDevice = "Test \"Input\"",
                    OutputDevice = "Test \\Output",
                    Listen = true,
                    ListenDevice = "Test Device 2",
                    GainDb = 12,
                    BassDb = 4,
                    TrebleDb = 1,
                    PitchSemitones = -1,
                    TuningEnabled = false,
                    VoicePreset = "rich_voice",
                };
                s.Save(tmp);
                Settings back = Settings.Load(tmp);
                try { File.Delete(tmp); } catch { }
                check("settings round trip",
                    back.Model == s.Model && back.InputDevice == s.InputDevice && back.OutputDevice == s.OutputDevice &&
                    back.Listen == s.Listen && back.ListenDevice == s.ListenDevice && back.GainDb == s.GainDb &&
                    back.BassDb == s.BassDb && back.TrebleDb == s.TrebleDb && back.PitchSemitones == s.PitchSemitones &&
                    back.TuningEnabled == s.TuningEnabled && back.VoicePreset == s.VoicePreset,
                    back.Model + " / " + back.InputDevice + " / " + back.OutputDevice +
                    " / listen=" + back.Listen + " / gainDb=" + back.GainDb +
                    " / bass=" + back.BassDb + " treble=" + back.TrebleDb + " pitch=" + back.PitchSemitones +
                    " tuning=" + back.TuningEnabled + " preset=" + back.VoicePreset);

                // 4. autostart registry round trip (restore previous state)
                string prevCmd = AutoStart.CurrentCommand();
                bool was = AutoStart.IsEnabled();
                AutoStart.Set(true, AppPaths.ExePath);
                bool on = AutoStart.IsEnabled();
                string cmd = AutoStart.CurrentCommand() ?? "";
                AutoStart.Set(false, AppPaths.ExePath);
                bool off = AutoStart.IsEnabled();
                if (was) AutoStart.SetCommand(!string.IsNullOrEmpty(prevCmd) ? prevCmd : ("\"" + AppPaths.ExePath + "\" --autostart"));
                check("autostart toggle", on && !off && cmd.IndexOf(AppPaths.ExePath, StringComparison.OrdinalIgnoreCase) >= 0,
                    "on=" + on + " off=" + off + " restored=" + was + " cmd=" + cmd);

                // 5. live bridge start/stop with the current settings
                Settings live = Settings.Load(AppPaths.SettingsPath);
                log.AppendLine("INFO live settings: model=" + live.Model + " input=" + live.InputDevice + " output=" + live.OutputDevice);
                using (BridgeRunner runner = new BridgeRunner())
                {
                    bool started = runner.Start(live, AppPaths.SettingsPath);
                    check("bridge process started", started, runner.LastError ?? "");
                    if (started)
                    {
                        Stopwatch sw = Stopwatch.StartNew();
                        while (runner.State == BridgeState.Starting && sw.Elapsed.TotalSeconds < 30)
                        {
                            Application.DoEvents();
                            Thread.Sleep(50);
                        }
                        check("bridge reaches RUNNING", runner.State == BridgeState.Running,
                            runner.State + " · " + runner.Detail + (runner.State == BridgeState.Error ? " · " + runner.LastError : ""));

                        if (runner.State == BridgeState.Running)
                        {
                            // first stats line is printed 5 s after RUNNING
                            sw.Restart();
                            while (runner.StatsLines < 1 && sw.Elapsed.TotalSeconds < 9)
                            {
                                Application.DoEvents();
                                Thread.Sleep(50);
                            }
                            string stats = runner.LastStats ?? "(none)";
                            bool framesOk = stats.Contains("'in':") && !stats.Contains("'in': 0");
                            check("bridge processes audio (stats line, frames in > 0)", runner.StatsLines >= 1 && framesOk, stats);

                            int dropped = ParseStat(stats, "drops");
                            check("no dropped input blocks", runner.StatsLines >= 1 && dropped == 0, "drops=" + dropped);
                        }

                        runner.Stop();
                        Application.DoEvents();
                        check("bridge stops", runner.State == BridgeState.Stopped, runner.State.ToString());
                    }
                }

                // 5b. listen/monitor path on a temp config: RUNNING listen=on, stats carry lunder/ldrops and ldrops=0
                string listenCfg = Path.Combine(Path.GetTempPath(), "dpdfnet-mic-listen-" + Guid.NewGuid().ToString("N") + ".json");
                Settings ls = new Settings
                {
                    Model = live.Model,
                    InputDevice = live.InputDevice,
                    OutputDevice = live.OutputDevice,
                    Listen = true,
                    ListenDevice = "",
                    GainDb = 12,
                    BassDb = 4,
                    TrebleDb = 1,
                    PitchSemitones = -1,
                    TuningEnabled = true,
                    VoicePreset = "rich_voice",
                };
                try
                {
                    using (BridgeRunner lr = new BridgeRunner())
                    {
                        bool gotLevel = false;
                        double maxLevelIn = 0;
                        lr.LevelChanged += delegate(double li, double lo)
                        {
                            if (li > 0) { gotLevel = true; if (li > maxLevelIn) maxLevelIn = li; }
                        };
                        bool lsStarted = lr.Start(ls, listenCfg);
                        check("listen bridge process started", lsStarted, lr.LastError ?? "");
                        if (lsStarted)
                        {
                            Stopwatch sw2 = Stopwatch.StartNew();
                            while (lr.State == BridgeState.Starting && sw2.Elapsed.TotalSeconds < 30)
                            {
                                Application.DoEvents();
                                Thread.Sleep(50);
                            }
                            check("listen bridge reaches RUNNING", lr.State == BridgeState.Running && (lr.Detail ?? "").Contains("Listen on"),
                                lr.State + " · " + lr.Detail + (lr.State == BridgeState.Error ? " · " + lr.LastError : ""));
                            if (lr.State == BridgeState.Running)
                            {
                                sw2.Restart();
                                while (lr.StatsLines < 1 && sw2.Elapsed.TotalSeconds < 9)
                                {
                                    Application.DoEvents();
                                    Thread.Sleep(50);
                                }
                                string lstats = lr.LastStats ?? "(none)";
                                int ldrops = ParseStat(lstats, "ldrops");
                                check("listen path active (lunder/ldrops present, ldrops=0)",
                                    lstats.Contains("'lunder':") && lstats.Contains("'ldrops':") && ldrops == 0, lstats);
                                check("level stream received (waveform meter)",
                                    gotLevel && maxLevelIn > 0, "maxRmsIn=" + maxLevelIn.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture));
                            }
                            lr.Stop();
                            Application.DoEvents();
                            string llog = File.Exists(AppPaths.LogPath) ? File.ReadAllText(AppPaths.LogPath) : "";
                            check("gain +12 dB applied", llog.Contains("Gain: +12 dB"), "");
                            check("voice tuning applied", llog.Contains("Tuning: on (bass +4, treble +1, pitch -1)"), "");
                            check("level lines kept out of log", !llog.Contains("level "), "");
                            check("listen bridge stops", lr.State == BridgeState.Stopped, lr.State.ToString());
                        }
                    }
                }
                finally
                {
                    try { if (File.Exists(listenCfg)) File.Delete(listenCfg); } catch { }
                }

                // 5c. raw listen mode while the bridge is stopped (--raw-listen)
                string rawCfg = Path.Combine(Path.GetTempPath(), "dpdfnet-mic-raw-" + Guid.NewGuid().ToString("N") + ".json");
                Settings rs = new Settings
                {
                    Model = live.Model,
                    InputDevice = live.InputDevice,
                    OutputDevice = live.OutputDevice,
                    Listen = true,
                    ListenDevice = "",
                    GainDb = 0,
                };
                try
                {
                    using (RawMonitor rm = new RawMonitor())
                    {
                        bool rawStarted = rm.Start(rs, rawCfg);
                        check("raw listen monitor starts", rawStarted, rm.LastError ?? "");
                        bool rawGotLevel = false;
                        double rawMax = 0;
                        rm.LevelChanged += delegate(double li, double lo)
                        {
                            if (li > 0) { rawGotLevel = true; if (li > rawMax) rawMax = li; }
                        };
                        Stopwatch sw3 = Stopwatch.StartNew();
                        while (!rawGotLevel && rm.IsRunning && sw3.Elapsed.TotalSeconds < 6)
                        {
                            Application.DoEvents();
                            Thread.Sleep(50);
                        }
                        Application.DoEvents();
                        check("raw listen streams level while stopped", rawGotLevel && rawMax > 0 && rm.IsRunning,
                            "running=" + rm.IsRunning + " maxRmsIn=" + rawMax.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture));
                        rm.Stop();
                        Application.DoEvents();
                        check("raw listen monitor stops", !rm.IsRunning, "error=" + (rm.LastError ?? ""));
                    }
                }
                finally
                {
                    try { if (File.Exists(rawCfg)) File.Delete(rawCfg); } catch { }
                }

                // 6. confirm no bridge process was left behind
                Thread.Sleep(400);
                int leftover = 0;
                try
                {
                    using (System.Management.ManagementObjectSearcher searcher =
                        new System.Management.ManagementObjectSearcher(
                            "SELECT CommandLine FROM Win32_Process WHERE Name='python.exe'"))
                    {
                        foreach (System.Management.ManagementObject mo in searcher.Get())
                        {
                            string cl = mo["CommandLine"] as string;
                            if (cl != null && cl.IndexOf("bridge.py", StringComparison.OrdinalIgnoreCase) >= 0) leftover++;
                        }
                    }
                }
                catch { leftover = -1; }
                check("no bridge process left running", leftover == 0, "leftover=" + leftover);
            }
            catch (Exception ex)
            {
                check("selftest exception", false, ex.ToString());
            }

            log.AppendLine("RESULT: " + pass + " passed, " + fail + " failed");
            try { File.WriteAllText(AppPaths.CliLogPath, log.ToString(), new UTF8Encoding(false)); } catch { }
            return fail == 0 ? 0 : 1;
        }

        private static int ParseStat(string stats, string key)
        {
            if (string.IsNullOrEmpty(stats)) return -1;
            string needle = "'" + key + "':";
            int i = stats.IndexOf(needle, StringComparison.Ordinal);
            if (i < 0) return -1;
            i += needle.Length;
            while (i < stats.Length && stats[i] == ' ') i++;
            int end = i;
            while (end < stats.Length && (char.IsDigit(stats[end]) || stats[end] == '-')) end++;
            int v;
            return int.TryParse(stats.Substring(i, end - i), out v) ? v : -1;
        }
    }
}
