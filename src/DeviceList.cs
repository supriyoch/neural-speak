using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace DPDFNetMic
{
    public class DeviceListResult
    {
        public string[] Inputs = new string[0];
        public string[] Outputs = new string[0];
        public string DefaultOutput = "";
        public string Error;

        public bool Ok
        {
            get { return Error == null; }
        }
    }

    /// <summary>Asks bridge.py --list-devices for the WASAPI endpoints.</summary>
    public static class DeviceList
    {
        public static DeviceListResult Query(int timeoutMs)
        {
            DeviceListResult res = new DeviceListResult();
            string python = AppPaths.PythonPath;
            if (python == null)
            {
                res.Error = "Python environment not found.";
                return res;
            }
            if (!File.Exists(AppPaths.BridgeScript))
            {
                res.Error = "bridge.py not found next to the app.";
                return res;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = python,
                    Arguments = "-u \"" + AppPaths.BridgeScript + "\" --list-devices",
                    WorkingDirectory = AppPaths.ExeDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                };
                StringBuilder sb = new StringBuilder();
                StringBuilder eb = new StringBuilder();
                using (Process p = new Process { StartInfo = psi })
                {
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) sb.AppendLine(e.Data);
                    };
                    p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) eb.AppendLine(e.Data);
                    };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        res.Error = "Listing audio devices timed out.";
                        return res;
                    }
                    p.WaitForExit(); // flush the async readers
                    if (p.ExitCode != 0)
                    {
                        string err = LastNonEmptyLine(eb.ToString());
                        res.Error = err ?? ("python exited with code " + p.ExitCode);
                        return res;
                    }
                }
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> d = ser.Deserialize<Dictionary<string, object>>(sb.ToString().Trim());
                res.Inputs = ToStrings(d, "inputs");
                res.Outputs = ToStrings(d, "outputs");
                object dv;
                if (d != null && d.TryGetValue("default_output", out dv))
                {
                    res.DefaultOutput = (dv as string) ?? "";
                }
            }
            catch (Exception ex)
            {
                res.Error = ex.Message;
            }
            return res;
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

        private static string LastNonEmptyLine(string text)
        {
            string[] lines = (text ?? "").Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string t = lines[i].Trim();
                if (t.Length > 0) return t;
            }
            return null;
        }
    }
}
