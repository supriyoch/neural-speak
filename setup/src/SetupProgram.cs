using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DPDFNetMic.Setup
{
    public static class SetupProgram
    {
        [STAThread]
        public static int Main(string[] args)
        {
            SetupOptions o = new SetupOptions();
            o.TargetDir = SetupInstaller.DefaultTargetDir;
            string shotPath = null;
            string modelsDir = null;
            string shotState = "loading";
            bool silent = false;
            string logPath = null;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--silent") { silent = true; }
                else if (a == "--target" && i + 1 < args.Length) o.TargetDir = args[++i];
                else if (a == "--models" && i + 1 < args.Length)
                {
                    foreach (string id in args[++i].Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                        o.Models.Add(id.Trim());
                }
                else if (a == "--models-dir" && i + 1 < args.Length) modelsDir = args[++i];
                else if (a == "--no-shortcuts") o.NoShortcuts = true;
                else if (a == "--no-registry") o.NoRegistry = true;
                else if (a == "--no-cable-tune") o.NoCableTune = true;
                else if (a == "--log" && i + 1 < args.Length) logPath = args[++i];
                else if (a == "--shot" && i + 1 < args.Length) shotPath = args[++i];
                else if (a == "--shot-state" && i + 1 < args.Length) shotState = args[++i];
            }
            if (!string.IsNullOrEmpty(modelsDir))
                Environment.SetEnvironmentVariable("DPDFNET_MODEL_DIR", modelsDir);

            if (!string.IsNullOrEmpty(shotPath))
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (SetupForm f = new SetupForm(o, shotPath, shotState))
                {
                    Application.Run(f);
                }
                return 0;
            }

            if (silent)
            {
                StringBuilder log = new StringBuilder();
                try
                {
                    InstallResult res = SetupInstaller.Run(o,
                        delegate(string msg) { log.AppendLine("STATUS " + msg); },
                        delegate(int pct) { log.AppendLine("PROGRESS " + pct); });
                    log.AppendLine("RESULT cable=" + res.CablePresent + " cableOutput=" + res.CableOutput +
                        " input=" + res.InputDevice + " model=" + res.DefaultModel +
                        " downloaded=" + string.Join(",", res.Downloaded.ToArray()));
                    if (logPath != null) File.WriteAllText(logPath, log.ToString(), new UTF8Encoding(false));
                    return 0;
                }
                catch (Exception ex)
                {
                    log.AppendLine("ERROR " + ex);
                    if (logPath != null) { try { File.WriteAllText(logPath, log.ToString(), new UTF8Encoding(false)); } catch { } }
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
            {
                MessageBox.Show("Setup error: " + e.Exception.Message, "Neural Speak Setup",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            using (SetupForm f = new SetupForm(o, null))
            {
                Application.Run(f);
            }
            return 0;
        }
    }
}
