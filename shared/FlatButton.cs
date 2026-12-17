using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DPDFNetMic
{
    public class FlatButton : Button
    {
        public Color BaseColor = Color.FromArgb(59, 130, 246);
        public Color HoverColor = Color.FromArgb(37, 99, 235);
        public Color PressedColor = Color.FromArgb(29, 78, 216);
        public Color DisabledColor = Color.FromArgb(31, 42, 61);
        public Color DisabledForeColor = Color.FromArgb(100, 116, 139);
        public Color BorderColor = Color.Transparent;
        public int CornerRadius = 8;
        public IconKind Icon = IconKind.None;
        public int IconSize = 14;

        private bool _hover;
        private bool _down;

        public FlatButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point);
            UseMnemonic = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : SystemColors.Window);
            Color fill;
            if (!Enabled) fill = DisabledColor;
            else if (_down) fill = PressedColor;
            else if (_hover) fill = HoverColor;
            else fill = BaseColor;

            using (GraphicsPath path = Rounded(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius))
            {
                using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
                if (BorderColor.A > 0)
                {
                    using (Pen pen = new Pen(BorderColor, 1f)) g.DrawPath(pen, path);
                }
            }
            Color fore = Enabled ? ForeColor : DisabledForeColor;
            if (Icon != IconKind.None)
            {
                int tw = TextRenderer.MeasureText(Text, Font).Width;
                int gap = 6;
                int total = IconSize + gap + tw;
                int startX = Math.Max(4, (Width - total) / 2);
                IconPainter.Draw(g, Icon, new Rectangle(startX, (Height - IconSize) / 2, IconSize, IconSize), fore);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(startX + IconSize + gap, 0, Width - (startX + IconSize + gap) - 2, Height), fore,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            }
            else
            {
                TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), fore,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        internal static GraphicsPath Rounded(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
