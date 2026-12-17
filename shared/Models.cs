using System;
using System.Drawing;
using System.Windows.Forms;

namespace DPDFNetMic
{
    public class ModelOption
    {
        public string Id;
        public string Label;
        public string Note;
        public string LevelText;
        public double SizeMb;

        public ModelOption(string id, string label, string note, string levelText, double sizeMb)
        {
            Id = id;
            Label = label;
            Note = note;
            LevelText = levelText;
            SizeMb = sizeMb;
        }

        public string SizeLabel
        {
            get { return SizeMb.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB"; }
        }

        public override string ToString() { return Label; }
    }

    /// <summary>
    /// Six noise-removal modes. Names and descriptions are deliberately plain-language:
    /// they feed the Mode dropdown and the installer directly.
    /// </summary>
    public static class Models
    {
        public static readonly ModelOption[] All = new ModelOption[]
        {
            new ModelOption("baseline", "Lightest",
                "Barely-there cleanup for quiet rooms.",
                "Gentle cleanup — best for quiet rooms.", 8.3),
            new ModelOption("dpdfnet2", "Light",
                "Everyday cleanup for home and office.",
                "Light cleanup — good for everyday calls.", 9.7),
            new ModelOption("dpdfnet4", "Medium",
                "Stronger cleanup for busier places.",
                "Medium cleanup — cuts more background noise.", 11.1),
            new ModelOption("dpdfnet8", "High",
                "Extra-strong cleanup for noisy places.",
                "High cleanup — best for noisy surroundings.", 13.9),
            new ModelOption("dpdfnet2_48khz_hr", "Studio",
                "Recommended. Full, natural voice for calls and recordings.",
                "Full, natural voice — recommended.", 10.0),
            new ModelOption("dpdfnet8_48khz_hr", "Studio Max",
                "Strongest cleanup with a full, natural voice.",
                "Strongest cleanup with a full, natural voice.", 14.2),
        };

        public static ModelOption Find(string id)
        {
            foreach (ModelOption m in All)
                if (string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase)) return m;
            return null;
        }
    }
}
