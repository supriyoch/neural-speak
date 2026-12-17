using System;
using Microsoft.Win32;

namespace DPDFNetMic
{
    /// <summary>HKCU Run entry: "&lt;exe&gt;" --autostart</summary>
    public static class AutoStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "Neural Speak";
        private const string LegacyValueName = "DPDFNet Mic";

        public static bool IsEnabled()
        {
            return !string.IsNullOrEmpty(CurrentCommand());
        }

        public static string CurrentCommand()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (key == null) return null;
                    string v = key.GetValue(ValueName) as string;
                    if (!string.IsNullOrEmpty(v)) return v;
                    return key.GetValue(LegacyValueName) as string;
                }
            }
            catch
            {
                return null;
            }
        }

        public static void SetCommand(string command)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (key == null) throw new InvalidOperationException("Could not open the Run registry key.");
                if (string.IsNullOrEmpty(command))
                {
                    if (key.GetValue(ValueName) != null) key.DeleteValue(ValueName, false);
                    if (key.GetValue(LegacyValueName) != null) key.DeleteValue(LegacyValueName, false);
                }
                else
                {
                    key.SetValue(ValueName, command, RegistryValueKind.String);
                    if (key.GetValue(LegacyValueName) != null) key.DeleteValue(LegacyValueName, false);
                }
            }
        }

        public static void Set(bool enabled, string exePath)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (key == null) throw new InvalidOperationException("Could not open the Run registry key.");
                if (enabled)
                {
                    string cmd = "\"" + exePath + "\" --autostart";
                    key.SetValue(ValueName, cmd, RegistryValueKind.String);
                    if (key.GetValue(LegacyValueName) != null) key.DeleteValue(LegacyValueName, false);
                }
                else
                {
                    if (key.GetValue(ValueName) != null) key.DeleteValue(ValueName, false);
                    if (key.GetValue(LegacyValueName) != null) key.DeleteValue(LegacyValueName, false);
                }
            }
        }
    }
}
