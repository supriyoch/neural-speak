# Neural Speak

A super clean control panel for a clearer microphone.

Neural Speak removes background noise from your microphone, lets you shape how your voice sounds, and sends the clean result to Discord, Zoom, Google Meet, or any other app that uses your microphone — all from one simple dark window.

| General | Voice |
| --- | --- |
| ![Neural Speak — General page](docs/screenshot.png) | ![Neural Speak — Voice page](docs/voice.png) |

| Sound | Setup — downloading voice models |
| --- | --- |
| ![Neural Speak — Sound page](docs/sound.png) | ![Neural Speak setup — loading](docs/setup-loading.png) |

| Setup — one last step | Setup — ready to use |
| --- | --- |
| ![Neural Speak setup — instructions](docs/setup-instructions.png) | ![Neural Speak setup — ready](docs/setup-ready.png) |

The interface uses a dark near-black palette (#080808 sidebar, #161616 main
surface, subtle gray cards/borders, white text, and muted line status icons)
with a left sidebar and grouped card rows.

The app uses subtle motion throughout: the window fades in when opened, pages
slide in gently when switching, sidebar highlights and toggle switches animate,
and the rotary knobs glide to new values.

The app icon/logo is a black rounded square containing a white circle ring
with a solid white vertical rounded rectangle (microphone capsule) inside:
`assets/neural-speak-logo.svg` (vector), `assets/neural-speak-logo.png`
(512 px preview) and `app.ico` (multi-size Windows icon generated from the
same design by `scripts/make_icon.py`).

## Pages

Double-click **Neural Speak** on the desktop (or `NeuralSpeak.exe`). The
window has a custom dark title bar with the app icon/name at top left and
**– / □ / ×** at top right; edges can be dragged to resize.

The left sidebar switches between three pages with small line icons
(**General**, **Voice**, **Sound**):

### General
- **Status card** — line status icon + plain state (**Off**, **Starting…**, **Enabled**,
  **Needs attention**), short explanation, and an **Enable / Disable /
  Try again** button (this is the old Start/Stop bridge control).
- **Mode** — what used to be the model selector. All six modes are downloaded
  by the installer automatically, so just pick a level:
  **Lightest**, **Light**, **Medium**, **High**, **Studio**, **Studio Max**
  with a one-line description under the row. No technical jargon.
- **Microphone** — the input device you speak into.
- **Virtual microphone** — the output device apps use as their mic.
- **Open when Windows starts** — starts quietly in the tray at sign-in and
  turns your voice on (`HKCU\...\Run` value `Neural Speak`).
- **Discord tip** — “Switch to Studio mode in Discord for zero-processing
  clear audio.”

### Voice (voice tuning)
- **Tune my voice** toggle — turns the Bass, Treble and Pitch knobs (and the
  preset selector) on or off. When off, the knobs are visibly dimmed and have
  no effect; the bridge bypasses them.
- **Preset** — plain starting points:
  - **Natural** — bass 0, treble 0, pitch 0
  - **Rich voice** — bass +4, treble +1, pitch 0 (warmer/fuller)
  - **Warm** — bass +3, treble -1, pitch 0
  - **Clear** — bass 0, treble +4, pitch 0
  - **Bright** — bass -1, treble +3, pitch 0
  - Presets never change Pitch; it always starts at 0 and stays adjustable by
    hand if you want it.
  - **Custom** — shown automatically after you move a knob by hand (selecting
    a preset automatically switches tuning on and updates the knobs).
- **Bass / Treble / Pitch knobs** — large rotary knobs with icons, titles,
  descriptions and signed values. Bass and Treble range -6…+6 (1-step), Pitch
  ranges -5…+5 semitones. Drag up/down, scroll, arrow keys, Home resets to 0,
  End max; double-click resets a knob to 0. Changes save immediately and apply
  to a running bridge after a short pause.

### Sound
- **Hear yourself** toggle (the old Listen toggle) and **Play through**
  dropdown (system default or a specific device, e.g. headphones). While the
  bridge is stopped and Hear yourself is on, a raw monitor
  (`bridge.py --raw-listen`) plays the unprocessed mic (with Mic boost only) so
  you can compare raw vs. enhanced by enabling/disabling the app.
- **Levels** card — **Mic boost** rotary knob (0–30, “Off” at 0; pre-model mic
  gain) and **Mic level** strip (live scrolling bars when voice reaches the
  app after boost).
- **In other apps** — shows which cable output to pick as the microphone in
  Discord or any app (mirrors the selected virtual microphone name, e.g.
  `CABLE-C Output`).
- **Troubleshooting → Activity log** — **Open log** opens `bridge.log`.
- **In other apps** — a dedicated card (also above the Discord tip on General)
  shows the exact microphone name apps should select in a rounded pill — e.g.
  **CABLE-C Output** — with the subtitle “Discord · Zoom · Google Meet · Teams
  or any app — choose “CABLE-C Output”.” The General card says “Select this
  microphone in other apps — Discord · Zoom · Google Meet · Teams — or any other
  app.” The pill updates automatically whenever the **Virtual microphone**
  device changes.

### Modes list
There is no separate Modes page in the app: installed modes are not shown or
managed by the user. The installer downloads all six, and the **Mode**
dropdown in General is all that's needed.

Other behaviours: **Launch with Windows** writes the `Neural Speak` Run value
and migrates the old `DPDFNet Mic` value; closing while enabled hides to tray
with a quick fade-out and a **single left-click on the tray icon reopens the
app** (right-click -> **Open Neural Speak / Turn on / Turn off / Quit Neural
Speak**); closing while stopped fades out and exits cleanly; device lists
refresh on Windows device-change notifications and **F5**; the footer quit
button is in the sidebar bottom next to `v1.2`.

## Modes

| Mode | Internal file | Size | Plain description |
| --- | --- | --- | --- |
| Lightest | `baseline` | 8.3 MB | Gentle cleanup — best for quiet rooms. |
| Light | `dpdfnet2` | 9.7 MB | Light cleanup — good for everyday calls. |
| Medium | `dpdfnet4` | 11.1 MB | Medium cleanup — cuts more background noise. |
| High | `dpdfnet8` | 13.9 MB | High cleanup — best for noisy surroundings. |
| Studio | `dpdfnet2_48khz_hr` | 10.0 MB | Full, natural voice — recommended (default). |
| Studio Max | `dpdfnet8_48khz_hr` | 14.2 MB | Strongest cleanup with a full, natural voice. |

Technical notes: 16 kHz models are resampled to/from 48 kHz with stateful
`soxr.ResampleStream` (0 dropped blocks). Input sample rate is auto-negotiated
(48 kHz → device default → 44.1/32/24/16/96/88.2/192/8 kHz) and resampled to
48 kHz automatically; if a device rejects every common rate the app shows a
plain-language error explaining how to set 48 000 Hz in Windows Sound settings
or pick another device.

Voice shaping (after the model, only when **Tune my voice** is on):
- Bass / Treble: RBJ shelving biquads (150 Hz low shelf, 4 kHz high shelf)
  converted to short streaming FIR filters, block-convolved with history —
  pure NumPy, works in the bundled runtime without SciPy.
- Pitch: two-head equal-power crossfaded delay-line pitch shifter (±5
  semitones; adds ~20 ms latency; bypassed at 0).
- `bridge.py` prints `Tuning: off` / `Tuning: on (bass +4, treble +1, pitch -1)`
  (or `on (neutral)`) in the log.

## Settings file

`settings.json` next to the exe is shared by the app and `bridge.py`:

```json
{
  "model": "dpdfnet2_48khz_hr",
  "input_device": "Microphone (USB PnP Audio Device)",
  "output_device": "CABLE Input (VB-Audio Virtual Cable)",
  "listen": false,
  "listen_device": "",
  "gain_db": 0,
  "bass_db": 0,
  "treble_db": 0,
  "pitch_semitones": 0,
  "tuning_enabled": true,
  "voice_preset": "natural"
}
```

`model` is still the internal mode id. `gain_db` = Mic boost 0–30; `bass_db` /
`treble_db` -6…+6; `pitch_semitones` -5…+5; `tuning_enabled` is the Tune my
voice toggle; `voice_preset` is `natural`, `rich_voice`, `warm`, `clear`,
`bright` or `custom`. Older settings files without the tuning keys load with
neutral defaults; legacy `"gain": true` still reads as +20 dB.
`listen_device` empty means System default (Windows).

`bridge.py` also still works from a console (`python bridge.py`) and reads the
same settings file; `start-bridge-console.cmd` is kept as a debugging fallback.

## One-click setup (send to someone)

`dist\NeuralSpeakSetup.exe` is a single self-contained installer (~45.7 MB):
the app, `bridge.py`, a private embedded Python runtime with dpdfnet +
onnxruntime, and the mode downloader all in one file.

The wizard uses the same monochrome palette as the app (#080808 window,
#161616 rounded card, white text, muted gray hints), fades in when opened and
runs completely by itself — **no tick boxes, no choices**:

1. Shows a rotating loading spinner with **“Downloading voice models”** and a
   percentage (plus a smooth progress bar), while it unpacks the app + runtime
   to `%LOCALAPPDATA%\Programs\NeuralSpeak` and downloads **all six modes**
   (~67 MB total) into `%LOCALAPPDATA%\dpdfnet\models` (shared cache). No
   Python install is needed.
2. Detects the default microphone and the VB-Audio virtual cable, applies the
   low-latency VB-CABLE setting (internal latency `1536` samples ≈ 32 ms at
   48 kHz instead of 7168, via `HKLM\SOFTWARE\VB-Audio\Cable` + device restart),
   and writes `settings.json` preconfigured; creates one **Neural Speak**
   desktop shortcut, a Start Menu shortcut, and an Add/Remove Programs entry
   with an uninstaller (`uninstall.ps1` deletes the app, shortcuts, autostart,
   registry entry and model cache).
3. **Automatic VB-CABLE download:** if VB-CABLE by VB-Audio Software
   (donationware) is not on that PC, the installer itself downloads the
   official unmodified pack to `Downloads`, unzips it to
   `Downloads\VBCABLE_Driver_Pack46`, deletes the zip, opens Explorer with
   `VBCABLE_Setup_x64.exe` selected, and writes a small `setup-pending.flag`
   next to the installed app. VB-Audio's licence allows distributing the pack
   as-is but not integrating its driver installation into another installer,
   so the user still runs VB-CABLE's own setup.
4. Then a clean instruction screen fades in — **“One last step”** — with the
   clear numbered list:
   1. Double-click `VBCABLE_Setup_x64.exe` in the window that just opened.
   2. Click Yes, then click Install Driver.
   3. Restart your PC.
   4. Open Neural Speak from the Desktop — setup finishes automatically.

   Buttons are **Done** and **Open folder** (re-opens the VB-CABLE folder if
   it was closed). On restart, **there is no separate finish icon**: opening
   the same single Neural Speak desktop icon makes the app notice the pending
   flag, find the cable, point settings at it, apply the low-latency VB-CABLE
   setting, clear the flag, and open normally ready to use. If the cable still
   isn't found, a simple dialog explains to run `VBCABLE_Setup_x64.exe`,
   reboot and open Neural Speak again.
5. If the cable is already installed, no VB-CABLE download is needed: the card
   cross-fades to **“You're all set”** with three checks (app installed, all
   voice modes downloaded, virtual microphone ready) and **Launch Neural
   Speak** / **Close** buttons.

The installer UI lives in `setup\src\SetupForm.cs` and `setup\src\SetupUi.cs`
(`LoadingSpinner`, `ProgressBarDark`, `FadeInPanel`, `SetupCard`, `SetupClose`).
`--shot <png> --shot-state loading|instructions|ready` renders each state for
visual checks without installing.

## Files

- `NeuralSpeak.exe` — the app (.NET Framework 4.x, compiled with Roslyn csc).
- `src/` — app-specific WinForms source; `src/app.manifest` — DPI awareness.
  - `MainForm.cs` — sidebar/card UI (General, Voice, Sound with fade/slide
    animations), tuning, tray, bridge/raw monitor wiring, pending-setup finish.
  - `DashboardControls.cs` — animated `NavButton`, `PaletteToggle`, `CardBox`,
    `SettingRow`, `PillLabel`, `StatusCard`, `ToneKnob`.
  - `Dropdown.cs` — `DarkCombo` and its `ComboPopup` list.
  - `MenuRenderer.cs` — dark tray menu colour table.
  - `LevelMeter.cs` — scrolling live mic-level meter.
  - `Chrome.cs` — custom title bar and window buttons.
  - `VoicePresets.cs`, `BridgeRunner.cs`, `RawMonitor.cs`, `DeviceList.cs`,
    `CableTuner.cs`, `SelfTest.cs`, `AutoStart.cs`, `AppPaths.cs`, `Program.cs`.
- `shared/` — compiled into both the app and the installer:
  - `Theme.cs` — palette constants and the vector `IconPainter`/`IconKind` set.
  - `FlatButton.cs` — rounded button used by the app and setup UI.
  - `Models.cs` — six-mode catalogue (plain names, descriptions, sizes).
  - `Settings.cs` — settings.json load/save (shared with `bridge.py`).
  - `ModelStore.cs` — local model cache path and downloader.
- `setup/` — one-click installer source (`src/SetupProgram.cs`,
  `src/SetupForm.cs`, `src/SetupInstaller.cs`, `src/SetupUi.cs`, manifests),
  embedded payload (`payload/`), test/release builds (`dist/`) and
  `build-setup.sh`.
- `app.ico`, `assets/neural-speak-logo.svg`, `assets/neural-speak-logo.png`,
  `icon-preview.png`; `scripts/make_icon.py` regenerates `app.ico` and the
  preview (`python scripts/make_icon.py`, system python with Pillow).
- `bridge.py`, `settings.json`, `bridge.log` — audio bridge, settings, log.
- `build.cmd` — rebuild `NeuralSpeak.exe`; `setup/build-setup.sh` — rebuild app,
  payload and both installers.
- `dist/NeuralSpeakSetup.exe` — the one-click installer to share.
- `NeuralSpeak.exe --selftest` — headless checks (paths, modes, devices,
  settings round-trip incl. voice tuning, autostart, live bridge/listen/raw
  monitor, tuning applied). Result in `app-cli.log`; exit code 0 = PASS.
  `--shot <png> [--shot-page general|voice|sound]` captures static page
  screenshots for visual checks.

The dev Python environment is set with `DPDFNET_PYTHON` when running from this
folder (it should provide dpdfnet, sounddevice, soundfile, numpy, onnxruntime
and soxr). Installed copies use their own `runtime\python.exe` next to the exe
instead.

## Building from source

- Prebuilt binaries (`NeuralSpeak.exe`, the installers, `setup/payload/` and
  `setup/build/`) are build outputs and are not committed to the repository.
- `build.cmd` compiles the app; `setup/build-setup.sh` compiles the app, embeds
  the payload and produces `dist/NeuralSpeakSetup.exe` plus the test installer.
- The embedded portable Python runtime must be present at
  `setup/payload/runtime.zip` before running `setup/build-setup.sh`
  (it is a large binary artifact, built separately from the Python runtime
  with dpdfnet, onnxruntime and soxr).
