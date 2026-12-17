using System;
using System.Drawing;
using System.Windows.Forms;

namespace DPDFNetMic
{
    /// <summary>
    /// Borderless, non-activating snapshot window used to fade the main window out
    /// smoothly when it hides to the tray or exits. Rendering a single bitmap avoids
    /// the layered-window artifacts that child controls produce during a normal close.
    /// </summary>
    internal class FadeOverlayForm : Form
    {
        private readonly Bitmap _bitmap;
        private readonly Timer _timer;
        private readonly DateTime _start;
        private readonly int _durationMs;
        private bool _done;

        public event EventHandler FadeCompleted;

        public FadeOverlayForm(Bitmap bitmap, Rectangle bounds, int durationMs)
        {
            _bitmap = bitmap;
            _durationMs = Math.Max(60, durationMs);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            ShowInTaskbar = false;
            BackColor = Color.Black;
            DoubleBuffered = true;
            TopMost = true;
            Opacity = 1.0;
            _start = DateTime.UtcNow;
            _timer = new Timer();
            _timer.Interval = 15;
            _timer.Tick += OnTick;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _timer.Start();
        }

        private void OnTick(object sender, EventArgs e)
        {
            double t = (DateTime.UtcNow - _start).TotalMilliseconds / _durationMs;
            if (t >= 1.0)
            {
                _timer.Stop();
                Finish();
                return;
            }
            double eased = 1.0 - t;
            if (eased < 0.0) eased = 0.0;
            if (eased > 1.0) eased = 1.0;
            Opacity = eased;
        }

        private void Finish()
        {
            if (_done) return;
            _done = true;
            try { Close(); } catch { }
            EventHandler h = FadeCompleted;
            if (h != null)
            {
                try { h(this, EventArgs.Empty); } catch { }
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _timer.Stop();
            _timer.Dispose();
            if (_bitmap != null) _bitmap.Dispose();
            base.OnFormClosed(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_bitmap != null) e.Graphics.DrawImageUnscaled(_bitmap, 0, 0);
            else base.OnPaint(e);
        }
    }
}
