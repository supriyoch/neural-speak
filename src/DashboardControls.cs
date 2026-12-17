using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace DPDFNetMic
{
    public class NavButton : Control
    {
        public IconKind Icon = IconKind.Sliders;
        private bool _selected;
        private bool _hover;
        private float _bg;
        private Timer _anim;

        public bool Selected
        {
            get { return _selected; }
            set
            {
                if (_selected == value) return;
                _selected = value;
                StartAnim();
            }
        }

        public NavButton(string text, IconKind icon)
        {
            Text = text;
            Icon = icon;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.WindowBg;
            Font = new Font("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
            Cursor = Cursors.Hand;
            Height = 40;
            TabStop = true;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _bg = _selected ? 1f : 0f;
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (_anim != null) { _anim.Stop(); _anim.Dispose(); _anim = null; }
            base.OnHandleDestroyed(e);
        }

        private float Target { get { return _selected ? 1f : (_hover ? 0.38f : 0f); } }

        private void StartAnim()
        {
            if (!IsHandleCreated || IsDisposed) { _bg = Target; Invalidate(); return; }
            if (_anim == null)
            {
                _anim = new Timer();
                _anim.Interval = 15;
                _anim.Tick += delegate
                {
                    float target = Target;
                    float d = target - _bg;
                    if (Math.Abs(d) < 0.01f) { _bg = target; _anim.Stop(); Invalidate(); return; }
                    _bg += d * 0.28f;
                    Invalidate();
                };
            }
            if (!_anim.Enabled) _anim.Start();
        }

        private static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.WindowBg);
            Color bg = Mix(Theme.WindowBg, Theme.Selected, _bg);
            if (_bg > 0.01f)
            {
                using (GraphicsPath path = IconPainter.RoundedF(new RectangleF(0, 0, Width - 1, Height - 1), 8f))
                using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, path);
            }
            float hi = Math.Max(_selected ? 1f : 0f, _bg);
            Color tc = Mix(Color.FromArgb(168, 168, 168), Theme.TextPrimary, hi);
            Color ic = Mix(Theme.IconMuted, Theme.TextPrimary, hi);
            IconPainter.Draw(g, Icon, new Rectangle(12, (Height - 18) / 2, 18, 18), ic);
            using (Font f = new Font("Segoe UI", 9.75f, Selected ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point))
            {
                TextRenderer.DrawText(g, Text, f, new Rectangle(42, 0, Width - 50, Height), tc,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; StartAnim(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; StartAnim(); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Focus(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { OnClick(EventArgs.Empty); e.Handled = true; }
        }
    }

    /// <summary>Screenshot-style toggle: light thumb on a dark/medium-gray rounded track.</summary>
    public class PaletteToggle : Control
    {
        public event EventHandler CheckedChanged;
        private bool _checked;
        private bool _hover;
        private float _thumb;
        private Timer _anim;

        public PaletteToggle()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Size = new Size(42, 22);
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                StartAnim();
                EventHandler h = CheckedChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        private void StartAnim()
        {
            if (!IsHandleCreated || IsDisposed) { _thumb = _checked ? 1f : 0f; Invalidate(); return; }
            if (_anim == null)
            {
                _anim = new Timer();
                _anim.Interval = 15;
                _anim.Tick += delegate
                {
                    float target = _checked ? 1f : 0f;
                    float d = target - _thumb;
                    if (Math.Abs(d) < 0.01f) { _thumb = target; _anim.Stop(); Invalidate(); return; }
                    _thumb += d * 0.32f;
                    Invalidate();
                };
            }
            if (!_anim.Enabled) _anim.Start();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _thumb = _checked ? 1f : 0f;
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (_anim != null) { _anim.Stop(); _anim.Dispose(); _anim = null; }
            base.OnHandleDestroyed(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            Color track;
            if (!Enabled) track = Color.FromArgb(38, 38, 38);
            else if (_checked) track = _hover ? Color.FromArgb(132, 132, 132) : Theme.ToggleOn;
            else track = _hover ? Color.FromArgb(76, 76, 76) : Theme.ToggleOff;
            using (GraphicsPath path = IconPainter.RoundedF(new RectangleF(0, 1, Width - 1, Height - 2), (Height - 2) / 2f))
            using (SolidBrush b = new SolidBrush(track)) g.FillPath(b, path);
            Color thumb = Enabled ? Theme.ToggleThumb : Color.FromArgb(105, 105, 105);
            float kd = Height - 8f;
            float kx = 4f + _thumb * (Width - kd - 8f);
            using (SolidBrush tb = new SolidBrush(thumb)) g.FillEllipse(tb, kx, 4f, kd, kd);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location)) Checked = !Checked;
        }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space) { Checked = !Checked; e.Handled = true; }
        }
    }

    public class CardBox : Control
    {
        public CardBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Surface;
            g.Clear(parentBg);
            using (GraphicsPath path = IconPainter.RoundedF(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 10f))
            {
                using (SolidBrush b = new SolidBrush(Theme.Surface)) g.FillPath(b, path);
                using (Pen p = new Pen(Theme.CardBorder, 1f)) g.DrawPath(p, path);
            }
        }
    }

    /// <summary>One row of a card: icon, bold label, muted description and an optional right-hand control.</summary>
    public class SettingRow : Control
    {
        public IconKind Icon = IconKind.Sliders;
        public string Title = "";
        public string Subtitle = "";
        public bool ShowDivider = true;
        public Control RightControl;
        public Color? TitleColor;
        public Color? SubtitleColor;
        private readonly ToolTip _tip = new ToolTip();

        public SettingRow(IconKind icon, string title, string subtitle)
        {
            Icon = icon;
            Title = title;
            Subtitle = subtitle ?? "";
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            Height = 58;
        }

        public void SetRight(Control c)
        {
            RightControl = c;
            Controls.Add(c);
            LayoutContent();
            Invalidate();
        }

        public void SetTip(string text)
        {
            _tip.SetToolTip(this, text);
            if (RightControl != null) _tip.SetToolTip(RightControl, text);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutContent();
        }

        public void LayoutContent()
        {
            if (RightControl != null)
            {
                int x = Width - 16 - RightControl.Width;
                int y = (Height - RightControl.Height) / 2;
                RightControl.Location = new Point(Math.Max(40, x), Math.Max(0, y));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            Color ic = IconColor();
            IconPainter.Draw(g, Icon, new Rectangle(18, (Height - 18) / 2, 18, 18), ic);
            int textX = 46;
            int rightEdge = RightControl != null ? RightControl.Left - 14 : Width - 16;
            int textW = Math.Max(20, rightEdge - textX);
            using (Font tf = new Font("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point))
            using (Font sf = new Font("Segoe UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point))
            {
                if (string.IsNullOrEmpty(Subtitle))
                {
                    TextRenderer.DrawText(g, Title, tf, new Rectangle(textX, 0, textW, Height), TitleColor ?? Theme.TextPrimary,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
                else
                {
                    TextRenderer.DrawText(g, Title, tf, new Rectangle(textX, 8, textW, 20), TitleColor ?? Theme.TextPrimary,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(g, Subtitle, sf, new Rectangle(textX, 28, textW, 18), SubtitleColor ?? Theme.TextSecondary,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }
            if (ShowDivider)
            {
                using (Pen p = new Pen(Theme.Divider, 1f))
                    g.DrawLine(p, 10, Height - 1, Width - 10, Height - 1);
            }
        }

        private Color IconColor()
        {
            if (TitleColor.HasValue) return TitleColor.Value;
            return Theme.Icon;
        }
    }

    /// <summary>Rounded pill badge used to spotlight the exact microphone name apps should select.</summary>
    public class PillLabel : Control
    {
        public IconKind Icon = IconKind.Cable;

        public PillLabel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            Size = new Size(196, 34);
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = IconPainter.RoundedF(r, 8f))
            {
                using (SolidBrush b = new SolidBrush(Theme.SurfaceRaised)) g.FillPath(b, path);
                using (Pen p = new Pen(Theme.ButtonBorder, 1f)) g.DrawPath(p, path);
            }
            using (Font f = new Font("Segoe UI", 9.25f, FontStyle.Bold, GraphicsUnit.Point))
            {
                string label = Text ?? "";
                int tw = TextRenderer.MeasureText(g, label, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width;
                int iconW = 14;
                int gap = 7;
                int contentW = iconW + gap + tw;
                int startX = Math.Max(10, (Width - contentW) / 2);
                IconPainter.Draw(g, Icon, new Rectangle(startX, (Height - iconW) / 2, iconW, iconW), Theme.TextSecondary);
                TextRenderer.DrawText(g, label, f,
                    new Rectangle(startX + iconW + gap, 0, Math.Max(10, Width - startX - iconW - gap - 8), Height),
                    Theme.TextPrimary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }
    }

    public class StatusCard : Control
    {
        public event EventHandler ToggleRequested;
        private readonly FlatButton _btn;
        private IconKind _icon = IconKind.Power;
        private Color _accent = Theme.TextMuted;
        private string _title = "Off";
        private string _subtitle = "";

        public StatusCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            Height = 92;
            _btn = new FlatButton();
            _btn.Text = "Enable";
            _btn.Font = new Font("Segoe UI", 9f, FontStyle.Bold, GraphicsUnit.Point);
            _btn.BaseColor = Theme.ButtonBg;
            _btn.HoverColor = Theme.ButtonHover;
            _btn.PressedColor = Theme.ButtonPressed;
            _btn.DisabledColor = Theme.ButtonDisabled;
            _btn.DisabledForeColor = Theme.TextDisabled;
            _btn.ForeColor = Theme.TextPrimary;
            _btn.BorderColor = Theme.ButtonBorder;
            _btn.CornerRadius = 8;
            _btn.Icon = IconKind.Power;
            _btn.IconSize = 13;
            _btn.Size = new Size(102, 34);
            _btn.Click += delegate
            {
                EventHandler h = ToggleRequested;
                if (h != null) h(this, EventArgs.Empty);
            };
            Controls.Add(_btn);
        }

        public void UpdateState(string title, string subtitle, IconKind icon, Color accent, string buttonText, bool buttonEnabled)
        {
            _title = title ?? "";
            _subtitle = subtitle ?? "";
            _icon = icon;
            _accent = accent;
            _btn.Text = buttonText ?? "";
            _btn.Enabled = buttonEnabled;
            LayoutContent();
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutContent();
        }

        private void LayoutContent()
        {
            if (_btn == null) return;
            _btn.Location = new Point(Math.Max(0, Width - 18 - _btn.Width), (Height - _btn.Height) / 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            using (GraphicsPath path = IconPainter.RoundedF(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 10f))
            {
                using (SolidBrush b = new SolidBrush(Theme.Surface)) g.FillPath(b, path);
                using (Pen p = new Pen(Theme.CardBorder, 1f)) g.DrawPath(p, path);
            }
            int textX = 46;
            int rightEdge = _btn != null ? _btn.Left - 14 : Width - 16;
            int textW = Math.Max(20, rightEdge - textX);
            IconPainter.Draw(g, _icon, new Rectangle(18, 19, 18, 18), _accent);
            using (Font tf = new Font("Segoe UI", 10.5f, FontStyle.Bold, GraphicsUnit.Point))
            using (Font sf = new Font("Segoe UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point))
            {
                TextRenderer.DrawText(g, _title, tf, new Rectangle(textX, 16, textW, 24), Theme.TextPrimary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, _subtitle, sf, new Rectangle(textX, 40, textW, 34), Theme.TextSecondary,
                    TextFormatFlags.Top | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
            }
        }
    }

    /// <summary>Large circular knob tile (used for Bass, Treble, Pitch and Mic boost).</summary>
    public class ToneKnob : Control
    {
        public event EventHandler ValueChanged;
        public string Title = "";
        public string Subtitle = "";
        public IconKind Icon = IconKind.None;
        public double Min = -6.38;
        public double Max = 6.38;
        public double Step = 1.0;
        public bool BoostFormat = false;

        private double _value;
        private double _shown;
        private double _dragValue;
        private int _dragY;
        private bool _dragging;
        private bool _hover;
        private Timer _anim;

        public ToneKnob(string title, string subtitle, IconKind icon, double min, double max, bool boostFormat)
        {
            Title = title;
            Subtitle = subtitle;
            Icon = icon;
            Min = min; Max = max; Step = 1.0; BoostFormat = boostFormat;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.Surface;
            Size = new Size(190, 184);
            TabStop = true;
            Cursor = Cursors.SizeNS;
        }

        public double Value
        {
            get { return _value; }
            set
            {
                double v = Math.Max(Min, Math.Min(Max, value));
                if (Step > 0) v = Math.Round(v / Step) * Step;
                if (v == 0.0) v = 0.0;
                if (Math.Abs(v - _value) < 1e-9) return;
                _value = v;
                StartAnim();
                EventHandler h = ValueChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        private void StartAnim()
        {
            if (!IsHandleCreated || IsDisposed) { _shown = _value; Invalidate(); return; }
            if (_anim == null)
            {
                _anim = new Timer();
                _anim.Interval = 15;
                _anim.Tick += delegate
                {
                    double d = _value - _shown;
                    if (Math.Abs(d) < 0.002) { _shown = _value; _anim.Stop(); Invalidate(); return; }
                    _shown += d * 0.3;
                    Invalidate();
                };
            }
            if (!_anim.Enabled) _anim.Start();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _shown = _value;
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (_anim != null) { _anim.Stop(); _anim.Dispose(); _anim = null; }
            base.OnHandleDestroyed(e);
        }

        public string ValueText
        {
            get
            {
                if (BoostFormat)
                    return _value <= 0.05 ? "Off" : "+" + _value.ToString("0.#", CultureInfo.InvariantCulture);
                if (Math.Abs(_value) < 0.05) return "0";
                return (_value > 0 ? "+" : "-") + Math.Abs(_value).ToString("0.#", CultureInfo.InvariantCulture);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            bool on = Enabled;
            Color titleColor = on ? Theme.TextPrimary : Theme.TextMuted;
            Color muted = on ? Theme.TextSecondary : Theme.TextDisabled;
            float cx = Width / 2f;
            float cy = 100f;
            float ringR = 40f;
            RectangleF ring = new RectangleF(cx - ringR, cy - ringR, ringR * 2f, ringR * 2f);
            float frac = (float)((_shown - Min) / Math.Max(0.0001, Max - Min));

            using (Font tf = new Font("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point))
            {
                int tw = TextRenderer.MeasureText(Title, tf).Width;
                int iconW = Icon != IconKind.None ? 20 : 0;
                int startX = (int)(cx - (tw + iconW) / 2f);
                if (Icon != IconKind.None)
                    IconPainter.Draw(g, Icon, new Rectangle(startX, 10, 15, 15), on ? Theme.Icon : Theme.TextDisabled);
                TextRenderer.DrawText(g, Title, tf, new Rectangle(startX + iconW, 6, tw + 8, 22), titleColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            }
            using (Font sf = new Font("Segoe UI", 8f, FontStyle.Regular, GraphicsUnit.Point))
            {
                TextRenderer.DrawText(g, Subtitle, sf, new Rectangle(4, 28, Width - 8, 16), muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            using (Pen track = new Pen(on ? Color.FromArgb(62, 62, 62) : Color.FromArgb(38, 38, 38), 5f))
            {
                track.StartCap = LineCap.Round; track.EndCap = LineCap.Round;
                g.DrawArc(track, ring, 135f, 270f);
            }
            float zeroFrac = (float)((0.0 - Min) / Math.Max(0.0001, Max - Min));
            zeroFrac = Math.Max(0f, Math.Min(1f, zeroFrac));
            if (frac > zeroFrac + 0.002f)
            {
                using (Pen fill = new Pen(on ? Theme.TextPrimary : Color.FromArgb(70, 70, 70), 5f))
                {
                    fill.StartCap = LineCap.Round; fill.EndCap = LineCap.Round;
                    g.DrawArc(fill, ring, 135f + 270f * zeroFrac, 270f * (frac - zeroFrac));
                }
            }
            else if (frac < zeroFrac - 0.002f)
            {
                using (Pen fill = new Pen(on ? Theme.TextPrimary : Color.FromArgb(70, 70, 70), 5f))
                {
                    fill.StartCap = LineCap.Round; fill.EndCap = LineCap.Round;
                    g.DrawArc(fill, ring, 135f + 270f * frac, 270f * (zeroFrac - frac));
                }
            }

            float bodyR = 27f;
            RectangleF body = new RectangleF(cx - bodyR, cy - bodyR, bodyR * 2f, bodyR * 2f);
            using (SolidBrush b = new SolidBrush(on ? Color.FromArgb(30, 30, 30) : Color.FromArgb(24, 24, 24)))
                g.FillEllipse(b, body);
            using (Pen bp = new Pen(on ? (_hover || _dragging ? Color.FromArgb(92, 92, 92) : Color.FromArgb(66, 66, 66)) : Color.FromArgb(42, 42, 42), 1.4f))
                g.DrawEllipse(bp, body);

            double angle = (135.0 + 270.0 * frac) * Math.PI / 180.0;
            float dx = (float)Math.Cos(angle);
            float dy = (float)Math.Sin(angle);
            using (Pen ptr = new Pen(on ? Theme.TextPrimary : Color.FromArgb(95, 95, 95), 2.3f))
            {
                ptr.StartCap = LineCap.Round; ptr.EndCap = LineCap.Round;
                g.DrawLine(ptr, cx + dx * 7f, cy + dy * 7f, cx + dx * 20f, cy + dy * 20f);
            }
            if (Focused && on)
            {
                using (Pen fp = new Pen(Color.FromArgb(110, 244, 244, 244), 1.3f))
                    g.DrawEllipse(fp, cx - ringR - 4f, cy - ringR - 4f, (ringR + 4f) * 2f, (ringR + 4f) * 2f);
            }

            using (Font vf = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point))
            {
                string val = ValueText;
                Color vc = !on ? Theme.TextDisabled : (Math.Abs(_value) > 2.0 || (BoostFormat && _value > 0)) ? Theme.TextPrimary : Theme.TextSecondary;
                TextRenderer.DrawText(g, val, vf, new Rectangle(0, Height - 34, Width, 24), vc,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        private void ChangeBy(double delta)
        {
            if (!Enabled) return;
            Value = _value + delta;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled) return;
            Focus();
            _dragging = true;
            _dragValue = _value;
            _dragY = e.Y;
            Capture = true;
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging) return;
            double span = 140.0;
            double delta = (_dragY - e.Y) * (Max - Min) / span;
            Value = _dragValue + Math.Round(delta / Step) * Step;
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && _dragging)
            {
                _dragging = false;
                Capture = false;
                Invalidate();
            }
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left && Enabled) Value = 0.0;
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!Enabled) return;
            int steps = Math.Max(1, Math.Abs(e.Delta) / 120);
            ChangeBy(Math.Sign(e.Delta) * Step * steps);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled) return;
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Right) { ChangeBy(Step); e.Handled = true; }
            else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Left) { ChangeBy(-Step); e.Handled = true; }
            else if (e.KeyCode == Keys.Home) { Value = Min < 0 ? 0 : Min; e.Handled = true; }
            else if (e.KeyCode == Keys.End) { Value = Max; e.Handled = true; }
        }
        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.SizeNS : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    }
}
