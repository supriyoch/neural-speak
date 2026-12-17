using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace DPDFNetMic
{
    public static class Program
    {
        private const string MutexName = "Local\\NeuralSpeak.SingleInstance";
        private const string ShowEventName = "Local\\NeuralSpeak.Show";

        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "--tune-cable")
            {
                return CableTuner.ApplyLowLatency(args[1]) ? 0 : 1;
            }
            if (args.Contains("--selftest"))
            {
                return SelfTest.Run();
            }

            bool autoStart = args.Contains("--autostart");
            string shotPath = null;
            string shotPageName = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--shot" && i + 1 < args.Length) shotPath = args[++i];
                else if (args[i] == "--shot-page" && i + 1 < args.Length) shotPageName = args[++i];
            }
            int initialPage = 0;
            if (shotPageName != null)
            {
                string p = shotPageName.Trim().ToLowerInvariant();
                if (p == "general") initialPage = 0;
                else if (p == "voice") initialPage = 1;
                else if (p == "sound") initialPage = 2;
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Ask the running instance to show its window, then exit.
                    try
                    {
                        using (EventWaitHandle show = EventWaitHandle.OpenExisting(ShowEventName))
                        {
                            show.Set();
                        }
                    }
                    catch { }
                    return 0;
                }

                EventWaitHandle showEvent = null;
                try
                {
                    showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
                }
                catch { }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                {
                    try
                    {
                        File.AppendAllText(AppPaths.CliLogPath,
                            DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " UI EXCEPTION " + e.Exception + Environment.NewLine);
                    }
                    catch { }
                };

                using (MainForm form = new MainForm(autoStart, shotPath, showEvent, initialPage))
                {
                    Application.Run(form);
                }

                GC.KeepAlive(mutex);
                if (showEvent != null) showEvent.Dispose();
            }
            return 0;
        }
    }
}
