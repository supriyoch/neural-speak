using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace DPDFNetMic
{
    public class LevelMeter : Control
    {
        private const int BarCount = 40;
        private readonly double[] _values = new double[BarCount];
        private int _head;
        private double _current;
        private double _target;
        private readonly Timer _timer;

        public bool Active;
        public Color BarColor = Color.FromArgb(232, 232, 232);
        public Color HotColor = Color.FromArgb(255, 255, 255);
        public Color IdleColor = Color.FromArgb(62, 62, 62);

        public LevelMeter()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 42;
            _timer = new Timer();
            _timer.Interval = 33;
            _timer.Tick += OnTick;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (Visible) _timer.Start();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            _timer.Stop();
            base.OnHandleDestroyed(e);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!IsHandleCreated) return;
            if (Visible) _timer.Start(); else _timer.Stop();
        }

        public void PushRms(double rms)
        {
            double db = 20.0 * Math.Log10(Math.Max(rms, 1e-6));
            double norm = (db + 55.0) / 43.0; // -55 dBFS .. -12 dBFS -> 0..1 (louder clips at full)
            _target = Math.Max(0.0, Math.Min(1.0, norm));
        }

        public void Reset()
        {
            _target = 0;
            _current = 0;
            _head = 0;
            Array.Clear(_values, 0, _values.Length);
            Invalidate();
        }

        private void OnTick(object sender, EventArgs e)
        {
            double incoming = Active ? _target : 0.0;
            double rate = incoming > _current ? 0.55 : 0.16;
            _current += (incoming - _current) * rate;
            if (_current < 0.004) _current = 0;
            _head = (_head + 1) % BarCount;
            _values[_head] = _current;
            _target *= 0.86;
            bool any = _current > 0.001 || Active;
            if (!any)
            {
                for (int i = 0; i < _values.Length; i++)
                {
                    if (_values[i] > 0.001) { any = true; break; }
                }
            }
            if (any) Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(18, 20, 26));

            // Recessed strip so the meter reads as a control even while silent.
            using (GraphicsPath bgPath = RoundedF(new RectangleF(0f, 0f, Width - 1f, Height - 1f), 8f))
            {
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(16, 16, 16))) g.FillPath(bg, bgPath);
                using (Pen border = new Pen(Color.FromArgb(44, 44, 44), 1f)) g.DrawPath(border, bgPath);
            }

            int pad = 12;
            int innerW = Width - 2 * pad;
            if (innerW <= 0) return;
            int gap = 3;
            float barW = (innerW - gap * (BarCount - 1)) / (float)BarCount;
            float mid = Height / 2f;
            float maxH = Height - 14f;
            for (int i = 0; i < BarCount; i++)
            {
                int idx = (_head + 1 + i) % BarCount;
                double v = _values[idx];
                float h = Math.Max(2.5f, (float)(v * maxH));
                RectangleF r = new RectangleF(pad + i * (barW + gap), mid - h / 2f, barW, h);
                Color c = v < 0.01 ? IdleColor : (v > 0.72 ? HotColor : BarColor);
                using (GraphicsPath path = RoundedF(r, Math.Min(barW / 2f, 3f)))
                using (SolidBrush b = new SolidBrush(c))
                {
                    g.FillPath(b, path);
                }
            }
        }

        private static GraphicsPath RoundedF(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            if (d <= 0.5f)
            {
                p.AddRectangle(r);
                return p;
            }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
