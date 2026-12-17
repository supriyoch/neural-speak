using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DPDFNetMic
{
    public class MainForm : Form
    {
        private const string AppTitle = "Neural Speak";
        private const string ListenAutoItem = "System default (Windows)";

        private readonly bool _autoStart;
        private readonly string _shotPath;
        private readonly EventWaitHandle _showEvent;
        private readonly int _initialPage;
        private readonly Settings _settings;
        private readonly BridgeRunner _runner = new BridgeRunner();
        private readonly RawMonitor _raw = new RawMonitor();
        private string _rawKey = "";

        private TitleBar _titleBar;
        private Panel _main;
        private Panel _pageGeneral, _pageVoice, _pageSound;
        private NavButton _navGeneral, _navVoice, _navSound;
        private Label _lblVersion;
        private FlatButton _btnQuit;
        private ToolTip _tip;

        // General
        private StatusCard _statusCard;
        private CardBox _cardGeneral, _cardTip;
        private SettingRow _rowMode, _rowInput, _rowOutput, _rowAuto, _rowTip, _rowApps;
        private PillLabel _pillUse;
        private DarkCombo _cmbMode, _cmbInput, _cmbOutput;
        private PaletteToggle _tglAuto;
        private Label _lblError;

        // Voice
        private CardBox _cardTuning, _cardPreset, _cardKnobs;
        private SettingRow _rowTuning, _rowPreset;
        private PaletteToggle _tglTuning;
        private DarkCombo _cmbPreset;
        private ToneKnob _knobBass, _knobTreble, _knobPitch;
        private Label _lblTuningHint;

        // Sound
        private CardBox _cardListen, _cardLevels, _cardHowTo, _cardLog;
        private SettingRow _rowListen, _rowListenDevice, _rowLevel, _rowHowTo, _rowLog;
        private PaletteToggle _tglListen;
        private DarkCombo _cmbListen;
        private ToneKnob _knobBoost;
        private LevelMeter _meter;
        private FlatButton _btnLog;

        private NotifyIcon _tray;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _miOn;
        private ToolStripMenuItem _miOff;

        private bool _loading = true;
        private bool _exiting;
        private bool _trayHintShown;
        private bool _syncingTuning;
        private string _deviceError;
        private System.Windows.Forms.Timer _deviceRefreshTimer;
        private DateTime _lastDeviceChange;
        private System.Windows.Forms.Timer _applyTimer;
        private bool _fadingOut;
        private bool _fadeClosing;

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public MainForm(bool autoStart, string shotPath, EventWaitHandle showEvent, int initialPage)
        {
            DoubleBuffered = true;
            _autoStart = autoStart;
            _shotPath = shotPath;
            _showEvent = showEvent;
            _initialPage = Math.Max(0, Math.Min(2, initialPage));
            _settings = Settings.Load(AppPaths.SettingsPath);
            if (Models.Find(_settings.Model) == null) _settings.Model = Settings.DefaultModel;
            // Presets never change pitch; clear a legacy non-zero pitch left by an old preset.
            if (!string.Equals(_settings.VoicePreset, VoicePresets.CustomKey, StringComparison.OrdinalIgnoreCase))
            {
                VoicePreset savedPreset = VoicePresets.Find(_settings.VoicePreset);
                if (savedPreset != null) _settings.PitchSemitones = savedPreset.PitchSemitones;
            }

            // Refresh a stale startup entry if the exe moved / migrate legacy value name.
            if (AutoStart.IsEnabled())
            {
                string expected = "\"" + AppPaths.ExePath + "\" --autostart";
                if (AutoStart.CurrentCommand() != expected)
                {
                    try { AutoStart.Set(true, AppPaths.ExePath); } catch { }
                }
            }

            BuildUi();
            BuildTray();
            _runner.Changed += OnRunnerChanged;
            _runner.LevelChanged += OnLevel;
            _raw.Changed += OnRawChanged;
            _raw.LevelChanged += OnLevel;

            ApplySettingsToUi();
            _loading = false;
            UpdateTuningEnabledUi();
            UpdateUi();
            SwitchPage(_initialPage);
            LayoutAll();

            Activated += delegate { if (_titleBar != null) _titleBar.SetActive(true); };
            Deactivate += delegate { if (_titleBar != null) _titleBar.SetActive(false); };

            if (_autoStart)
            {
                ShowInTaskbar = false;
                WindowState = FormWindowState.Minimized;
            }
            else if (_shotPath == null)
            {
                Opacity = 0.0;
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int rounded = 2;
                DwmSetWindowAttribute(Handle, 33, ref rounded, sizeof(int));
                int dark = 1;
                DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
            }
            catch { }
        }

        // ------------------------------------------------------------------
        // UI construction
        // ------------------------------------------------------------------

        private static Label MakeLabel(string text, float size, FontStyle style, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = new Font("Segoe UI", size, style, GraphicsUnit.Point);
            l.ForeColor = color;
            l.BackColor = Theme.Surface;
            l.UseMnemonic = false;
            l.AutoSize = false;
            return l;
        }

        private static Label MakePageTitle(string text)
        {
            return MakeLabel(text, 11.5f, FontStyle.Bold, Theme.TextPrimary);
        }

        private static Label MakeSectionLabel(string text)
        {
            return MakeLabel(text, 8.25f, FontStyle.Regular, Theme.TextMuted);
        }

        private DarkCombo MakeInlineCombo(int width, bool alignRight)
        {
            DarkCombo c = new DarkCombo();
            c.Inline = true;
            c.AlignRight = alignRight;
            c.BgColor = Theme.Surface;
            c.BorderColor = Color.Transparent;
            c.HoverBorderColor = Theme.CardBorder;
            c.FocusBorderColor = Color.FromArgb(76, 76, 76);
            c.TextColor = Theme.TextPrimary;
            c.MutedColor = Theme.TextSecondary;
            c.DisabledTextColor = Theme.TextDisabled;
            c.DisabledBgColor = Theme.Surface;
            c.PlaceholderColor = Theme.TextMuted;
            c.PopupBg = Theme.PopupBg;
            c.PopupBorder = Theme.PopupBorder;
            c.PopupHover = Theme.PopupHover;
            c.AccentDot = Theme.TextPrimary;
            c.Font = new Font("Segoe UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point);
            c.Width = width;
            c.Height = 32;
            return c;
        }

        private static void StyleButton(FlatButton b, bool prominent)
        {
            b.Font = new Font("Segoe UI", 9f, FontStyle.Bold, GraphicsUnit.Point);
            b.BaseColor = prominent ? Color.FromArgb(238, 238, 238) : Theme.ButtonBg;
            b.HoverColor = prominent ? Color.FromArgb(255, 255, 255) : Theme.ButtonHover;
            b.PressedColor = prominent ? Color.FromArgb(214, 214, 214) : Theme.ButtonPressed;
            b.DisabledColor = Theme.ButtonDisabled;
            b.DisabledForeColor = Theme.TextDisabled;
            b.ForeColor = prominent ? Color.FromArgb(18, 18, 18) : Theme.TextPrimary;
            b.BorderColor = prominent ? Color.Transparent : Theme.ButtonBorder;
            b.CornerRadius = 8;
        }

        private Panel MakePage()
        {
            Panel p = new Panel();
            p.BackColor = Theme.Surface;
            p.Visible = false;
            _main.Controls.Add(p);
            return p;
        }

        private void BuildUi()
        {
            Text = AppTitle;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            BackColor = Theme.WindowBg;
            ForeColor = Theme.TextPrimary;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            MinimumSize = new Size(880, 740);
            ClientSize = new Size(980, 740);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            DoubleBuffered = true;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(AppPaths.ExePath); } catch { }

            _tip = new ToolTip();

            _titleBar = new TitleBar(this);
            Controls.Add(_titleBar);

            // Sidebar navigation
            _navGeneral = new NavButton("General", IconKind.Sliders);
            _navVoice = new NavButton("Voice", IconKind.Wave);
            _navSound = new NavButton("Sound", IconKind.Speaker);
            _navGeneral.Click += delegate { SwitchPage(0); };
            _navVoice.Click += delegate { SwitchPage(1); };
            _navSound.Click += delegate { SwitchPage(2); };
            Controls.Add(_navGeneral);
            Controls.Add(_navVoice);
            Controls.Add(_navSound);

            _lblVersion = MakeLabel("v1.2", 8.25f, FontStyle.Regular, Theme.TextMuted);
            _lblVersion.BackColor = Theme.WindowBg;
            Controls.Add(_lblVersion);

            _btnQuit = new FlatButton();
            _btnQuit.Text = "Quit";
            _btnQuit.Icon = IconKind.Power;
            _btnQuit.IconSize = 13;
            _btnQuit.Font = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            _btnQuit.BaseColor = Theme.WindowBg;
            _btnQuit.HoverColor = Color.FromArgb(26, 26, 26);
            _btnQuit.PressedColor = Color.FromArgb(36, 36, 36);
            _btnQuit.ForeColor = Color.FromArgb(196, 196, 196);
            _btnQuit.BorderColor = Color.Transparent;
            _btnQuit.CornerRadius = 6;
            _btnQuit.Click += delegate { QuitApp(); };
            Controls.Add(_btnQuit);

            _main = new Panel();
            _main.BackColor = Theme.Surface;
            Controls.Add(_main);

            BuildGeneralPage();
            BuildVoicePage();
            BuildSoundPage();
        }

        private void BuildGeneralPage()
        {
            _pageGeneral = MakePage();
            Label title = MakePageTitle("General");
            title.SetBounds(36, 22, 300, 28);
            _pageGeneral.Controls.Add(title);

            Label secStatus = MakeSectionLabel("Status");
            secStatus.SetBounds(36, 74, 300, 16);
            _pageGeneral.Controls.Add(secStatus);

            _statusCard = new StatusCard();
            _statusCard.ToggleRequested += delegate
            {
                BridgeState st = _runner.State;
                if (st == BridgeState.Running || st == BridgeState.Starting) _runner.Stop();
                else StartBridge();
            };
            _pageGeneral.Controls.Add(_statusCard);

            _cardGeneral = new CardBox();
            _pageGeneral.Controls.Add(_cardGeneral);

            _cmbMode = MakeInlineCombo(190, true);
            _cmbMode.Items.AddRange(Models.All);
            _cmbMode.SelectedIndexChanged += delegate
            {
                if (_loading) return;
                UpdateModeRow();
                OnGeneralSettingChanged(this, EventArgs.Empty);
            };
            _rowMode = new SettingRow(IconKind.Equalizer, "Mode", "How much background noise to remove.");
            _rowMode.SetRight(_cmbMode);
            _cardGeneral.Controls.Add(_rowMode);

            _cmbInput = MakeInlineCombo(270, true);
            _cmbInput.Placeholder = "Loading…";
            _cmbInput.SelectedIndexChanged += OnGeneralSettingChanged;
            _rowInput = new SettingRow(IconKind.Mic, "Microphone", "The microphone you speak into.");
            _rowInput.SetRight(_cmbInput);
            _cardGeneral.Controls.Add(_rowInput);

            _cmbOutput = MakeInlineCombo(270, true);
            _cmbOutput.Placeholder = "Loading…";
            _cmbOutput.SelectedIndexChanged += delegate
            {
                if (_loading) return;
                UpdateCableHint();
                OnGeneralSettingChanged(this, EventArgs.Empty);
            };
            _rowOutput = new SettingRow(IconKind.Cable, "Virtual microphone", "Where Neural Speak sends your voice.");
            _rowOutput.SetRight(_cmbOutput);
            _cardGeneral.Controls.Add(_rowOutput);

            _tglAuto = new PaletteToggle();
            _tglAuto.CheckedChanged += OnAutoStartChanged;
            _rowAuto = new SettingRow(IconKind.Power, "Open when Windows starts", "Starts quietly in the tray when you sign in.");
            _rowAuto.ShowDivider = false;
            _rowAuto.SetRight(_tglAuto);
            _cardGeneral.Controls.Add(_rowAuto);

            _lblError = MakeLabel("", 8.5f, FontStyle.Regular, Theme.Red);
            _lblError.AutoEllipsis = true;
            _lblError.Visible = false;
            _pageGeneral.Controls.Add(_lblError);

            Label secApps = MakeSectionLabel("In other apps");
            secApps.SetBounds(36, 478, 300, 16);
            _pageGeneral.Controls.Add(secApps);

            _cardTip = new CardBox();
            _pageGeneral.Controls.Add(_cardTip);

            _pillUse = new PillLabel();
            _pillUse.Size = new Size(196, 34);
            _pillUse.Text = "CABLE Output";
            _rowApps = new SettingRow(IconKind.Speaker, "Select this microphone in other apps",
                "Discord · Zoom · Google Meet · Teams — or any other app.");
            _rowApps.SetRight(_pillUse);
            _cardTip.Controls.Add(_rowApps);

            _rowTip = new SettingRow(IconKind.Lightbulb, "Discord tip",
                "Switch to Studio mode in Discord for zero-processing clear audio.");
            _rowTip.ShowDivider = false;
            _cardTip.Controls.Add(_rowTip);
        }

        private void BuildVoicePage()
        {
            _pageVoice = MakePage();
            Label title = MakePageTitle("Voice");
            title.SetBounds(36, 22, 300, 28);
            _pageVoice.Controls.Add(title);

            Label secTuning = MakeSectionLabel("Voice tuning");
            secTuning.SetBounds(36, 74, 300, 16);
            _pageVoice.Controls.Add(secTuning);

            _cardTuning = new CardBox();
            _pageVoice.Controls.Add(_cardTuning);
            _tglTuning = new PaletteToggle();
            _tglTuning.CheckedChanged += OnTuningToggleChanged;
            _rowTuning = new SettingRow(IconKind.Sliders, "Tune my voice",
                "Turn the Bass, Treble and Pitch knobs on or off.");
            _rowTuning.ShowDivider = false;
            _rowTuning.SetRight(_tglTuning);
            _rowTuning.SetTip("When this is off, the bass, treble and pitch knobs have no effect.");
            _cardTuning.Controls.Add(_rowTuning);

            _cardPreset = new CardBox();
            _pageVoice.Controls.Add(_cardPreset);
            _cmbPreset = MakeInlineCombo(190, true);
            _cmbPreset.SelectedIndexChanged += OnPresetChanged;
            _rowPreset = new SettingRow(IconKind.Sliders, "Preset",
                "Pick a starting point — then tweak the knobs below.");
            _rowPreset.ShowDivider = false;
            _rowPreset.SetRight(_cmbPreset);
            _cardPreset.Controls.Add(_rowPreset);

            Label secFine = MakeSectionLabel("Fine tune");
            secFine.SetBounds(36, 252, 300, 16);
            _pageVoice.Controls.Add(secFine);

            _cardKnobs = new CardBox();
            _pageVoice.Controls.Add(_cardKnobs);

            _knobBass = new ToneKnob("Bass", "Warmth in the low end", IconKind.Bass, -6, 6, false);
            _knobBass.ValueChanged += OnTuningKnobChanged;
            _knobTreble = new ToneKnob("Treble", "Clarity in the high end", IconKind.Treble, -6, 6, false);
            _knobTreble.ValueChanged += OnTuningKnobChanged;
            _knobPitch = new ToneKnob("Pitch", "Lower or higher voice", IconKind.Pitch, -5, 5, false);
            _knobPitch.ValueChanged += OnTuningKnobChanged;
            _cardKnobs.Controls.Add(_knobBass);
            _cardKnobs.Controls.Add(_knobTreble);
            _cardKnobs.Controls.Add(_knobPitch);

            _lblTuningHint = MakeLabel(
                "Drag a knob up or down, scroll over it, or use the arrow keys. Double-click a knob to reset it.",
                8.25f, FontStyle.Regular, Theme.TextMuted);
            _lblTuningHint.AutoEllipsis = true;
            _pageVoice.Controls.Add(_lblTuningHint);
        }

        private void BuildSoundPage()
        {
            _pageSound = MakePage();
            Label title = MakePageTitle("Sound");
            title.SetBounds(36, 22, 300, 28);
            _pageSound.Controls.Add(title);

            Label secListen = MakeSectionLabel("Listening");
            secListen.SetBounds(36, 74, 300, 16);
            _pageSound.Controls.Add(secListen);

            _cardListen = new CardBox();
            _pageSound.Controls.Add(_cardListen);

            _tglListen = new PaletteToggle();
            _tglListen.CheckedChanged += OnListenToggleChanged;
            _rowListen = new SettingRow(IconKind.Headphones, "Hear yourself",
                "Play your voice through headphones while you test.");
            _rowListen.SetRight(_tglListen);
            _cardListen.Controls.Add(_rowListen);

            _cmbListen = MakeInlineCombo(270, true);
            _cmbListen.Placeholder = "Loading…";
            _cmbListen.SelectedIndexChanged += OnListenDeviceChanged;
            _rowListenDevice = new SettingRow(IconKind.Speaker, "Play through",
                "Where you hear yourself — use headphones to avoid echo.");
            _rowListenDevice.ShowDivider = false;
            _rowListenDevice.SetRight(_cmbListen);
            _cardListen.Controls.Add(_rowListenDevice);

            Label secLevels = MakeSectionLabel("Levels");
            secLevels.SetBounds(36, 234, 300, 16);
            _pageSound.Controls.Add(secLevels);

            _cardLevels = new CardBox();
            _pageSound.Controls.Add(_cardLevels);

            _knobBoost = new ToneKnob("Mic boost", "Make a quiet mic louder", IconKind.Gauge, 0, 30, true);
            _knobBoost.ValueChanged += OnGainChanged;
            _cardLevels.Controls.Add(_knobBoost);

            _meter = new LevelMeter();
            _meter.Size = new Size(220, 40);
            _rowLevel = new SettingRow(IconKind.Activity, "Mic level", "Shows your voice reaching the app.");
            _rowLevel.ShowDivider = false;
            _cardLevels.Controls.Add(_rowLevel);
            _cardLevels.Controls.Add(_meter);
            _meter.BringToFront();

            Label secApps = MakeSectionLabel("In other apps");
            secApps.SetBounds(36, 478, 300, 16);
            _pageSound.Controls.Add(secApps);

            _cardHowTo = new CardBox();
            _pageSound.Controls.Add(_cardHowTo);
            _rowHowTo = new SettingRow(IconKind.Cable, "Select this microphone in other apps",
                "In Discord, Zoom, Google Meet or any app, choose the cable Output.");
            _rowHowTo.ShowDivider = false;
            _cardHowTo.Controls.Add(_rowHowTo);

            Label secTrouble = MakeSectionLabel("Troubleshooting");
            secTrouble.SetBounds(36, 580, 300, 16);
            _pageSound.Controls.Add(secTrouble);

            _cardLog = new CardBox();
            _pageSound.Controls.Add(_cardLog);
            _btnLog = new FlatButton();
            _btnLog.Text = "Open log";
            _btnLog.Icon = IconKind.FileText;
            _btnLog.IconSize = 13;
            StyleButton(_btnLog, false);
            _btnLog.Size = new Size(108, 32);
            _btnLog.Click += delegate
            {
                try { Process.Start("notepad.exe", "\"" + AppPaths.LogPath + "\""); } catch { }
            };
            _rowLog = new SettingRow(IconKind.FileText, "Activity log",
                "Detailed messages that help fix a problem.");
            _rowLog.ShowDivider = false;
            _rowLog.SetRight(_btnLog);
            _cardLog.Controls.Add(_rowLog);
        }

        // ------------------------------------------------------------------
        // Layout
        // ------------------------------------------------------------------

        private void LayoutAll()
        {
            int W = ClientSize.Width;
            int H = ClientSize.Height;
            if (_titleBar == null || _main == null) return;
            _titleBar.SetBounds(0, 0, W, 44);

            const int sidebar = 208;
            NavButton[] nav = new NavButton[] { _navGeneral, _navVoice, _navSound };
            for (int i = 0; i < nav.Length; i++)
                nav[i].SetBounds(14, 64 + i * 44, sidebar - 28, 40);
            _lblVersion.SetBounds(24, H - 38, 60, 18);
            _btnQuit.SetBounds(sidebar - 108, H - 46, 92, 34);

            _main.SetBounds(sidebar, 44, W - sidebar - 8, H - 44 - 8);
            _pageGeneral.SetBounds(0, 0, _main.ClientSize.Width, _main.ClientSize.Height);
            _pageVoice.SetBounds(0, 0, _main.ClientSize.Width, _main.ClientSize.Height);
            _pageSound.SetBounds(0, 0, _main.ClientSize.Width, _main.ClientSize.Height);

            int contentW = Math.Max(320, _main.ClientSize.Width - 72);
            LayoutGeneralPage(contentW);
            LayoutVoicePage(contentW);
            LayoutSoundPage(contentW);
            _titleBar.SetMaximized(WindowState == FormWindowState.Maximized);
            Invalidate();
        }

        private void LayoutGeneralPage(int w)
        {
            _statusCard.SetBounds(36, 94, w, 92);
            _cardGeneral.SetBounds(36, 204, w, 58 * 4 + 8);
            SettingRow[] rows = new SettingRow[] { _rowMode, _rowInput, _rowOutput, _rowAuto };
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].SetBounds(10, 4 + i * 58, w - 20, 58);
                rows[i].LayoutContent();
            }
            _lblError.SetBounds(38, 452, w, 18);
            _cardTip.SetBounds(36, 496, w, 138);
            _rowApps.SetBounds(10, 4, w - 20, 68);
            _rowApps.LayoutContent();
            _rowTip.SetBounds(10, 72, w - 20, 58);
            _rowTip.LayoutContent();
        }

        private void LayoutVoicePage(int w)
        {
            _cardTuning.SetBounds(36, 94, w, 66);
            _rowTuning.SetBounds(10, 4, w - 20, 58);
            _rowTuning.LayoutContent();
            _cardPreset.SetBounds(36, 172, w, 66);
            _rowPreset.SetBounds(10, 4, w - 20, 58);
            _rowPreset.LayoutContent();
            _cardKnobs.SetBounds(36, 272, w, 218);
            int tileW = Math.Min(198, (w - 24) / 3);
            tileW = Math.Max(150, tileW);
            int gap = Math.Max(12, (w - tileW * 3) / 4);
            int startX = Math.Max(8, (w - (tileW * 3 + gap * 2)) / 2);
            _knobBass.SetBounds(startX, 16, tileW, 186);
            _knobTreble.SetBounds(startX + tileW + gap, 16, tileW, 186);
            _knobPitch.SetBounds(startX + (tileW + gap) * 2, 16, tileW, 186);
            _lblTuningHint.SetBounds(36, 500, w, 18);
        }

        private void LayoutSoundPage(int w)
        {
            _cardListen.SetBounds(36, 94, w, 58 * 2 + 8);
            _rowListen.SetBounds(10, 4, w - 20, 58);
            _rowListen.LayoutContent();
            _rowListenDevice.SetBounds(10, 62, w - 20, 58);
            _rowListenDevice.LayoutContent();

            _cardLevels.SetBounds(36, 250, w, 206);
            _knobBoost.SetBounds(18, 11, 184, 184);
            int rowX = 210;
            _rowLevel.SetBounds(rowX, 12, Math.Max(220, w - rowX - 14), 66);
            _rowLevel.LayoutContent();
            _meter.SetBounds(rowX + 46, 104, Math.Max(120, w - rowX - 46 - 24), 84);

            _cardHowTo.SetBounds(36, 496, w, 72);
            _rowHowTo.SetBounds(10, 4, w - 20, 64);
            _rowHowTo.LayoutContent();

            _cardLog.SetBounds(36, 600, w, 66);
            _rowLog.SetBounds(10, 4, w - 20, 58);
            _rowLog.LayoutContent();
        }

        private void SwitchPage(int index)
        {
            if (_pageGeneral == null) return;
            index = Math.Max(0, Math.Min(2, index));
            CloseAllComboPopups();
            _pageGeneral.Visible = index == 0;
            _pageVoice.Visible = index == 1;
            _pageSound.Visible = index == 2;
            _navGeneral.Selected = index == 0;
            _navVoice.Selected = index == 1;
            _navSound.Selected = index == 2;
            _navGeneral.Invalidate(); _navVoice.Invalidate(); _navSound.Invalidate();
            LayoutAll();
            _activePage = index;
            if (IsHandleCreated)
            {
                Panel target = index == 0 ? _pageGeneral : index == 1 ? _pageVoice : _pageSound;
                if (_shotPath == null && Visible && !_autoStart) StartPageSlide(target);
                else target.Left = 0;
            }
            _pageGeneral.Invalidate(true);
            _pageVoice.Invalidate(true);
            _pageSound.Invalidate(true);
        }

        private int _activePage = -1;
        private System.Windows.Forms.Timer _pageSlideTimer;
        private Panel _pageSlideTarget;
        private DateTime _pageSlideStart;

        private void StartPageSlide(Panel target)
        {
            if (target == null || IsDisposed) return;
            if (_pageSlideTimer != null) _pageSlideTimer.Stop();
            _pageSlideTarget = target;
            target.Left = 16;
            _pageSlideStart = DateTime.UtcNow;
            if (_pageSlideTimer == null)
            {
                _pageSlideTimer = new System.Windows.Forms.Timer();
                _pageSlideTimer.Interval = 15;
                _pageSlideTimer.Tick += delegate
                {
                    if (_pageSlideTarget == null || _pageSlideTarget.IsDisposed) { _pageSlideTimer.Stop(); return; }
                    double t = (DateTime.UtcNow - _pageSlideStart).TotalMilliseconds / 170.0;
                    if (t >= 1.0)
                    {
                        _pageSlideTarget.Left = 0;
                        _pageSlideTimer.Stop();
                        return;
                    }
                    double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
                    _pageSlideTarget.Left = (int)Math.Round(16 * (1.0 - eased));
                };
            }
            _pageSlideTimer.Start();
        }

        private System.Windows.Forms.Timer _windowFadeTimer;

        private void StartWindowFadeIn()
        {
            if (_windowFadeTimer != null) { _windowFadeTimer.Stop(); _windowFadeTimer.Dispose(); }
            Opacity = 0.0;
            _windowFadeTimer = new System.Windows.Forms.Timer();
            _windowFadeTimer.Interval = 15;
            _windowFadeTimer.Tick += delegate
            {
                if (IsDisposed) { _windowFadeTimer.Stop(); return; }
                double next = Opacity + 0.14;
                if (next >= 1.0)
                {
                    Opacity = 1.0;
                    _windowFadeTimer.Stop();
                    return;
                }
                Opacity = next;
            };
            _windowFadeTimer.Start();
        }

        private void CloseAllComboPopups()
        {
            DarkCombo[] combos = new DarkCombo[] { _cmbMode, _cmbInput, _cmbOutput, _cmbPreset, _cmbListen };
            foreach (DarkCombo c in combos) { if (c != null) c.ClosePopup(); }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_titleBar != null)
            {
                LayoutAll();
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(Color.FromArgb(24, 24, 24), 1f))
            {
                e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            }
            if (_main != null)
            {
                using (Pen mp = new Pen(Theme.CardBorder, 1f))
                    e.Graphics.DrawRectangle(mp, _main.Left, _main.Top, _main.Width - 1, _main.Height - 1);
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x84;
            const int WM_DEVICECHANGE = 0x0219;
            if (m.Msg == WM_DEVICECHANGE)
            {
                int w = m.WParam.ToInt32();
                if (w == 0x0007 || w == 0x8000 || w == 0x8004) ScheduleDeviceRefresh();
            }
            if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
            {
                Point p = PointToClient(Cursor.Position);
                if (p.X >= 0 && p.Y >= 0 && p.X < ClientSize.Width && p.Y < ClientSize.Height)
                {
                    const int grip = 6;
                    bool left = p.X < grip;
                    bool right = p.X >= ClientSize.Width - grip;
                    bool top = p.Y < grip;
                    bool bottom = p.Y >= ClientSize.Height - grip;
                    int code = 0;
                    if (top && left) code = 13;
                    else if (top && right) code = 14;
                    else if (bottom && left) code = 16;
                    else if (bottom && right) code = 17;
                    else if (left) code = 10;
                    else if (right) code = 11;
                    else if (top) code = 12;
                    else if (bottom) code = 15;
                    if (code != 0)
                    {
                        m.Result = (IntPtr)code;
                        return;
                    }
                }
            }
            base.WndProc(ref m);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.F5) { LoadDevicesAsync(); e.Handled = true; }
        }

        public void ToggleMaximizeChrome()
        {
            if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
            else
            {
                MaximizedBounds = Screen.FromControl(this).WorkingArea;
                WindowState = FormWindowState.Maximized;
            }
            if (_titleBar != null) LayoutAll();
        }

        // ------------------------------------------------------------------
        // Tray
        // ------------------------------------------------------------------

        private void BuildTray()
        {
            _tray = new NotifyIcon();
            try { _tray.Icon = Icon.ExtractAssociatedIcon(AppPaths.ExePath); }
            catch { _tray.Icon = SystemIcons.Application; }
            _tray.Text = AppTitle;

            _trayMenu = new ContextMenuStrip();
            _trayMenu.Renderer = new ToolStripProfessionalRenderer(new DarkMenuColorTable());
            _trayMenu.BackColor = Theme.Surface;
            _trayMenu.ForeColor = Theme.TextPrimary;

            ToolStripMenuItem miOpen = new ToolStripMenuItem("Open Neural Speak");
            _miOn = new ToolStripMenuItem("Turn on");
            _miOff = new ToolStripMenuItem("Turn off");
            ToolStripMenuItem miQuit = new ToolStripMenuItem("Quit Neural Speak");
            foreach (ToolStripItem it in new ToolStripItem[] { miOpen, _miOn, _miOff, miQuit })
                it.ForeColor = Theme.TextPrimary;
            miOpen.Click += delegate { ShowFromTray(); };
            _miOn.Click += delegate { StartBridge(); };
            _miOff.Click += delegate { _runner.Stop(); };
            miQuit.Click += delegate { QuitApp(); };

            _trayMenu.Items.Add(miOpen);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(_miOn);
            _trayMenu.Items.Add(_miOff);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(miQuit);

            _tray.ContextMenuStrip = _trayMenu;
            _tray.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) ShowFromTray();
            };
            _tray.Visible = true;
        }

        // ------------------------------------------------------------------
        // Lifecycle
        // ------------------------------------------------------------------

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            string pendingFlag = AppPaths.PendingSetupFlagPath;
            if (_shotPath == null && File.Exists(pendingFlag) && !CompletePendingSetupIfNeeded(pendingFlag))
            {
                _exiting = true;
                BeginInvoke(new Action(delegate { Close(); }));
                return;
            }

            LoadDevicesAsync();

            if (_showEvent != null)
            {
                Thread watcher = new Thread(delegate ()
                {
                    while (!_exiting)
                    {
                        try
                        {
                            if (_showEvent.WaitOne(300))
                            {
                                if (_exiting) break;
                                ShowFromTray();
                            }
                        }
                        catch { break; }
                    }
                });
                watcher.IsBackground = true;
                watcher.Start();
            }

            if (_shotPath == null && !_autoStart)
            {
                StartWindowFadeIn();
                Panel active = _activePage == 0 ? _pageGeneral : _activePage == 1 ? _pageVoice : _pageSound;
                StartPageSlide(active);
            }
            if (_autoStart)
            {
                HideToTray(true);
                StartBridge();
            }
            SyncRawMonitor();

            if (_shotPath != null)
            {
                System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
                timer.Interval = 2200;
                timer.Tick += delegate
                {
                    timer.Stop();
                    try { SaveScreenshot(_shotPath); } catch { }
                    _exiting = true;
                    _runner.Stop();
                    Close();
                };
                timer.Start();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_exiting && e.CloseReason != CloseReason.WindowsShutDown && e.CloseReason != CloseReason.ApplicationExitCall)
            {
                if (_fadeClosing)
                {
                    e.Cancel = true;
                    return;
                }
                BridgeState st = _runner.State;
                if (st == BridgeState.Running || st == BridgeState.Starting)
                {
                    e.Cancel = true;
                    HideToTray(false);
                    return;
                }
                e.Cancel = true;
                BeginCloseWithFade();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try
            {
                if (_tray != null) { _tray.Visible = false; _tray.Dispose(); _tray = null; }
            }
            catch { }
            try
            {
                _runner.Changed -= OnRunnerChanged;
                _runner.LevelChanged -= OnLevel;
                _raw.Changed -= OnRawChanged;
                _raw.LevelChanged -= OnLevel;
                if (_applyTimer != null) { _applyTimer.Stop(); _applyTimer.Dispose(); }
                if (_deviceRefreshTimer != null) { _deviceRefreshTimer.Stop(); _deviceRefreshTimer.Dispose(); }
                if (_windowFadeTimer != null) { _windowFadeTimer.Stop(); _windowFadeTimer.Dispose(); }
                if (_pageSlideTimer != null) { _pageSlideTimer.Stop(); _pageSlideTimer.Dispose(); }
                _raw.Dispose();
                _runner.Dispose();
            }
            catch { }
            base.OnFormClosed(e);
        }

        private Bitmap CaptureSnapshot()
        {
            try
            {
                if (!Visible || Width <= 10 || Height <= 10) return null;
                Bitmap bmp = new Bitmap(Width, Height);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    bool ok = false;
                    IntPtr hdc = g.GetHdc();
                    try { ok = PrintWindow(Handle, hdc, 2); }
                    finally { g.ReleaseHdc(hdc); }
                    if (!ok)
                    {
                        try { g.CopyFromScreen(PointToScreen(Point.Empty), Point.Empty, Size); }
                        catch { bmp.Dispose(); return null; }
                    }
                }
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        private void BeginFadeOut(Action after)
        {
            if (_fadingOut)
            {
                if (after != null) after();
                return;
            }
            Bitmap snapshot = null;
            try
            {
                if (Visible && WindowState != FormWindowState.Minimized) snapshot = CaptureSnapshot();
            }
            catch { }
            if (snapshot == null)
            {
                if (after != null) after();
                return;
            }
            _fadingOut = true;
            Rectangle bounds = Bounds;
            FadeOverlayForm overlay = new FadeOverlayForm(snapshot, bounds, 160);
            overlay.FadeCompleted += delegate
            {
                _fadingOut = false;
                try
                {
                    if (IsDisposed) return;
                    BeginInvoke(new Action(delegate
                    {
                        if (after != null) after();
                    }));
                }
                catch { }
            };
            try
            {
                overlay.Show();
                Hide();
            }
            catch
            {
                _fadingOut = false;
                try { overlay.Dispose(); } catch { }
                if (after != null) after();
            }
        }

        private void BeginCloseWithFade()
        {
            if (_fadeClosing) return;
            _fadeClosing = true;
            _exiting = true;
            try { _runner.Stop(); } catch { }
            try { _raw.Stop(); } catch { }
            BeginFadeOut(delegate
            {
                _fadeClosing = false;
                try { Close(); } catch { }
            });
        }

        private void HideToTray(bool silent)
        {
            Action finish = delegate
            {
                ShowInTaskbar = false;
                Hide();
                SyncRawMonitor();
                if (!silent && !_trayHintShown && _tray != null)
                {
                    _tray.ShowBalloonTip(2500, AppTitle,
                        "Still running in the tray so your voice stays ready. Right-click the tray icon to quit.",
                        ToolTipIcon.Info);
                    _trayHintShown = true;
                }
            };
            if (Visible && WindowState != FormWindowState.Minimized) BeginFadeOut(finish);
            else finish();
        }

        private void ShowFromTray()
        {
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(ShowFromTray)); } catch { }
                return;
            }
            if (_exiting || IsDisposed) return;
            ShowInTaskbar = true;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            SyncRawMonitor();
            Activate();
            BringToFront();
        }

        private void QuitApp()
        {
            if (_fadeClosing) return;
            _fadeClosing = true;
            _exiting = true;
            try { _runner.Stop(); } catch { }
            try { _raw.Stop(); } catch { }
            try { if (_tray != null) _tray.Visible = false; } catch { }
            BeginFadeOut(delegate
            {
                try { Close(); } catch { }
                try { Application.Exit(); } catch { }
            });
        }

        private void ScheduleDeviceRefresh()
        {
            _lastDeviceChange = DateTime.UtcNow;
            if (_deviceRefreshTimer == null)
            {
                _deviceRefreshTimer = new System.Windows.Forms.Timer();
                _deviceRefreshTimer.Interval = 1200;
                _deviceRefreshTimer.Tick += delegate
                {
                    if ((DateTime.UtcNow - _lastDeviceChange).TotalMilliseconds < 900) return;
                    _deviceRefreshTimer.Stop();
                    LoadDevicesAsync();
                    System.Windows.Forms.Timer later = new System.Windows.Forms.Timer();
                    later.Interval = 2500;
                    later.Tick += delegate
                    {
                        later.Stop();
                        later.Dispose();
                        if (!_exiting && !IsDisposed) LoadDevicesAsync();
                    };
                    later.Start();
                };
            }
            _deviceRefreshTimer.Stop();
            _deviceRefreshTimer.Start();
        }

        // ------------------------------------------------------------------
        // Pending setup + devices
        // ------------------------------------------------------------------

        private bool CompletePendingSetupIfNeeded(string flagPath)
        {
            try
            {
                DeviceListResult res = DeviceList.Query(20000);
                string cable = res.Ok ? CableTuner.PickCableOutput(res.Outputs) : null;
                if (string.IsNullOrEmpty(cable))
                {
                    if (!_autoStart)
                    {
                        MessageBox.Show(this,
                            "Setup isn't finished yet because the VB-CABLE virtual audio cable wasn't found.\n\n" +
                            "Open Downloads\\VBCABLE_Driver_Pack46, double-click VBCABLE_Setup_x64.exe, click Install Driver, " +
                            "reboot Windows, then open Neural Speak again.",
                            AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    return false;
                }

                _settings.OutputDevice = cable;
                try { _settings.Save(AppPaths.SettingsPath); } catch { }

                if (!CableTuner.IsOptimized(cable) &&
                    Environment.GetEnvironmentVariable("NEURALSPEAK_TEST_SKIP_TUNE") != "1")
                {
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo
                        {
                            FileName = AppPaths.ExePath,
                            Arguments = "--tune-cable \"" + cable + "\"",
                            UseShellExecute = true,
                            Verb = "runas",
                            WindowStyle = ProcessWindowStyle.Hidden,
                        };
                        using (Process p = Process.Start(psi))
                        {
                            if (p != null && !p.WaitForExit(15000))
                            {
                                try { p.Kill(); } catch { }
                            }
                        }
                    }
                    catch { }
                }

                try { File.Delete(flagPath); } catch { }
                return true;
            }
            catch
            {
                return true;
            }
        }

        private void LoadDevicesAsync()
        {
            Task.Run(() => DeviceList.Query(20000)).ContinueWith(delegate (Task<DeviceListResult> t)
            {
                if (IsDisposed) return;
                DeviceListResult res = (t.Status == TaskStatus.RanToCompletion && t.Result != null)
                    ? t.Result
                    : new DeviceListResult { Error = "Device query failed." };
                try { BeginInvoke(new Action(() => ApplyDevices(res))); } catch { }
            });
        }

        private void ApplyDevices(DeviceListResult res)
        {
            if (IsDisposed) return;
            _deviceError = res.Ok ? null : res.Error;

            string curInput = _cmbInput.SelectedItem as string;
            if (string.IsNullOrEmpty(curInput)) curInput = _settings.InputDevice;
            string curOutput = _cmbOutput.SelectedItem as string;
            if (string.IsNullOrEmpty(curOutput)) curOutput = _settings.OutputDevice;
            string curListen = _cmbListen.SelectedItem as string;
            if (curListen == null)
                curListen = string.IsNullOrEmpty(_settings.ListenDevice) ? ListenAutoItem : _settings.ListenDevice;

            _loading = true;
            _cmbInput.Items.Clear();
            _cmbOutput.Items.Clear();
            string[] inputs = (res.Ok && res.Inputs.Length > 0) ? res.Inputs : new string[] { curInput };
            string[] outputs = (res.Ok && res.Outputs.Length > 0) ? res.Outputs : new string[] { curOutput };
            foreach (string s in inputs) _cmbInput.Items.Add(s);
            foreach (string s in outputs) _cmbOutput.Items.Add(s);
            SelectDevice(_cmbInput, curInput);
            SelectDevice(_cmbOutput, curOutput);

            _cmbListen.Items.Clear();
            _cmbListen.Items.Add(ListenAutoItem);
            foreach (string s in outputs) _cmbListen.Items.Add(s);
            if (curListen == ListenAutoItem) _cmbListen.SelectedItem = ListenAutoItem;
            else SelectDevice(_cmbListen, curListen);
            _loading = false;
            UpdateCableHint();
            UpdateUi();
        }

        private static void SelectDevice(DarkCombo cmb, string name)
        {
            if (!cmb.Items.Contains(name)) cmb.Items.Add(name);
            cmb.SelectedItem = name;
        }

        private static void SelectTextItem(DarkCombo cmb, string text)
        {
            for (int i = 0; i < cmb.Items.Count; i++)
            {
                object o = cmb.Items[i];
                if (o != null && string.Equals(o.ToString(), text, StringComparison.OrdinalIgnoreCase))
                {
                    cmb.SelectedIndex = i;
                    return;
                }
            }
        }

        // ------------------------------------------------------------------
        // Settings <-> UI
        // ------------------------------------------------------------------

        private void ApplySettingsToUi()
        {
            _loading = true;
            int modelIndex = 0;
            for (int i = 0; i < Models.All.Length; i++)
                if (Models.All[i].Id == _settings.Model) { modelIndex = i; break; }
            _cmbMode.SelectedIndex = modelIndex;
            _settings.Model = Models.All[modelIndex].Id;
            UpdateModeRow();

            _cmbPreset.Items.Clear();
            foreach (VoicePreset p in VoicePresets.All) _cmbPreset.Items.Add(p.Name);
            _cmbPreset.Items.Add(VoicePresets.CustomName);
            SelectTextItem(_cmbPreset, VoicePresets.NameFor(_settings.VoicePreset));

            _tglTuning.Checked = _settings.TuningEnabled;
            _knobBass.Value = _settings.BassDb;
            _knobTreble.Value = _settings.TrebleDb;
            _knobPitch.Value = _settings.PitchSemitones;
            _knobBoost.Value = Math.Max(0.0, Math.Min(30.0, _settings.GainDb));
            _tglListen.Checked = _settings.Listen;
            _tglAuto.Checked = AutoStart.IsEnabled();
            _loading = false;
            UpdateModeRow();
            UpdateCableHint();
        }

        private void UpdateModeRow()
        {
            ModelOption mo = _cmbMode.SelectedItem as ModelOption;
            if (_rowMode != null)
            {
                _rowMode.Subtitle = mo != null ? mo.LevelText : "How much background noise to remove.";
                _rowMode.Invalidate();
            }
            _tip.SetToolTip(_cmbMode, mo != null ? mo.Note : "");
            _tip.SetToolTip(_rowMode, mo != null ? mo.Note : "");
        }

        private void PullSettingsFromUi()
        {
            ModelOption mo = _cmbMode.SelectedItem as ModelOption;
            if (mo != null) _settings.Model = mo.Id;
            string si = _cmbInput.SelectedItem as string;
            if (!string.IsNullOrEmpty(si)) _settings.InputDevice = si;
            string so = _cmbOutput.SelectedItem as string;
            if (!string.IsNullOrEmpty(so)) _settings.OutputDevice = so;
            _settings.Listen = _tglListen.Checked;
            string sl = _cmbListen.SelectedItem as string;
            if (!string.IsNullOrEmpty(sl)) _settings.ListenDevice = (sl == ListenAutoItem) ? "" : sl;
            _settings.GainDb = _knobBoost.Value;
            _settings.BassDb = _knobBass.Value;
            _settings.TrebleDb = _knobTreble.Value;
            _settings.PitchSemitones = _knobPitch.Value;
            _settings.TuningEnabled = _tglTuning.Checked;
            string pname = _cmbPreset.SelectedItem as string;
            if (!string.IsNullOrEmpty(pname)) _settings.VoicePreset = VoicePresets.KeyForName(pname);
        }

        private void UpdateTuningEnabledUi()
        {
            bool on = _tglTuning.Checked;
            _knobBass.Enabled = on;
            _knobTreble.Enabled = on;
            _knobPitch.Enabled = on;
            _cmbPreset.Enabled = on;
            _rowPreset.TitleColor = on ? (Color?)null : Theme.TextMuted;
            _rowPreset.SubtitleColor = on ? (Color?)null : Theme.TextDisabled;
            _rowPreset.Invalidate();
            _lblTuningHint.Text = on
                ? "Drag a knob up or down, scroll over it, or use the arrow keys. Double-click a knob to reset it."
                : "Voice tuning is off — turn on “Tune my voice” to use these knobs.";
            _knobBass.Invalidate();
            _knobTreble.Invalidate();
            _knobPitch.Invalidate();
        }

        // ------------------------------------------------------------------
        // Event handlers
        // ------------------------------------------------------------------

        private void OnGeneralSettingChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            PullSettingsFromUi();
            try { _settings.Save(AppPaths.SettingsPath); } catch { }
            UpdateModeRow();
            RestartOrApply(false);
        }

        private void OnListenToggleChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            _settings.Listen = _tglListen.Checked;
            try { _settings.Save(AppPaths.SettingsPath); } catch { }
            RestartOrApply(true);
        }

        private void OnListenDeviceChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            string sl = _cmbListen.SelectedItem as string;
            if (!string.IsNullOrEmpty(sl)) _settings.ListenDevice = (sl == ListenAutoItem) ? "" : sl;
            try { _settings.Save(AppPaths.SettingsPath); } catch { }
            RestartOrApply(true);
        }

        private void OnAutoStartChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            try
            {
                AutoStart.Set(_tglAuto.Checked, AppPaths.ExePath);
                bool now = AutoStart.IsEnabled();
                if (now != _tglAuto.Checked) throw new Exception("The registry value did not stick.");
            }
            catch (Exception ex)
            {
                _loading = true;
                _tglAuto.Checked = AutoStart.IsEnabled();
                _loading = false;
                MessageBox.Show(this, "Could not update the Windows startup setting.\n\n" + ex.Message,
                    AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnTuningToggleChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            _settings.TuningEnabled = _tglTuning.Checked;
            try { _settings.Save(AppPaths.SettingsPath); } catch { }
            UpdateTuningEnabledUi();
            RestartOrApply(false);
        }

        private void OnPresetChanged(object sender, EventArgs e)
        {
            if (_loading || _syncingTuning) return;
            string name = _cmbPreset.SelectedItem as string;
            string key = VoicePresets.KeyForName(name);
            _settings.VoicePreset = key;
            if (key == VoicePresets.CustomKey)
            {
                try { _settings.Save(AppPaths.SettingsPath); } catch { }
                return;
            }
            VoicePreset p = VoicePresets.Find(key);
            if (p == null) return;
            _syncingTuning = true;
            _loading = true;
            _settings.TuningEnabled = true;
            _tglTuning.Checked = true;
            _settings.BassDb = p.BassDb;
            _settings.TrebleDb = p.TrebleDb;
            _settings.PitchSemitones = p.PitchSemitones;
            _knobBass.Value = p.BassDb;
            _knobTreble.Value = p.TrebleDb;
            _knobPitch.Value = p.PitchSemitones;
            _loading = false;
            _syncingTuning = false;
            try { _settings.Save(AppPaths.SettingsPath); } catch { }
            UpdateTuningEnabledUi();
            RestartOrApply(false);
        }

        private void OnTuningKnobChanged(object sender, EventArgs e)
        {
            if (_loading || _syncingTuning) return;
            _settings.BassDb = _knobBass.Value;
            _settings.TrebleDb = _knobTreble.Value;
            _settings.PitchSemitones = _knobPitch.Value;
            _settings.VoicePreset = VoicePresets.CustomKey;
            string cur = _cmbPreset.SelectedItem as string;
            if (cur != VoicePresets.CustomName)
            {
                _loading = true;
                SelectTextItem(_cmbPreset, VoicePresets.CustomName);
                _loading = false;
            }
            try { _settings.Save(AppPaths.SettingsPath); } catch { }
            ScheduleBridgeRestart();
        }

        private void OnGainChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            _settings.GainDb = _knobBoost.Value;
            try { _settings.Save(AppPaths.SettingsPath); } catch { }
            if (_runner.State == BridgeState.Running || _runner.State == BridgeState.Starting)
            {
                ScheduleBridgeRestart();
            }
            else
            {
                SyncRawMonitor();
                UpdateUi();
            }
        }

        private void ScheduleBridgeRestart()
        {
            if (_applyTimer == null)
            {
                _applyTimer = new System.Windows.Forms.Timer();
                _applyTimer.Interval = 450;
                _applyTimer.Tick += delegate { ApplyTimerTick(this, EventArgs.Empty); };
            }
            _applyTimer.Stop();
            _applyTimer.Start();
        }

        private void ApplyTimerTick(object sender, EventArgs e)
        {
            _applyTimer.Stop();
            if (_runner.State == BridgeState.Running || _runner.State == BridgeState.Starting)
            {
                _runner.Stop();
                StartBridge();
            }
        }

        private void RestartOrApply(bool affectsRaw)
        {
            if (_runner.State == BridgeState.Running || _runner.State == BridgeState.Starting)
            {
                _runner.Stop();
                StartBridge();
            }
            else
            {
                if (affectsRaw) SyncRawMonitor();
                UpdateUi();
            }
        }

        private void OnLevel(double rmsIn, double rmsOut)
        {
            if (_exiting || IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(delegate { if (_meter != null) _meter.PushRms(rmsIn); })); } catch { }
        }

        private void OnRawChanged()
        {
            if (_exiting || IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    UpdateUi();
                    UpdateMeterActive();
                }));
            }
            catch { }
        }

        private void UpdateMeterActive()
        {
            if (_meter == null) return;
            _meter.Active = _runner.State == BridgeState.Running || (_raw != null && _raw.IsRunning);
        }

        private void SyncRawMonitor()
        {
            if (_raw == null) return;
            bool desired = _shotPath == null && !_exiting && Visible && _tglListen != null && _tglListen.Checked
                && _runner.State == BridgeState.Stopped;
            if (!desired)
            {
                _raw.Stop();
                UpdateMeterActive();
                return;
            }
            string key = (_settings.InputDevice ?? "") + "|" + (_settings.ListenDevice ?? "") + "|" +
                _settings.GainDb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            if (_raw.IsRunning && key == _rawKey)
            {
                UpdateMeterActive();
                return;
            }
            _raw.Stop();
            _rawKey = key;
            _raw.Start(_settings, AppPaths.SettingsPath);
            UpdateMeterActive();
            if (!_raw.IsRunning && !string.IsNullOrEmpty(_raw.LastError))
                _deviceError = "Listen: " + _raw.LastError;
        }

        private static string MirrorCableName(string outputName)
        {
            if (string.IsNullOrEmpty(outputName)) return null;
            int idx = outputName.IndexOf(" Input (", StringComparison.Ordinal);
            if (idx < 0) return null;
            return outputName.Substring(0, idx) + " Output (" + outputName.Substring(idx + " Input (".Length);
        }

        private void UpdateCableHint()
        {
            if (_rowHowTo == null) return;
            string outName = _cmbOutput != null ? (_cmbOutput.SelectedItem as string) : null;
            if (string.IsNullOrEmpty(outName)) outName = _settings.OutputDevice;
            string partner = MirrorCableName(outName);
            if (!string.IsNullOrEmpty(partner))
            {
                int paren = partner.IndexOf(" (", StringComparison.Ordinal);
                string shortName = paren > 0 ? partner.Substring(0, paren) : partner;
                if (_pillUse != null) { _pillUse.Text = shortName; _pillUse.Invalidate(); }
                _rowHowTo.Subtitle = "In Discord, Zoom, Google Meet, Teams or any app — choose “" + shortName + "”.";
            }
            else
            {
                if (_pillUse != null) { _pillUse.Text = "CABLE Output"; _pillUse.Invalidate(); }
                _rowHowTo.Subtitle = "Pick the cable’s Output as your microphone in any app.";
            }
            _rowHowTo.Invalidate();
        }

        // ------------------------------------------------------------------
        // Bridge control
        // ------------------------------------------------------------------

        private void StartBridge()
        {
            if (_exiting) return;
            _raw.Stop();
            UpdateMeterActive();
            PullSettingsFromUi();
            try { _settings.Save(AppPaths.SettingsPath); } catch { }
            if (_meter != null) _meter.Reset();
            _runner.Start(_settings, AppPaths.SettingsPath);
        }

        private void OnRunnerChanged()
        {
            if (_exiting || IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    UpdateUi();
                    if (_runner.State == BridgeState.Stopped) SyncRawMonitor();
                }));
            }
            catch { }
        }

        private void UpdateUi()
        {
            if (IsDisposed) return;
            BridgeState st = _runner.State;
            if (st != BridgeState.Stopped && _raw != null && _raw.IsRunning) _raw.Stop();

            string title, sub, btnText, errorText = "";
            Color accent;
            IconKind statusIcon;
            bool btnEnabled = true;

            switch (st)
            {
                case BridgeState.Starting:
                    title = "Starting…";
                    sub = "Getting your voice ready.";
                    accent = Theme.Amber; statusIcon = IconKind.Activity;
                    btnText = "Please wait"; btnEnabled = false;
                    break;
                case BridgeState.Running:
                    title = "Enabled";
                    sub = "Ready for any app — pick the cable output as your mic.";
                    accent = Theme.Green; statusIcon = IconKind.Check;
                    btnText = "Disable";
                    break;
                case BridgeState.Error:
                    title = "Needs attention";
                    sub = "Check the message below, then try again.";
                    accent = Theme.Red; statusIcon = IconKind.Alert;
                    btnText = "Try again";
                    errorText = _runner.LastError ?? _runner.Detail ?? "";
                    break;
                default:
                    title = "Off";
                    sub = "Turn it on when you want a clearer voice.";
                    accent = Theme.TextMuted; statusIcon = IconKind.Power;
                    btnText = "Enable";
                    if (_deviceError != null) errorText = _deviceError;
                    break;
            }

            bool rawActive = st == BridgeState.Stopped && _raw != null && _raw.IsRunning;
            if (rawActive)
            {
                sub = "Off — listening to your raw microphone.";
                accent = Theme.TextSecondary;
                statusIcon = IconKind.Headphones;
            }
            if (st == BridgeState.Stopped && _raw != null && !_raw.IsRunning && !string.IsNullOrEmpty(_raw.LastError))
                errorText = "Listen: " + _raw.LastError;

            if (_statusCard != null) _statusCard.UpdateState(title, sub, statusIcon, accent, btnText, btnEnabled);
            if (_meter != null) _meter.Active = (st == BridgeState.Running) || rawActive;
            if (_lblError != null)
            {
                _lblError.Text = errorText;
                _lblError.Visible = !string.IsNullOrWhiteSpace(errorText);
            }
            string statusTip = st == BridgeState.Running ? _runner.Detail : errorText;
            if (rawActive) statusTip = "Stopped — the raw microphone is playing on the Listen device.";
            _tip.SetToolTip(_statusCard, statusTip ?? "");
            _tip.SetToolTip(_lblError, errorText ?? "");

            if (_tray != null)
            {
                string suffix = st == BridgeState.Running ? "on"
                    : st == BridgeState.Starting ? "starting"
                    : st == BridgeState.Error ? "needs attention" : "off";
                string t = AppTitle + " — " + suffix;
                _tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;
            }
            bool active = st == BridgeState.Running || st == BridgeState.Starting;
            if (_miOn != null) _miOn.Enabled = !active;
            if (_miOff != null) _miOff.Enabled = active;
        }

        private void SaveScreenshot(string path)
        {
            using (Bitmap bmp = new Bitmap(Width, Height))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc();
                    try { PrintWindow(Handle, hdc, 2); }
                    finally { g.ReleaseHdc(hdc); }
                }
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
}
