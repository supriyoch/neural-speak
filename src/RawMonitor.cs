using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace DPDFNetMic
{
    /// <summary>
    /// Runs `bridge.py --raw-listen`: routes the raw microphone to the listen
    /// device (no model) while the bridge itself is stopped, so the unprocessed
    /// mic can still be auditioned on the Listen device.
    /// </summary>
    public class RawMonitor : IDisposable
    {
        public event Action Changed;
        public event Action<double, double> LevelChanged;

        public string LastError { get; private set; }

        private Process _proc;
        private volatile bool _stopping;
        private readonly object _gate = new object();
        private StreamWriter _log;

        public RawMonitor()
        {
            LastError = null;
        }

        public bool IsRunning
        {
            get
            {
                Process p = _proc;
                if (p == null) return false;
                try { return !p.HasExited; }
                catch { return false; }
            }
        }

        public bool Start(Settings settings, string configPath)
        {
            lock (_gate)
            {
                if (_proc != null)
                {
                    try
                    {
                        if (!_proc.HasExited) return true;
                    }
                    catch { }
                    _proc = null;
                    CloseLog();
                }
                LastError = null;

                string python = AppPaths.PythonPath;
                if (python == null) { LastError = "Python environment not found."; return false; }
                if (!File.Exists(AppPaths.BridgeScript)) { LastError = "bridge.py not found next to the app."; return false; }
                try { settings.Save(configPath); } catch { }

                try
                {
                    _log = new StreamWriter(Path.Combine(AppPaths.ExeDir, "monitor.log"), false, new UTF8Encoding(false));
                    _log.AutoFlush = true;
                    _log.WriteLine("--- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " raw listen start");
                }
                catch { _log = null; }

                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = python,
                    Arguments = "-u \"" + AppPaths.BridgeScript + "\" --config \"" + configPath + "\" --raw-listen",
                    WorkingDirectory = AppPaths.ExeDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                };

                _stopping = false;
                Process p = new Process { StartInfo = psi, EnableRaisingEvents = true };
                p.OutputDataReceived += OnOut;
                p.ErrorDataReceived += OnErr;
                p.Exited += OnExit;
                try
                {
                    p.Start();
                }
                catch (Exception ex)
                {
                    CloseLog();
                    LastError = "Could not start python: " + ex.Message;
                    return false;
                }
                _proc = p;
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                return true;
            }
        }

        public void Stop()
        {
            Process p;
            lock (_gate)
            {
                p = _proc;
                if (p == null) return;
                _stopping = true;
            }
            try
            {
                if (!p.HasExited)
                {
                    try
                    {
                        ProcessStartInfo tk = new ProcessStartInfo(
                            Path.Combine(Environment.SystemDirectory, "taskkill.exe"),
                            "/PID " + p.Id + " /T /F");
                        tk.UseShellExecute = false;
                        tk.CreateNoWindow = true;
                        tk.RedirectStandardOutput = true;
                        tk.RedirectStandardError = true;
                        using (Process t = Process.Start(tk))
                        {
                            if (t != null) t.WaitForExit(3000);
                        }
                    }
                    catch { }
                    if (!p.HasExited)
                    {
                        p.Kill();
                        p.WaitForExit(3000);
                    }
                }
            }
            catch { }
            lock (_gate)
            {
                if (_proc == p)
                {
                    _proc = null;
                    CloseLog();
                    LastError = null;
                }
            }
        }

        public void Dispose()
        {
            Stop();
        }

        private void OnOut(object sender, DataReceivedEventArgs e)
        {
            if (e.Data == null) return;
            string line = e.Data;
            if (line.StartsWith("level "))
            {
                string[] parts = line.Split(' ');
                double li, lo;
                if (parts.Length >= 3 &&
                    double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out li) &&
                    double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out lo))
                {
                    Action<double, double> h = LevelChanged;
                    if (h != null)
                    {
                        try { h(li, lo); } catch { }
                    }
                }
                return;
            }
            WriteLog("out", line);
        }

        private void OnErr(object sender, DataReceivedEventArgs e)
        {
            if (e.Data == null) return;
            string line = e.Data.Trim();
            if (line.Length == 0) return;
            lock (_gate)
            {
                WriteLog("err", line);
                LastError = line;
            }
        }

        private void OnExit(object sender, EventArgs e)
        {
            Process p = (Process)sender;
            bool notify = false;
            lock (_gate)
            {
                if (_proc != p) return;
                _proc = null;
                CloseLog();
                if (!_stopping) notify = true;
            }
            if (notify)
            {
                Action h = Changed;
                if (h != null)
                {
                    try { h(); } catch { }
                }
            }
        }

        private void WriteLog(string kind, string line)
        {
            try
            {
                if (_log != null) _log.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff") + " " + kind + " " + line);
            }
            catch { }
        }

        private void CloseLog()
        {
            try
            {
                if (_log != null) { _log.Flush(); _log.Dispose(); }
            }
            catch { }
            _log = null;
        }
    }
}
