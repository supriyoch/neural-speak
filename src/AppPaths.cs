using System;
using System.IO;
using System.Reflection;

namespace DPDFNetMic
{
    /// <summary>Fixed locations used by the app and the bridge script.</summary>
    public static class AppPaths
    {
        public static string ExeDir
        {
            get { return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location); }
        }

        public static string ExePath
        {
            get { return Assembly.GetExecutingAssembly().Location; }
        }

        public static string BridgeScript { get { return Path.Combine(ExeDir, "bridge.py"); } }
        public static string SettingsPath { get { return Path.Combine(ExeDir, "settings.json"); } }
        public static string LogPath { get { return Path.Combine(ExeDir, "bridge.log"); } }
        public static string CliLogPath { get { return Path.Combine(ExeDir, "app-cli.log"); } }
        /// <summary>Written by the installer when VB-CABLE isn't installed yet; the app finishes setup on next launch.</summary>
        public static string PendingSetupFlagPath { get { return Path.Combine(ExeDir, "setup-pending.flag"); } }

        public static string PythonPath
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("DPDFNET_PYTHON");
                string[] candidates = new string[]
                {
                    env,
                    Path.Combine(ExeDir, "runtime", "python.exe"),
                    @"C:\c\Users\Soopy\DPDFNet-env\Scripts\python.exe",
                    @"C:\Users\Soopy\DPDFNet-env\Scripts\python.exe",
                };
                foreach (string c in candidates)
                {
                    if (!string.IsNullOrEmpty(c) && File.Exists(c)) return c;
                }
                return null;
            }
        }
    }
}
