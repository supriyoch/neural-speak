using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace DPDFNetMic
{
    /// <summary>Shared with bridge.py (settings.json next to the app).</summary>
    public class Settings
    {
        public const string DefaultModel = "dpdfnet2_48khz_hr";
        public const string DefaultInput = "Microphone (USB PnP Audio Device)";
        public const string DefaultOutput = "CABLE Input (VB-Audio Virtual Cable)";

        public string Model = DefaultModel;
        public string InputDevice = DefaultInput;
        public string OutputDevice = DefaultOutput;
        public bool Listen = false;
        public string ListenDevice = "";
        /// <summary>Microphone boost before the model (0..30).</summary>
        public double GainDb = 0.0;
        /// <summary>Voice tuning after the model: low shelf -6..+6, high shelf -6..+6, pitch -5..+5.</summary>
        public double BassDb = 0.0;
        public double TrebleDb = 0.0;
        public double PitchSemitones = 0.0;
        public bool TuningEnabled = true;
        public string VoicePreset = "natural";

        public static Settings Load(string path)
        {
            Settings s = new Settings();
            if (!File.Exists(path)) return s;
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> d = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
                if (d != null)
                {
                    object v;
                    if (d.TryGetValue("model", out v) && v is string && ((string)v).Trim().Length > 0)
                        s.Model = ((string)v).Trim();
                    if (d.TryGetValue("input_device", out v) && v is string && ((string)v).Trim().Length > 0)
                        s.InputDevice = ((string)v).Trim();
                    if (d.TryGetValue("output_device", out v) && v is string && ((string)v).Trim().Length > 0)
                        s.OutputDevice = ((string)v).Trim();
                    if (d.TryGetValue("listen", out v) && v is bool)
                        s.Listen = (bool)v;
                    if (d.TryGetValue("listen_device", out v) && v is string)
                        s.ListenDevice = ((string)v).Trim();
                    bool hasGainDb = false;
                    if (d.TryGetValue("gain_db", out v) && (v is int || v is long || v is double || v is decimal || v is float))
                    {
                        hasGainDb = true;
                        double g = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
                        s.GainDb = Math.Max(0.0, Math.Min(30.0, g));
                    }
                    // Older settings files used a boolean "gain" (+20 dB when true).
                    if (!hasGainDb && d.TryGetValue("gain", out v) && v is bool && (bool)v)
                        s.GainDb = 20.0;
                    if (d.TryGetValue("bass_db", out v) && IsNumber(v))
                        s.BassDb = Math.Max(-6.0, Math.Min(6.0, Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture)));
                    if (d.TryGetValue("treble_db", out v) && IsNumber(v))
                        s.TrebleDb = Math.Max(-6.0, Math.Min(6.0, Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture)));
                    if (d.TryGetValue("pitch_semitones", out v) && IsNumber(v))
                        s.PitchSemitones = Math.Max(-5.0, Math.Min(5.0, Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture)));
                    if (d.TryGetValue("tuning_enabled", out v) && v is bool)
                        s.TuningEnabled = (bool)v;
                    if (d.TryGetValue("voice_preset", out v) && v is string && ((string)v).Trim().Length > 0)
                        s.VoicePreset = ((string)v).Trim();
                }
            }
            catch
            {
                // Keep defaults on a malformed file; Save() will rewrite it cleanly.
            }
            return s;
        }

        private static bool IsNumber(object v)
        {
            return v is int || v is long || v is double || v is decimal || v is float;
        }

        public void Save(string path)
        {
            string json = "{\n" +
                "  \"model\": " + Quote(Model) + ",\n" +
                "  \"input_device\": " + Quote(InputDevice) + ",\n" +
                "  \"output_device\": " + Quote(OutputDevice) + ",\n" +
                "  \"listen\": " + (Listen ? "true" : "false") + ",\n" +
                "  \"listen_device\": " + Quote(ListenDevice) + ",\n" +
                "  \"gain_db\": " + GainDb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ",\n" +
                "  \"bass_db\": " + BassDb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ",\n" +
                "  \"treble_db\": " + TrebleDb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ",\n" +
                "  \"pitch_semitones\": " + PitchSemitones.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ",\n" +
                "  \"tuning_enabled\": " + (TuningEnabled ? "true" : "false") + ",\n" +
                "  \"voice_preset\": " + Quote(VoicePreset) + "\n" +
                "}\n";
            File.WriteAllText(path, json);
        }

        private static string Quote(string s)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder("\"");
            foreach (char c in (s ?? ""))
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < 32) sb.AppendFormat("\\u{0:x4}", (int)c);
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }
    }
}
