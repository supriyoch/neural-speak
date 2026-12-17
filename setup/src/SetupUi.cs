using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using DPDFNetMic;

namespace DPDFNetMic.Setup
{
    /// <summary>Thin rounded progress bar with smooth target animation, using the app palette.</summary>
    public class ProgressBarDark : Control
    {
        public double Value;
        public Color TrackColor = Theme.CardBorder;
        public Color FillColor = Theme.TextPrimary;
        private double _target;
        private double _shown;
        private Timer _timer;

        public ProgressBarDark()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 6;
        }

        public void SetTarget(double target)
        {
            _target = Math.Max(0, Math.Min(100, target));
            if (!IsHandleCreated || IsDisposed)
            {
                _shown = _target;
                Value = _shown;
                Invalidate();
                return;
            }
            if (_timer == null)
            {
                _timer = new Timer();
                _timer.Interval = 15;
                _timer.Tick += delegate
                {
                    double d = _target - _shown;
                    if (Math.Abs(d) < 0.15)
                    {
                        _shown = _target;
                        Value = _shown;
                        _timer.Stop();
                        Invalidate();
                        return;
                    }
                    _shown += d * 0.22;
                    Value = _shown;
                    Invalidate();
                };
            }
            if (!_timer.Enabled) _timer.Start();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (_timer != null) { _timer.Stop(); _timer.Dispose(); _timer = null; }
            base.OnHandleDestroyed(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            using (GraphicsPath track = FlatButton.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2))
            using (SolidBrush tb = new SolidBrush(TrackColor)) g.FillPath(tb, track);
            double v = Math.Max(0, Math.Min(100, Value));
            if (v > 0)
            {
                int w = Math.Max(Height, (int)((Width - 1) * v / 100.0));
                using (GraphicsPath fill = FlatButton.Rounded(new Rectangle(0, 0, w, Height - 1), Height / 2))
                using (SolidBrush fb = new SolidBrush(FillColor)) g.FillPath(fb, fill);
            }
        }
    }

    /// <summary>Small close button for the setup title bar (monochrome palette).</summary>
    public class SetupClose : Control
    {
        public Color GlyphColor = Theme.TextSecondary;
        public Color HoverBack = Color.FromArgb(32, 32, 32);
        public Color PressedBack = Color.FromArgb(46, 46, 46);
        private bool _hover;
        private bool _down;

        public SetupClose()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            Cursor = Cursors.Hand;
            Size = new Size(42, 32);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.WindowBg);
            if (_hover || _down)
            {
                using (GraphicsPath path = FlatButton.Rounded(new Rectangle(4, 2, Width - 8, Height - 4), 6))
                using (SolidBrush b = new SolidBrush(_down ? PressedBack : HoverBack))
                    g.FillPath(b, path);
            }
            Color glyph = Enabled ? ((_hover || _down) ? Color.White : GlyphColor) : Theme.TextDisabled;
            float cx = Width / 2f;
            float cy = Height / 2f;
            using (Pen p = new Pen(glyph, 1.35f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, cx - 4.5f, cy - 4.5f, cx + 4.5f, cy + 4.5f);
                g.DrawLine(p, cx + 4.5f, cy - 4.5f, cx - 4.5f, cy + 4.5f);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool fire = _down && e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location);
            _down = false;
            Invalidate();
            base.OnMouseUp(e);
            if (fire && Enabled)
            {
                EventHandler h = Clicked;
                if (h != null) h(this, EventArgs.Empty);
            }
        }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        public event EventHandler Clicked;
    }

    /// <summary>Rotating loading arc used while setup runs.</summary>
    public class LoadingSpinner : Control
    {
        public Color ArcColor = Theme.TextPrimary;
        public Color TrackColor = Theme.Divider;
        private Timer _timer;
        private float _angle;

        public LoadingSpinner()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(44, 44);
        }

        public void Start()
        {
            if (_timer == null)
            {
                _timer = new Timer();
                _timer.Interval = 28;
                _timer.Tick += delegate
                {
                    _angle = (_angle + 9f) % 360f;
                    Invalidate();
                };
            }
            if (!_timer.Enabled) _timer.Start();
        }

        public void Stop()
        {
            if (_timer != null) _timer.Stop();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (_timer != null) { _timer.Stop(); _timer.Dispose(); _timer = null; }
            base.OnHandleDestroyed(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            float pad = 4f;
            RectangleF r = new RectangleF(pad, pad, Width - pad * 2f, Height - pad * 2f);
            using (Pen track = new Pen(TrackColor, 3.2f))
                g.DrawArc(track, r, 0f, 360f);
            using (Pen arc = new Pen(ArcColor, 3.2f))
            {
                arc.StartCap = LineCap.Round;
                arc.EndCap = LineCap.Round;
                g.DrawArc(arc, r, _angle, 112f);
            }
        }
    }

    /// <summary>Rounded dark card matching the app palette.</summary>
    public class SetupCard : Control
    {
        public int CornerRadius = 14;
        public Color FillColor = Theme.Surface;
        public Color BorderColor = Theme.CardBorder;

        public SetupCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.WindowBg);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = FlatButton.Rounded(r, CornerRadius))
            {
                using (SolidBrush b = new SolidBrush(FillColor)) g.FillPath(b, path);
                using (Pen p = new Pen(BorderColor, 1f)) g.DrawPath(p, path);
            }
        }
    }

    /// <summary>Content panel whose drawn contents fade in from transparent to opaque.</summary>
    public class FadeInPanel : Control
    {
        public Action<Graphics, float, Rectangle> Render;
        public float Alpha;
        private Timer _timer;
        private DateTime _start;
        private int _durationMs;
        public event EventHandler FadeCompleted;

        public FadeInPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            Alpha = 0f;
        }

        public void StartFadeIn(int durationMs)
        {
            _durationMs = Math.Max(80, durationMs);
            _start = DateTime.UtcNow;
            if (!IsHandleCreated || IsDisposed)
            {
                Alpha = 1f;
                EventHandler done0 = FadeCompleted;
                if (done0 != null) done0(this, EventArgs.Empty);
                Invalidate();
                return;
            }
            if (_timer == null)
            {
                _timer = new Timer();
                _timer.Interval = 15;
                _timer.Tick += delegate
                {
                    double t = (DateTime.UtcNow - _start).TotalMilliseconds / _durationMs;
                    if (t >= 1.0)
                    {
                        Alpha = 1f;
                        _timer.Stop();
                        Invalidate();
                        EventHandler done = FadeCompleted;
                        if (done != null) done(this, EventArgs.Empty);
                        return;
                    }
                    double eased = 1.0 - Math.Pow(1.0 - t, 2.2);
                    Alpha = (float)eased;
                    Invalidate();
                };
            }
            _timer.Start();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (_timer != null) { _timer.Stop(); _timer.Dispose(); _timer = null; }
            base.OnHandleDestroyed(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Surface);
            if (Render != null) Render(g, Math.Max(0f, Math.Min(1f, Alpha)), ClientRectangle);
        }
    }
}
