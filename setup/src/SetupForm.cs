using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using DPDFNetMic;

namespace DPDFNetMic.Setup
{
    /// <summary>
    /// One-click setup wizard styled with the app palette (#080808 / #161616 / #2e2e2e).
    /// Runs by itself: installs files, downloads every voice mode and (when needed)
    /// downloads the VB-CABLE pack automatically, then fades in the final instructions.
    /// </summary>
    public class SetupForm : Form
    {
        private readonly SetupOptions _options;
        private readonly string _shotPath;
        private readonly string _shotState;
        private readonly bool _shotMode;

        private Panel _header;
        private SetupClose _close;
        private SetupCard _card;
        private LoadingSpinner _spinner;
        private Label _lblStatus, _lblSub, _lblPercent, _lblLoadHint;
        private ProgressBarDark _bar;
        private FadeInPanel _final;
        private FlatButton _btnPrimary, _btnSecondary;

        private bool _installing = true;
        private string _state = "loading";
        private string _statusText = "Setting things up";
        private int _overall;
        private int _modelPct;
        private bool _modelsPhase;
        private bool _cablePrepFailed;
        private string _vbExePath;
        private string _finalMode = "ready";
        private readonly object _sync = new object();
        private Timer _uiTimer;
        private Timer _windowFadeTimer;
        private Timer _shotTimer;
        private Point _dragOffset;
        private bool _dragging;
        private Action _primaryAction;
        private Action _secondaryAction;

        private static readonly Color PrimaryBg = Theme.TextPrimary;
        private static readonly Color PrimaryText = Color.FromArgb(12, 12, 12);

        public SetupForm(SetupOptions options, string shotPath, string shotState = null)
        {
            _options = options ?? new SetupOptions();
            _shotPath = shotPath;
            _shotState = (shotState ?? "loading").Trim().ToLowerInvariant();
            _shotMode = !string.IsNullOrEmpty(_shotPath);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(600, 430);
            BackColor = Theme.WindowBg;
            ForeColor = Theme.TextPrimary;
            Text = "Neural Speak Setup";
            Font = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            DoubleBuffered = true;

            BuildUi();
            if (!_shotMode) Opacity = 0.0;
        }

        // ------------------------------------------------------------------
        // UI construction
        // ------------------------------------------------------------------
        private Label MakeLabel(string text, float size, FontStyle style, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = new Font("Segoe UI", size, style, GraphicsUnit.Point);
            l.ForeColor = color;
            l.BackColor = Theme.Surface;
            l.AutoSize = false;
            l.UseMnemonic = false;
            return l;
        }

        private FlatButton MakeButton(bool primary)
        {
            FlatButton b = new FlatButton();
            b.CornerRadius = 8;
            b.Font = new Font("Segoe UI", 9.25f, FontStyle.Bold, GraphicsUnit.Point);
            b.Height = 38;
            b.Visible = false;
            if (primary)
            {
                b.BaseColor = PrimaryBg;
                b.HoverColor = Color.White;
                b.PressedColor = Color.FromArgb(220, 220, 220);
                b.ForeColor = PrimaryText;
                b.DisabledColor = Theme.ButtonDisabled;
                b.DisabledForeColor = Theme.TextMuted;
                b.BorderColor = Color.Transparent;
            }
            else
            {
                b.BaseColor = Theme.ButtonBg;
                b.HoverColor = Theme.ButtonHover;
                b.PressedColor = Theme.ButtonPressed;
                b.ForeColor = Theme.TextPrimary;
                b.BorderColor = Theme.ButtonBorder;
                b.DisabledColor = Theme.ButtonDisabled;
                b.DisabledForeColor = Theme.TextDisabled;
            }
            b.Click += delegate
            {
                Action a = primary ? _primaryAction : _secondaryAction;
                if (a != null) a();
            };
            return b;
        }

        private void BuildUi()
        {
            _header = new Panel();
            _header.BackColor = Theme.WindowBg;
            _header.SetBounds(0, 0, ClientSize.Width, 44);
            _header.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Theme.WindowBg);
                IconPainter.Draw(g, IconKind.Mic, new Rectangle(20, 12, 20, 20), Theme.TextPrimary);
                using (Font f = new Font("Segoe UI", 9.25f, FontStyle.Bold, GraphicsUnit.Point))
                    TextRenderer.DrawText(g, "Neural Speak Setup", f, new Rectangle(48, 0, 300, 44), Theme.TextSecondary,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            };
            _header.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) { _dragging = true; _dragOffset = PointToClient(Cursor.Position); }
            };
            _header.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (_dragging) Location = PointToScreen(new Point(e.X - _dragOffset.X, e.Y - _dragOffset.Y));
            };
            _header.MouseUp += delegate { _dragging = false; };
            Controls.Add(_header);

            _close = new SetupClose();
            _close.SetBounds(ClientSize.Width - 52, 6, 42, 32);
            _close.Enabled = false;
            _close.Clicked += delegate { if (!_installing || _shotMode) Close(); };
            Controls.Add(_close);
            _close.BringToFront();

            _card = new SetupCard();
            _card.SetBounds(24, 56, 552, 300);
            Controls.Add(_card);

            _spinner = new LoadingSpinner();
            _spinner.SetBounds(30, 86, 46, 46);
            _card.Controls.Add(_spinner);

            _lblStatus = MakeLabel("Setting things up", 13.5f, FontStyle.Bold, Theme.TextPrimary);
            _lblStatus.SetBounds(92, 82, 320, 30);
            _card.Controls.Add(_lblStatus);

            _lblSub = MakeLabel("Just a moment — we're getting everything ready for you.", 8.5f, FontStyle.Regular, Theme.TextSecondary);
            _lblSub.SetBounds(92, 112, 360, 20);
            _card.Controls.Add(_lblSub);

            _lblPercent = MakeLabel("0%", 18f, FontStyle.Bold, Theme.TextPrimary);
            _lblPercent.SetBounds(392, 78, 128, 40);
            _lblPercent.TextAlign = ContentAlignment.MiddleRight;
            _card.Controls.Add(_lblPercent);

            _bar = new ProgressBarDark();
            _bar.SetBounds(30, 170, 492, 6);
            _card.Controls.Add(_bar);

            _lblLoadHint = MakeLabel("Please keep this window open — setup runs by itself.", 8.25f, FontStyle.Regular, Theme.TextMuted);
            _lblLoadHint.SetBounds(30, 198, 492, 20);
            _lblLoadHint.TextAlign = ContentAlignment.MiddleCenter;
            _card.Controls.Add(_lblLoadHint);

            _final = new FadeInPanel();
            _final.SetBounds(20, 20, 512, 260);
            _final.Visible = false;
            _final.Render = PaintFinal;
            _final.FadeCompleted += delegate
            {
                _btnPrimary.Visible = true;
                _btnSecondary.Visible = true;
                _btnPrimary.BringToFront();
                _btnSecondary.BringToFront();
            };
            _card.Controls.Add(_final);
            _final.BringToFront();

            _btnPrimary = MakeButton(true);
            Controls.Add(_btnPrimary);
            _btnSecondary = MakeButton(false);
            Controls.Add(_btnSecondary);
        }

        private void ConfigureFinalButtons(bool ready)
        {
            if (ready)
            {
                _btnPrimary.Text = "Launch Neural Speak";
                _btnPrimary.Icon = IconKind.Power;
                _btnPrimary.IconSize = 14;
                _btnPrimary.Width = 206;
                _primaryAction = delegate { LaunchInstalledApp(); };
                _btnSecondary.Text = "Close";
                _btnSecondary.Width = 96;
                _secondaryAction = delegate { Close(); };
            }
            else
            {
                _btnPrimary.Text = "Done";
                _btnPrimary.Icon = IconKind.None;
                _btnPrimary.Width = 110;
                _primaryAction = delegate { Close(); };
                _btnSecondary.Text = "Open folder";
                _btnSecondary.Width = 128;
                _secondaryAction = delegate { OpenVbCableFolder(); };
            }
            int py = ClientSize.Height - 54;
            int px = ClientSize.Width - 24 - _btnPrimary.Width;
            _btnPrimary.SetBounds(px, py, _btnPrimary.Width, 38);
            _btnSecondary.SetBounds(px - 12 - _btnSecondary.Width, py, _btnSecondary.Width, 38);
        }

        private void OpenVbCableFolder()
        {
            string path = _vbExePath;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                path = SetupInstaller.VbCableSetupPath(DownloadsDir());
            if (File.Exists(path)) SetupInstaller.OpenInExplorer(path);
            else
            {
                string dir = DownloadsDir();
                try { Directory.CreateDirectory(dir); } catch { }
                SetupInstaller.OpenInExplorer(dir);
            }
        }

        private void LaunchInstalledApp()
        {
            try
            {
                string exe = Path.Combine(_options.TargetDir ?? "", SetupInstaller.AppExeName);
                if (File.Exists(exe))
                {
                    Process.Start(new ProcessStartInfo(exe)
                    {
                        WorkingDirectory = _options.TargetDir,
                        UseShellExecute = true
                    });
                }
            }
            catch { }
            Close();
        }

        public static string DownloadsDir()
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            try { Directory.CreateDirectory(d); } catch { }
            return d;
        }

        // ------------------------------------------------------------------
        // Lifecycle
        // ------------------------------------------------------------------
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_shotMode)
            {
                RunShotMode();
                return;
            }
            StartWindowFadeIn();
            BeginInstall();
        }

        private void StartWindowFadeIn()
        {
            if (_windowFadeTimer != null) { _windowFadeTimer.Stop(); _windowFadeTimer.Dispose(); }
            Opacity = 0.0;
            _windowFadeTimer = new Timer();
            _windowFadeTimer.Interval = 15;
            _windowFadeTimer.Tick += delegate
            {
                if (IsDisposed) { _windowFadeTimer.Stop(); return; }
                double next = Opacity + 0.12;
                if (next >= 1.0) { Opacity = 1.0; _windowFadeTimer.Stop(); return; }
                Opacity = next;
            };
            _windowFadeTimer.Start();
        }

        private void StartUiTimer()
        {
            if (_uiTimer == null)
            {
                _uiTimer = new Timer();
                _uiTimer.Interval = 30;
                _uiTimer.Tick += delegate { UpdateLoadingTick(); };
            }
            _uiTimer.Start();
        }

        private void StopUiTimer()
        {
            if (_uiTimer != null) _uiTimer.Stop();
        }

        private void UpdateLoadingTick()
        {
            if (_state != "loading") return;
            string st;
            int pct;
            lock (_sync)
            {
                st = _statusText;
                pct = _modelsPhase ? _modelPct : _overall;
            }
            if (st != null && st.StartsWith("Finishing")) pct = Math.Max(90, pct);
            pct = Math.Max(0, Math.Min(100, pct));
            if (_lblStatus.Text != st) _lblStatus.Text = st;
            string ps = pct + "%";
            if (_lblPercent.Text != ps) _lblPercent.Text = ps;
            _bar.SetTarget(pct);
        }

        private void BeginInstall()
        {
            _state = "loading";
            _installing = true;
            _close.Enabled = false;
            if (_options.Models == null) _options.Models = new List<string>();
            if (_options.Models.Count == 0)
            {
                foreach (ModelOption m in Models.All) _options.Models.Add(m.Id);
            }
            lock (_sync)
            {
                _statusText = "Setting things up";
                _overall = 0;
                _modelPct = 0;
                _modelsPhase = false;
            }
            _spinner.Start();
            _bar.SetTarget(0);
            StartUiTimer();

            Task.Run(delegate
            {
                try
                {
                    InstallResult res = SetupInstaller.Run(_options,
                        delegate(string msg) { OnInstallerStatus(msg); },
                        delegate(int pct) { lock (_sync) { _overall = pct; } },
                        delegate(int pct) { lock (_sync) { _modelPct = pct; } });

                    if (!res.CablePresent)
                    {
                        lock (_sync) { _statusText = "Downloading the virtual audio setup"; _modelsPhase = false; _overall = Math.Max(96, _overall); }
                        try
                        {
                            _vbExePath = SetupInstaller.PrepareVbCable(DownloadsDir(),
                                delegate(string msg) { lock (_sync) { _statusText = "Downloading the virtual audio setup"; _modelsPhase = false; } },
                                delegate(int pct) { lock (_sync) { _overall = Math.Max(96, _overall); } });
                        }
                        catch
                        {
                            _cablePrepFailed = true;
                            _vbExePath = null;
                        }
                    }
                    BeginInvoke(new Action(delegate { OnBackgroundFinished(res); }));
                }
                catch (Exception ex)
                {
                    try { BeginInvoke(new Action(delegate { OnInstallFailed(ex); })); } catch { }
                }
            });
        }

        private void OnInstallerStatus(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            lock (_sync)
            {
                if (msg.StartsWith("Downloading voice models")) { _modelsPhase = true; _statusText = "Downloading voice models"; }
                else if (msg.StartsWith("Finishing")) { _modelsPhase = false; _statusText = "Finishing up"; }
                else if (!_modelsPhase)
                {
                    if (msg.StartsWith("Installing")) _statusText = "Installing Neural Speak";
                    else if (msg.StartsWith("Extracting") || msg.StartsWith("Unpacking") || msg.StartsWith("Preparing")) _statusText = "Setting things up";
                    else if (msg.StartsWith("Downloading ")) _statusText = "Downloading voice models";
                    else _statusText = msg.TrimEnd('…', ' ');
                }
            }
        }

        private void OnBackgroundFinished(InstallResult res)
        {
            StopUiTimer();
            _installing = false;
            _close.Enabled = true;
            bool ready = res != null && res.CablePresent;
            ShowFinal(ready);
        }

        private void OnInstallFailed(Exception ex)
        {
            StopUiTimer();
            _installing = false;
            _close.Enabled = true;
            try { _spinner.Stop(); } catch { }
            MessageBox.Show(this, "Setup couldn't finish:\n\n" + ex.Message,
                "Neural Speak Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }

        private void ShowFinal(bool ready)
        {
            _state = ready ? "ready" : "instructions";
            _finalMode = _state;
            StopUiTimer();
            _spinner.Stop();
            _spinner.Visible = false;
            _lblStatus.Visible = false;
            _lblSub.Visible = false;
            _lblPercent.Visible = false;
            _bar.Visible = false;
            _lblLoadHint.Visible = false;

            ConfigureFinalButtons(ready);
            _final.Render = PaintFinal;
            _final.Visible = true;
            _final.BringToFront();

            if (_shotMode)
            {
                _final.Alpha = 1f;
                _btnPrimary.Visible = true;
                _btnSecondary.Visible = true;
                _btnPrimary.BringToFront();
                _btnSecondary.BringToFront();
                _final.Invalidate();
                return;
            }

            _final.Alpha = 0f;
            _btnPrimary.Visible = false;
            _btnSecondary.Visible = false;
            _final.StartFadeIn(650);
        }

        // ------------------------------------------------------------------
        // Final screen painting (faded in by FadeInPanel)
        // ------------------------------------------------------------------
        private static Color AlphaColor(Color c, float alpha)
        {
            int a = (int)Math.Round(255 * Math.Max(0f, Math.Min(1f, alpha)));
            return Color.FromArgb(a, c.R, c.G, c.B);
        }

        private void PaintFinal(Graphics g, float alpha, Rectangle bounds)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            Color primary = AlphaColor(Theme.TextPrimary, alpha);
            Color secondary = AlphaColor(Theme.TextSecondary, alpha);
            Color muted = AlphaColor(Theme.TextMuted, alpha);
            int W = bounds.Width;

            using (Font fTitle = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Point))
            using (Font fSub = new Font("Segoe UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point))
            using (Font fStep = new Font("Segoe UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point))
            using (Font fNote = new Font("Segoe UI", 8f, FontStyle.Regular, GraphicsUnit.Point))
            using (Font fNum = new Font("Segoe UI", 8.25f, FontStyle.Bold, GraphicsUnit.Point))
            {
                if (_finalMode == "ready")
                {
                    TextRenderer.DrawText(g, "You're all set", fTitle, new Rectangle(24, 20, W - 48, 34), primary,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(g, "Neural Speak is installed and ready to use.", fSub, new Rectangle(24, 56, W - 48, 22), secondary,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                    string[] items = new string[]
                    {
                        "Neural Speak is installed",
                        "All voice modes are downloaded",
                        "The virtual microphone is ready",
                    };
                    int y = 105;
                    foreach (string item in items)
                    {
                        using (SolidBrush cb = new SolidBrush(AlphaColor(Theme.SurfaceRaised, alpha)))
                        using (Pen cp = new Pen(AlphaColor(Theme.CardBorder, alpha), 1f))
                        {
                            g.FillEllipse(cb, 26f, y + 1f, 22f, 22f);
                            g.DrawEllipse(cp, 26f, y + 1f, 22f, 22f);
                        }
                        IconPainter.Draw(g, IconKind.Check, new Rectangle(32, y + 7, 10, 10), primary);
                        TextRenderer.DrawText(g, item, fStep, new Rectangle(60, y, W - 84, 24), primary,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                        y += 34;
                    }
                    TextRenderer.DrawText(g, "Open Neural Speak from the Desktop whenever you want to use your microphone.", fNote,
                        new Rectangle(24, 222, W - 48, 20), muted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                }
                else
                {
                    TextRenderer.DrawText(g, "One last step", fTitle, new Rectangle(24, 14, W - 48, 34), primary,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(g, "Install the virtual microphone, then restart your PC.", fSub, new Rectangle(24, 48, W - 48, 22), secondary,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                    string[] steps = new string[]
                    {
                        "Double-click VBCABLE_Setup_x64.exe in the window that just opened.",
                        "Click Yes, then click Install Driver.",
                        "Restart your PC.",
                        "Open Neural Speak from the Desktop — setup finishes automatically.",
                    };
                    int y = 86;
                    for (int i = 0; i < steps.Length; i++)
                    {
                        using (SolidBrush cb = new SolidBrush(AlphaColor(Theme.SurfaceRaised, alpha)))
                        using (Pen cp = new Pen(AlphaColor(Theme.CardBorder, alpha), 1f))
                        {
                            g.FillEllipse(cb, 26f, y + 1f, 22f, 22f);
                            g.DrawEllipse(cp, 26f, y + 1f, 22f, 22f);
                        }
                        TextRenderer.DrawText(g, (i + 1).ToString(), fNum, new Rectangle(26, y + 1, 22, 22), primary,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                        TextRenderer.DrawText(g, steps[i], fStep, new Rectangle(60, y, W - 80, 24), primary,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                        y += 36;
                    }
                    string note = _cablePrepFailed
                        ? "Download didn't finish — visit vb-audio.com/Cable, then follow the steps above."
                        : "The VB-CABLE folder was opened for you. If it's hidden, click Open folder.";
                    TextRenderer.DrawText(g, note, fNote, new Rectangle(24, 232, W - 48, 20), muted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                }
            }
        }

        // ------------------------------------------------------------------
        // Screenshot mode (verification): loading / ready / instructions
        // ------------------------------------------------------------------
        private void RunShotMode()
        {
            Opacity = 1.0;
            _installing = false;
            _close.Enabled = true;
            if (_shotState == "ready")
            {
                ShowFinal(true);
            }
            else if (_shotState == "instructions" || _shotState == "nocable")
            {
                _vbExePath = SetupInstaller.VbCableSetupPath(DownloadsDir());
                ShowFinal(false);
            }
            else
            {
                _state = "loading";
                _lblStatus.Text = "Downloading voice models";
                _lblSub.Text = "Just a moment — we're getting everything ready for you.";
                _lblPercent.Text = "42%";
                _bar.Value = 42;
                _bar.Invalidate();
                _spinner.Start();
            }
            _shotTimer = new Timer();
            _shotTimer.Interval = 900;
            _shotTimer.Tick += delegate
            {
                _shotTimer.Stop();
                try { SaveScreenshot(); } catch { }
                Close();
            };
            _shotTimer.Start();
        }

        private void SaveScreenshot()
        {
            using (Bitmap bmp = new Bitmap(ClientSize.Width, ClientSize.Height))
            {
                DrawToBitmap(bmp, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
                bmp.Save(_shotPath, ImageFormat.Png);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_installing && !_shotMode && e.CloseReason != CloseReason.WindowsShutDown && e.CloseReason != CloseReason.ApplicationExitCall)
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_uiTimer != null) { _uiTimer.Stop(); _uiTimer.Dispose(); _uiTimer = null; }
            if (_windowFadeTimer != null) { _windowFadeTimer.Stop(); _windowFadeTimer.Dispose(); _windowFadeTimer = null; }
            if (_shotTimer != null) { _shotTimer.Stop(); _shotTimer.Dispose(); _shotTimer = null; }
            base.OnFormClosed(e);
        }
    }
}
