using System;

namespace DPDFNetMic
{
    public class VoicePreset
    {
        public string Key;
        public string Name;
        public string Hint;
        public double BassDb;
        public double TrebleDb;
        public double PitchSemitones;

        public VoicePreset(string key, string name, string hint, double bassDb, double trebleDb, double pitch)
        {
            Key = key;
            Name = name;
            Hint = hint;
            BassDb = bassDb;
            TrebleDb = trebleDb;
            PitchSemitones = pitch;
        }

        public override string ToString() { return Name; }
    }

    /// <summary>Plain-language presets for the Bass / Treble / Pitch knobs.</summary>
    public static class VoicePresets
    {
        public const string CustomKey = "custom";
        public const string CustomName = "Custom";

        public static readonly VoicePreset[] All = new VoicePreset[]
        {
            new VoicePreset("natural", "Natural", "Balanced, untouched voice.", 0, 0, 0),
            new VoicePreset("rich_voice", "Rich voice", "Warmer and fuller low end.", 4, 1, 0),
            new VoicePreset("warm", "Warm", "Soft low end, gentle top end.", 3, -1, 0),
            new VoicePreset("clear", "Clear", "Crisp, easy-to-hear speech.", 0, 4, 0),
            new VoicePreset("bright", "Bright", "Light, airy presence.", -1, 3, 0),
        };

        public static VoicePreset Find(string key)
        {
            if (string.IsNullOrEmpty(key)) return All[0];
            foreach (VoicePreset p in All)
                if (string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase)) return p;
            return null;
        }

        public static string NameFor(string key)
        {
            VoicePreset p = Find(key);
            return p != null ? p.Name : CustomName;
        }

        public static string KeyForName(string name)
        {
            foreach (VoicePreset p in All)
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p.Key;
            return CustomKey;
        }
    }
}
