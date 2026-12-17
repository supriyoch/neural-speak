using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace DPDFNetMic
{
    public enum BridgeState { Stopped, Starting, Running, Error }

    /// <summary>Owns the bridge.py child process and turns its stdout/stderr into state.</summary>
    public class BridgeRunner : IDisposable
    {
        public event Action Changed;
        /// <summary>Raised for every "level &lt;rmsIn&gt; &lt;rmsOut&gt;" line from the bridge (~12 Hz).</summary>
        public event Action<double, double> LevelChanged;

        public BridgeState State { get; private set; }
        public string Detail { get; private set; }
        public string LastError { get; private set; }
        public int StatsLines { get; private set; }
        public string LastStats { get; private set; }

        private Process _proc;
        private volatile bool _stopping;
        private readonly object _gate = new object();
        private StreamWriter _log;

        public BridgeRunner()
        {
            State = BridgeState.Stopped;
            Detail = "Bridge is not running.";
        }

        public bool Start(Settings settings, string configPath)
        {
            lock (_gate)
            {
                if (_proc != null && !_proc.HasExited) return true;
                LastError = null;
                StatsLines = 0;
                LastStats = null;

                string python = AppPaths.PythonPath;
                if (python == null) { Fail("Python environment not found (DPDFNet-env)."); return false; }
                if (!File.Exists(AppPaths.BridgeScript)) { Fail("bridge.py not found next to the app."); return false; }
                if (!File.Exists(configPath))
                {
                    try { settings.Save(configPath); }
                    catch (Exception ex) { Fail("Could not save settings: " + ex.Message); return false; }
                }

                try
                {
                    _log = new StreamWriter(AppPaths.LogPath, false, new UTF8Encoding(false));
                    _log.AutoFlush = true;
                    _log.WriteLine("--- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " start model=" + settings.Model);
                }
                catch { _log = null; }

                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = python,
                    Arguments = "-u \"" + AppPaths.BridgeScript + "\" --config \"" + configPath + "\"",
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
                _proc = p;
                SetState(BridgeState.Starting, "Loading " + settings.Model + "…");
                try
                {
                    p.Start();
                }
                catch (Exception ex)
                {
                    _proc = null;
                    CloseLog();
                    Fail("Could not start python: " + ex.Message);
                    return false;
                }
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
                    // The venv python.exe is a launcher that spawns the real interpreter
                    // as a child process; /T kills the whole tree.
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
                    SetState(BridgeState.Stopped, "Bridge is not running.");
                }
            }
        }

        public void Dispose()
        {
            Stop();
        }

        private void Fail(string message)
        {
            LastError = message;
            SetState(BridgeState.Error, message);
        }

        private void OnExit(object sender, EventArgs e)
        {
            Process p = (Process)sender;
            lock (_gate)
            {
                if (_proc != p) return;
                _proc = null;
                CloseLog();
                if (_stopping)
                {
                    SetState(BridgeState.Stopped, "Bridge is not running.");
                }
                else
                {
                    int code = 0;
                    try { code = p.ExitCode; } catch { }
                    string msg = !string.IsNullOrEmpty(LastError)
                        ? LastError
                        : ("Bridge exited unexpectedly (code " + code + ").");
                    LastError = msg;
                    SetState(BridgeState.Error, msg);
                }
            }
        }

        private void OnOut(object sender, DataReceivedEventArgs e)
        {
            if (e.Data == null) return;
            string line = e.Data;
            lock (_gate)
            {
                if (!line.StartsWith("level ")) WriteLog("out", line);
                if (line.StartsWith("Input: "))
                {
                    // parsed for completeness; the settings file is the source of truth
                }
                else if (line.StartsWith("Loading "))
                {
                    if (State == BridgeState.Starting)
                    {
                        Detail = line.TrimEnd('.') + "…";
                        Raise();
                    }
                }
                else if (line.StartsWith("RUNNING"))
                {
                    string model = "Model";
                    int i = line.IndexOf("model=", StringComparison.Ordinal);
                    if (i >= 0)
                    {
                        model = line.Substring(i + 6);
                        int semi = model.IndexOf(';');
                        if (semi >= 0) model = model.Substring(0, semi);
                        model = model.Trim();
                    }
                        bool listenOn = line.IndexOf("listen=on", StringComparison.Ordinal) >= 0;
                    SetState(BridgeState.Running,
                        model + " · virtual cable live" + (listenOn ? " · Listen on" : ""));
                }
                else if (line.StartsWith("stats "))
                {
                    StatsLines++;
                    LastStats = line;
                }
                else if (line.StartsWith("level "))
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
                }
            }
        }

        private void OnErr(object sender, DataReceivedEventArgs e)
        {
            if (e.Data == null) return;
            string line = e.Data.Trim();
            if (line.Length == 0) return;
            lock (_gate)
            {
                WriteLog("err", line);
                // Last line of a traceback is the useful message; drop the exception class prefix for the UI.
                LastError = line.StartsWith("RuntimeError: ") ? line.Substring("RuntimeError: ".Length) : line;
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

        private void SetState(BridgeState state, string detail)
        {
            State = state;
            Detail = detail;
            Raise();
        }

        private void Raise()
        {
            Action h = Changed;
            if (h != null)
            {
                try { h(); } catch { }
            }
        }
    }
}
