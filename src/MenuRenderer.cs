using System.Drawing;
using System.Windows.Forms;

namespace DPDFNetMic
{
    public class DarkMenuColorTable : ProfessionalColorTable
    {
        private static readonly Color Bg = Color.FromArgb(22, 22, 22);
        private static readonly Color Hover = Color.FromArgb(46, 46, 46);
        private static readonly Color Border = Color.FromArgb(54, 54, 54);

        public override Color ToolStripDropDownBackground { get { return Bg; } }
        public override Color MenuBorder { get { return Border; } }
        public override Color MenuItemBorder { get { return Hover; } }
        public override Color MenuItemSelected { get { return Hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Hover; } }
        public override Color MenuItemPressedGradientBegin { get { return Hover; } }
        public override Color MenuItemPressedGradientEnd { get { return Hover; } }
        public override Color ImageMarginGradientBegin { get { return Bg; } }
        public override Color ImageMarginGradientMiddle { get { return Bg; } }
        public override Color ImageMarginGradientEnd { get { return Bg; } }
        public override Color SeparatorDark { get { return Border; } }
        public override Color SeparatorLight { get { return Border; } }
    }
}
