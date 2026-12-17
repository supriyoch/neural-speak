using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DPDFNetMic
{
    public class DarkCombo : Control
    {
        public readonly List<object> Items = new List<object>();
        public event EventHandler SelectedIndexChanged;

        public Color BgColor = Color.FromArgb(27, 31, 39);
        public Color BorderColor = Color.FromArgb(42, 47, 58);
        public Color HoverBorderColor = Color.FromArgb(62, 70, 85);
        public Color FocusBorderColor = Color.FromArgb(59, 130, 246);
        public Color TextColor = Color.FromArgb(230, 232, 236);
        public Color MutedColor = Color.FromArgb(124, 133, 149);
        public Color DisabledTextColor = Color.FromArgb(94, 102, 117);
        public Color DisabledBgColor = Color.FromArgb(22, 25, 31);
        public Color PlaceholderColor = Color.FromArgb(117, 126, 142);
        public Color PopupBg = Color.FromArgb(23, 26, 33);
        public Color PopupBorder = Color.FromArgb(42, 47, 58);
        public Color PopupHover = Color.FromArgb(38, 43, 53);
        public Color AccentDot = Color.FromArgb(59, 130, 246);

        private int _selectedIndex = -1;
        private bool _hover;
        private ComboPopup _popup;

        public string Placeholder = "";
        /// <summary>Inline row dropdown: transparent (border only on hover/focus) like the reference UI.</summary>
        public bool Inline;
        public bool AlignRight;

        public DarkCombo()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int v = (value >= 0 && value < Items.Count) ? value : -1;
                if (v == _selectedIndex) return;
                _selectedIndex = v;
                Invalidate();
                EventHandler h = SelectedIndexChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public object SelectedItem
        {
            get { return (_selectedIndex >= 0 && _selectedIndex < Items.Count) ? Items[_selectedIndex] : null; }
            set
            {
                int idx = value == null ? -1 : Items.IndexOf(value);
                SelectedIndex = idx;
            }
        }

        public void ClosePopup()
        {
            if (_popup != null)
            {
                try { _popup.Close(); } catch { }
                _popup = null;
                Invalidate();
            }
        }

        private void OpenPopup()
        {
            if (_popup != null || Items.Count == 0 || !Enabled) return;
            _popup = new ComboPopup(this);
            _popup.FormClosed += delegate { _popup = null; Invalidate(); };
            _popup.ShowFor();
        }

        internal void SelectFromPopup(int index)
        {
            if (index >= 0 && index < Items.Count) SelectedIndex = index;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Surface;
            g.Clear(parentBg);

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bc = !Enabled ? BorderColor
                : Focused ? FocusBorderColor
                : (_hover || _popup != null) ? HoverBorderColor : BorderColor;
            if (Inline)
            {
                if (Focused || _hover || _popup != null)
                {
                    using (GraphicsPath hpath = FlatButton.Rounded(r, 6))
                    {
                        using (SolidBrush hb = new SolidBrush(Color.FromArgb(34, 34, 34))) g.FillPath(hb, hpath);
                        using (Pen hp = new Pen(Color.FromArgb(56, 56, 56), 1f)) g.DrawPath(hp, hpath);
                    }
                }
            }
            else
            {
                using (GraphicsPath path = FlatButton.Rounded(r, 8))
                {
                    using (SolidBrush b = new SolidBrush(Enabled ? BgColor : DisabledBgColor)) g.FillPath(b, path);
                    using (Pen pen = new Pen(bc, Focused ? 1.5f : 1f)) g.DrawPath(pen, path);
                }
            }

            string text;
            Color tc;
            if (_selectedIndex >= 0 && _selectedIndex < Items.Count)
            {
                object item = Items[_selectedIndex];
                text = item != null ? item.ToString() : "";
                tc = Enabled ? TextColor : DisabledTextColor;
            }
            else
            {
                text = Placeholder ?? "";
                tc = Enabled ? PlaceholderColor : DisabledTextColor;
            }
            Rectangle tr;
            TextFormatFlags tf;
            if (AlignRight)
            {
                tr = new Rectangle(6, 0, Width - 30, Height);
                tf = TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            }
            else
            {
                tr = new Rectangle(12, 0, Width - 38, Height);
                tf = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            }
            TextRenderer.DrawText(g, text, Font, tr, tc, tf);

            using (Pen cp = new Pen(Enabled ? Color.FromArgb(178, 178, 178) : Color.FromArgb(80, 80, 80), 1.6f))
            {
                cp.StartCap = LineCap.Round;
                cp.EndCap = LineCap.Round;
                int cx = Width - 14;
                int cy = Height / 2;
                g.DrawLines(cp, new Point[]
                {
                    new Point(cx - 4, cy - 2),
                    new Point(cx, cy + 2),
                    new Point(cx + 4, cy - 2),
                });
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled) return;
            Focus();
            if (_popup != null) { ClosePopup(); return; }
            OpenPopup();
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled || Items.Count == 0) return;
            if (e.KeyCode == Keys.Down)
            {
                SelectedIndex = Math.Min(Items.Count - 1, _selectedIndex + 1);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Up)
            {
                SelectedIndex = Math.Max(0, _selectedIndex <= 0 ? 0 : _selectedIndex - 1);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                OpenPopup();
                e.Handled = true;
            }
        }
        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!Enabled) ClosePopup();
            Invalidate();
            base.OnEnabledChanged(e);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) ClosePopup();
            base.Dispose(disposing);
        }
    }

    public class ComboPopup : Form
    {
        private readonly DarkCombo _owner;
        private readonly ListBox _list;
        private int _hoverIndex = -1;

        public ComboPopup(DarkCombo owner)
        {
            _owner = owner;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = owner.PopupBg;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);

            _list = new ListBox();
            _list.BorderStyle = BorderStyle.None;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = 32;
            _list.IntegralHeight = false;
            _list.BackColor = owner.PopupBg;
            _list.ForeColor = owner.TextColor;
            _list.Font = owner.Font;
            foreach (object item in owner.Items) _list.Items.Add(item);
            _list.SelectedIndex = owner.SelectedIndex;
            _list.DrawItem += OnDrawItem;
            _list.Click += delegate { Choose(_list.SelectedIndex); };
            _list.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
                else if (e.KeyCode == Keys.Enter) { Choose(_list.SelectedIndex); e.Handled = true; }
            };
            _list.MouseMove += delegate(object s, MouseEventArgs e)
            {
                int idx = _list.IndexFromPoint(e.Location);
                if (idx != _hoverIndex) { _hoverIndex = idx; _list.Invalidate(); }
            };
            _list.MouseLeave += delegate { _hoverIndex = -1; _list.Invalidate(); };
            Controls.Add(_list);
        }

        public void ShowFor()
        {
            int itemH = 32;
            int pad = 8;
            int full = _owner.Items.Count * itemH + pad;
            Rectangle wa = Screen.FromControl(_owner).WorkingArea;
            Point below = _owner.PointToScreen(new Point(0, _owner.Height + 4));
            Point above = _owner.PointToScreen(new Point(0, -4));
            int h = Math.Min(full, 430);
            int popupW = _owner.Width;
            foreach (object it in _owner.Items)
            {
                string s = it != null ? it.ToString() : "";
                int w = TextRenderer.MeasureText(s, _list.Font).Width + 56;
                if (w > popupW) popupW = w;
            }
            popupW = Math.Min(460, popupW);
            int px = below.X;
            if (px + popupW > wa.Right) px = Math.Max(wa.Left, wa.Right - popupW);
            int y = below.Y;
            if (y + h > wa.Bottom)
            {
                int aboveY = above.Y - h;
                y = aboveY >= wa.Top ? aboveY : Math.Max(wa.Top, wa.Bottom - h);
            }
            Bounds = new Rectangle(px, y, popupW, h);
            _list.SetBounds(1, 4, Width - 2, Height - 8);
            if (_owner.SelectedIndex >= 0 && _owner.SelectedIndex < _list.Items.Count)
            {
                _list.SelectedIndex = _owner.SelectedIndex;
            }
            Form host = _owner.FindForm();
            if (host != null) Show(host); else Show();
            _list.Focus();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try
            {
                using (GraphicsPath path = FlatButton.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 8))
                {
                    Region = new Region(path);
                }
            }
            catch { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(_owner.PopupBorder, 1f))
            {
                e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            }
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Close();
        }

        private void Choose(int index)
        {
            _owner.SelectFromPopup(index);
            Close();
        }

        private void OnDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            Graphics g = e.Graphics;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool hot = selected || e.Index == _hoverIndex;
            using (SolidBrush b = new SolidBrush(hot ? _owner.PopupHover : _owner.PopupBg))
            {
                g.FillRectangle(b, e.Bounds);
            }
            object item = _list.Items[e.Index];
            string text = item != null ? item.ToString() : "";
            Rectangle tr = new Rectangle(e.Bounds.X + 14, e.Bounds.Y, e.Bounds.Width - 36, e.Bounds.Height);
            Color tc = hot ? Color.FromArgb(243, 244, 246) : _owner.TextColor;
            TextRenderer.DrawText(g, text, _list.Font, tr, tc,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (e.Index == _owner.SelectedIndex)
            {
                using (SolidBrush dot = new SolidBrush(_owner.AccentDot))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.FillEllipse(dot, e.Bounds.Right - 24, e.Bounds.Y + e.Bounds.Height / 2 - 3, 6, 6);
                }
            }
        }
    }
}
