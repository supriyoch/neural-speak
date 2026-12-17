using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DPDFNetMic
{
    public enum WindowButtonKind { Minimize, Maximize, Close }

    /// <summary>One of the custom title-bar buttons (minimize / maximize-restore / close).</summary>
    public class WindowButton : Control
    {
        public WindowButtonKind Kind;
        public bool IsRestoreGlyph;
        public event EventHandler Clicked;

        public Color GlyphColor = Color.FromArgb(214, 214, 214);
        public Color HoverBack = Color.FromArgb(32, 32, 32);
        public Color PressedBack = Color.FromArgb(46, 46, 46);
        public Color CloseHoverBack = Color.FromArgb(196, 43, 28);
        public Color ClosePressedBack = Color.FromArgb(164, 34, 22);

        private bool _hover;
        private bool _down;

        public WindowButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            Cursor = Cursors.Hand;
            Size = new Size(46, 32);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(18, 20, 26));

            if (_hover || _down)
            {
                Color back;
                if (Kind == WindowButtonKind.Close)
                    back = _down ? ClosePressedBack : CloseHoverBack;
                else
                    back = _down ? PressedBack : HoverBack;
                using (GraphicsPath path = FlatButton.Rounded(new Rectangle(4, 2, Width - 8, Height - 4), 6))
                using (SolidBrush b = new SolidBrush(back))
                {
                    g.FillPath(b, path);
                }
            }

            Color glyph = (Kind == WindowButtonKind.Close && (_hover || _down))
                ? Color.White
                : GlyphColor;
            float cx = Width / 2f;
            float cy = Height / 2f;
            using (Pen p = new Pen(glyph, 1.35f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                if (Kind == WindowButtonKind.Minimize)
                {
                    g.DrawLine(p, cx - 5f, cy, cx + 5f, cy);
                }
                else if (Kind == WindowButtonKind.Close)
                {
                    g.DrawLine(p, cx - 4.5f, cy - 4.5f, cx + 4.5f, cy + 4.5f);
                    g.DrawLine(p, cx + 4.5f, cy - 4.5f, cx - 4.5f, cy + 4.5f);
                }
                else if (!IsRestoreGlyph)
                {
                    g.DrawRectangle(p, cx - 4.5f, cy - 4.5f, 9f, 9f);
                }
                else
                {
                    // two overlapping squares = restore
                    g.DrawRectangle(p, cx - 5f, cy - 3.5f, 8f, 8f);
                    g.DrawLines(p, new PointF[]
                    {
                        new PointF(cx - 2.5f, cy - 5.5f),
                        new PointF(cx + 4.5f, cy - 5.5f),
                        new PointF(cx + 4.5f, cy + 1.5f),
                    });
                }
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
            if (fire)
            {
                EventHandler h = Clicked;
                if (h != null) h(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Custom dark title bar: app icon, title, drag, double-click maximise, window buttons.</summary>
    public class TitleBar : Control
    {
        private readonly MainForm _form;
        private readonly WindowButton _min;
        private readonly WindowButton _max;
        private readonly WindowButton _close;
        private Bitmap _icon;
        private bool _dragging;
        private Point _dragCursor;
        private Point _dragLocation;
        private bool _active = true;

        public Color TitleColorActive = Color.FromArgb(244, 244, 244);
        public Color TitleColorInactive = Color.FromArgb(140, 140, 140);

        public TitleBar(MainForm form)
        {
            _form = form;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 44;
            try
            {
                using (Icon ic = Icon.ExtractAssociatedIcon(AppPaths.ExePath))
                {
                    if (ic != null) _icon = ic.ToBitmap();
                }
            }
            catch { }

            _min = new WindowButton { Kind = WindowButtonKind.Minimize };
            _max = new WindowButton { Kind = WindowButtonKind.Maximize };
            _close = new WindowButton { Kind = WindowButtonKind.Close };
            _min.Clicked += delegate { _form.WindowState = FormWindowState.Minimized; };
            _max.Clicked += delegate { _form.ToggleMaximizeChrome(); };
            _close.Clicked += delegate { _form.Close(); };
            Controls.Add(_min);
            Controls.Add(_max);
            Controls.Add(_close);
            LayoutButtons();
        }

        public void SetActive(bool active)
        {
            if (_active == active) return;
            _active = active;
            Invalidate();
        }

        public void SetMaximized(bool maximized)
        {
            _max.IsRestoreGlyph = maximized;
            _max.Invalidate();
        }

        private void LayoutButtons()
        {
            if (_close == null || _max == null || _min == null) return;
            int w = 46, h = 32, y = 6;
            _close.SetBounds(Width - w - 2, y, w, h);
            _max.SetBounds(Width - w * 2 - 2, y, w, h);
            _min.SetBounds(Width - w * 3 - 2, y, w, h);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutButtons();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(_form.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_icon != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_icon, new Rectangle(12, 10, 24, 24));
            }
            int textRight = Width - 46 * 3 - 10;
            Rectangle tr = new Rectangle(45, 0, Math.Max(10, textRight - 45), Height);
            using (Font f = new Font("Segoe UI", 9.75f, FontStyle.Bold, GraphicsUnit.Point))
            {
                TextRenderer.DrawText(g, "Neural Speak", f, tr,
                    _active ? TitleColorActive : TitleColorInactive,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (e.Clicks == 2)
            {
                _form.ToggleMaximizeChrome();
                return;
            }
            BeginDrag();
        }

        private void BeginDrag()
        {
            if (_form.WindowState == FormWindowState.Maximized)
            {
                Rectangle rb = _form.RestoreBounds;
                Point cur = Cursor.Position;
                double ratio = _form.Width > 0 ? (double)(cur.X - _form.Left) / _form.Width : 0.5;
                int newX = cur.X - (int)(ratio * rb.Width);
                int offsetY = cur.Y - _form.Top;
                if (offsetY < 6) offsetY = 6;
                if (offsetY > 38) offsetY = 38;
                int newY = cur.Y - offsetY;
                _form.WindowState = FormWindowState.Normal;
                _form.Bounds = new Rectangle(newX, newY, rb.Width, rb.Height);
            }
            _dragging = true;
            _dragCursor = Cursor.Position;
            _dragLocation = _form.Location;
            Capture = true;
            Cursor = Cursors.Default;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging) return;
            if (e.Button != MouseButtons.Left) { EndDrag(); return; }
            Point cur = Cursor.Position;
            _form.Location = new Point(
                _dragLocation.X + cur.X - _dragCursor.X,
                _dragLocation.Y + cur.Y - _dragCursor.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            EndDrag();
        }

        private void EndDrag()
        {
            if (!_dragging) return;
            _dragging = false;
            Capture = false;
        }

        protected override void WndProc(ref Message m)
        {
            // let the top 5 px of the title bar act as the top resize edge of the borderless window
            const int WM_NCHITTEST = 0x84;
            if (m.Msg == WM_NCHITTEST && _form.WindowState == FormWindowState.Normal)
            {
                Point p = PointToClient(Cursor.Position);
                if (p.Y >= 0 && p.Y < 5)
                {
                    bool left = p.X < 6;
                    bool right = p.X >= Width - 6;
                    m.Result = (IntPtr)(left ? 13 /*HTTOPLEFT*/ : right ? 14 /*HTTOPRIGHT*/ : 12 /*HTTOP*/);
                    return;
                }
            }
            base.WndProc(ref m);
        }
    }
}
