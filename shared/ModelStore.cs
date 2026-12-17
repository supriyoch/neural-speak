using System;
using System.IO;
using System.Net;

namespace DPDFNetMic
{
    /// <summary>Local ONNX model cache (%LOCALAPPDATA%\dpdfnet\models, or DPDFNET_MODEL_DIR).</summary>
    public static class ModelStore
    {
        public static string ModelsDir
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("DPDFNET_MODEL_DIR");
                if (!string.IsNullOrEmpty(env)) return env;
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "dpdfnet", "models");
            }
        }

        public static string ModelPath(string id)
        {
            return Path.Combine(ModelsDir, id + ".onnx");
        }

        public static bool IsInstalled(string id)
        {
            try
            {
                FileInfo fi = new FileInfo(ModelPath(id));
                return fi.Exists && fi.Length > 0;
            }
            catch
            {
                return false;
            }
        }

        private static string UrlFor(string id)
        {
            return "https://huggingface.co/Ceva-IP/DPDFNet/resolve/main/onnx/" + id + ".onnx?download=true";
        }

        /// <summary>Download a model into the cache. progress(received, total) runs on the calling thread.</summary>
        public static void Download(string id, Action<long, long> progress)
        {
            Directory.CreateDirectory(ModelsDir);
            string dest = ModelPath(id);
            string tmp = dest + ".part";
            try
            {
                try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(UrlFor(id));
                req.UserAgent = "NeuralSpeak/1.0";
                req.AllowAutoRedirect = true;
                req.Timeout = 30000;
                req.ReadWriteTimeout = 60000;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream input = resp.GetResponseStream())
                using (FileStream output = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    long total = resp.ContentLength;
                    byte[] buf = new byte[65536];
                    long got = 0;
                    int n;
                    while ((n = input.Read(buf, 0, buf.Length)) > 0)
                    {
                        output.Write(buf, 0, n);
                        got += n;
                        if (progress != null) progress(got, total);
                    }
                    if (got < 100000) throw new IOException("Downloaded file is too small (" + got + " bytes).");
                }
                if (File.Exists(dest)) File.Delete(dest);
                File.Move(tmp, dest);
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                throw;
            }
        }
    }
}
