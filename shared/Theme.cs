using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace DPDFNetMic
{
    /// <summary>Colour palette sampled from the reference dashboard screenshot.</summary>
    public static class Theme
    {
        public static readonly Color WindowBg = Color.FromArgb(8, 8, 8);
        public static readonly Color Surface = Color.FromArgb(22, 22, 22);
        public static readonly Color SurfaceRaised = Color.FromArgb(28, 28, 28);
        public static readonly Color Selected = Color.FromArgb(46, 46, 46);
        public static readonly Color CardBorder = Color.FromArgb(42, 42, 42);
        public static readonly Color Divider = Color.FromArgb(38, 38, 38);
        public static readonly Color TextPrimary = Color.FromArgb(244, 244, 244);
        public static readonly Color TextSecondary = Color.FromArgb(168, 168, 168);
        public static readonly Color TextMuted = Color.FromArgb(124, 124, 124);
        public static readonly Color TextDisabled = Color.FromArgb(82, 82, 82);
        public static readonly Color Icon = Color.FromArgb(204, 204, 204);
        public static readonly Color IconMuted = Color.FromArgb(138, 138, 138);
        public static readonly Color Green = Color.FromArgb(132, 197, 152);
        public static readonly Color Amber = Color.FromArgb(245, 179, 66);
        public static readonly Color Red = Color.FromArgb(248, 113, 113);
        public static readonly Color ButtonBg = Color.FromArgb(36, 36, 36);
        public static readonly Color ButtonHover = Color.FromArgb(48, 48, 48);
        public static readonly Color ButtonPressed = Color.FromArgb(30, 30, 30);
        public static readonly Color ButtonDisabled = Color.FromArgb(26, 26, 26);
        public static readonly Color ButtonBorder = Color.FromArgb(52, 52, 52);
        public static readonly Color ToggleOff = Color.FromArgb(58, 58, 58);
        public static readonly Color ToggleOn = Color.FromArgb(112, 112, 112);
        public static readonly Color ToggleThumb = Color.FromArgb(244, 244, 244);
        public static readonly Color PopupBg = Color.FromArgb(30, 30, 30);
        public static readonly Color PopupBorder = Color.FromArgb(54, 54, 54);
        public static readonly Color PopupHover = Color.FromArgb(48, 48, 48);
    }

    public enum IconKind
    {
        None, Sliders, Wave, Speaker, Equalizer, Mic, Cable, Power, Headphones,
        Activity, Gauge, FileText, Lightbulb, Bass, Treble, Pitch, Check, Alert
    }

    /// <summary>Small vector icons drawn with GDI+ (no image assets required).</summary>
    public static class IconPainter
    {
        public static void Draw(Graphics g, IconKind kind, Rectangle rect, Color color)
        {
            if (kind == IconKind.None) return;
            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Math.Min(rect.Width, rect.Height) / 24f;
            g.TranslateTransform(rect.X, rect.Y);
            g.ScaleTransform(s, s);
            using (Pen p = new Pen(color, 1.7f))
            using (SolidBrush br = new SolidBrush(color))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                switch (kind)
                {
                    case IconKind.Sliders:
                        g.DrawLine(p, 3, 6, 21, 6); g.DrawLine(p, 3, 12, 21, 12); g.DrawLine(p, 3, 18, 21, 18);
                        g.FillEllipse(br, 7, 3.5f, 5, 5); g.FillEllipse(br, 14, 9.5f, 5, 5); g.FillEllipse(br, 9, 15.5f, 5, 5);
                        break;
                    case IconKind.Wave:
                        DrawPolyline(g, p, new PointF[] {
                            new PointF(2,12), new PointF(4,9), new PointF(6,14), new PointF(8,7), new PointF(10,16),
                            new PointF(12,5), new PointF(14,17), new PointF(16,8), new PointF(18,15), new PointF(20,10), new PointF(22,12) });
                        break;
                    case IconKind.Speaker:
                        g.DrawPolygon(p, new PointF[] { new PointF(3,9), new PointF(7,9), new PointF(12,5), new PointF(12,19), new PointF(7,15), new PointF(3,15) });
                        g.DrawArc(p, 12, 8, 7, 8, -55, 110);
                        g.DrawArc(p, 12, 4.5f, 12, 15, -50, 100);
                        break;
                    case IconKind.Equalizer:
                        g.DrawLine(p, 4, 19, 4, 11);
                        g.DrawLine(p, 9, 19, 9, 5);
                        g.DrawLine(p, 14, 19, 14, 9);
                        g.DrawLine(p, 19, 19, 19, 4);
                        g.DrawLine(p, 2.5f, 20, 20.5f, 20);
                        break;
                    case IconKind.Mic:
                        using (GraphicsPath cap = RoundedF(new RectangleF(8, 2, 8, 13), 4f)) g.DrawPath(p, cap);
                        g.DrawArc(p, 4, 8, 16, 12, 0, 180);
                        g.DrawLine(p, 12, 17, 12, 21);
                        g.DrawLine(p, 8, 21, 16, 21);
                        break;
                    case IconKind.Cable:
                        using (GraphicsPath plug = RoundedF(new RectangleF(7, 2, 10, 12), 3f)) g.DrawPath(p, plug);
                        g.DrawLine(p, 12, 14, 12, 21);
                        g.DrawLine(p, 8, 21, 16, 21);
                        g.DrawLine(p, 10, 6, 14, 6); g.DrawLine(p, 10, 9, 14, 9);
                        break;
                    case IconKind.Power:
                        g.DrawArc(p, 4, 5, 16, 16, -55, 290);
                        g.DrawLine(p, 12, 3, 12, 11);
                        break;
                    case IconKind.Headphones:
                        g.DrawArc(p, 4, 4, 16, 16, 180, 180);
                        using (GraphicsPath e1 = RoundedF(new RectangleF(3.5f, 13, 4, 8), 2f)) g.DrawPath(p, e1);
                        using (GraphicsPath e2 = RoundedF(new RectangleF(16.5f, 13, 4, 8), 2f)) g.DrawPath(p, e2);
                        break;
                    case IconKind.Activity:
                        DrawPolyline(g, p, new PointF[] {
                            new PointF(2,13), new PointF(6,13), new PointF(8,8), new PointF(11,18), new PointF(14,5), new PointF(17,13), new PointF(22,13) });
                        break;
                    case IconKind.Gauge:
                        g.DrawArc(p, 4, 6, 16, 16, 180, 180);
                        g.DrawLine(p, 12, 14, 17, 9);
                        g.FillEllipse(br, 10.5f, 12.5f, 3, 3);
                        break;
                    case IconKind.FileText:
                        using (GraphicsPath doc = RoundedF(new RectangleF(6, 3, 12, 18), 2f)) g.DrawPath(p, doc);
                        g.DrawLine(p, 9, 8, 15, 8); g.DrawLine(p, 9, 12, 15, 12); g.DrawLine(p, 9, 16, 13, 16);
                        break;
                    case IconKind.Lightbulb:
                        g.DrawEllipse(p, 6, 3, 12, 12);
                        g.DrawLine(p, 9, 17, 15, 17);
                        g.DrawLine(p, 10, 20, 14, 20);
                        g.DrawLine(p, 12, 12, 12, 16);
                        break;
                    case IconKind.Bass:
                        using (Pen thick = new Pen(color, 2.3f))
                        {
                            thick.StartCap = LineCap.Round; thick.EndCap = LineCap.Round;
                            DrawPolyline(g, thick, new PointF[] { new PointF(2,12), new PointF(6,7), new PointF(10,17), new PointF(14,7), new PointF(18,17), new PointF(22,12) });
                        }
                        break;
                    case IconKind.Treble:
                        DrawPolyline(g, p, new PointF[] {
                            new PointF(2,12), new PointF(4,7), new PointF(6,17), new PointF(8,7), new PointF(10,17), new PointF(12,7),
                            new PointF(14,17), new PointF(16,7), new PointF(18,17), new PointF(20,7), new PointF(22,12) });
                        break;
                    case IconKind.Pitch:
                        g.DrawLine(p, 8, 20, 8, 4); g.DrawLines(p, new PointF[] { new PointF(4.5f, 8), new PointF(8, 4), new PointF(11.5f, 8) });
                        g.DrawLine(p, 16, 4, 16, 20); g.DrawLines(p, new PointF[] { new PointF(12.5f, 16), new PointF(16, 20), new PointF(19.5f, 16) });
                        break;
                    case IconKind.Check:
                        g.DrawLines(p, new PointF[] { new PointF(4, 12), new PointF(10, 18), new PointF(20, 6) });
                        break;
                    case IconKind.Alert:
                        g.DrawPolygon(p, new PointF[] { new PointF(12, 3.5f), new PointF(21.5f, 20), new PointF(2.5f, 20) });
                        g.DrawLine(p, 12, 9, 12, 14);
                        g.DrawLine(p, 12, 17.2f, 12, 17.3f);
                        break;
                }
            }
            g.Restore(st);
        }

        private static void DrawPolyline(Graphics g, Pen p, PointF[] pts)
        {
            g.DrawLines(p, pts);
        }

        internal static GraphicsPath RoundedF(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
