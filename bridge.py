"""DPDFNet live microphone bridge.

Captures the chosen microphone, enhances it with DPDFNet and plays the result
to the chosen output (CABLE-C Input by default).  Select CABLE-C Output as the
microphone in the calling application.

Optional Listen mode duplicates the enhanced audio to a playback device (the
Windows default output unless listen_device names one) so the result can be
auditioned while testing models.  Use headphones to avoid feedback.

Settings live in settings.json next to this file (or --config PATH):
    {"model": "dpdfnet2_48khz_hr",
     "input_device": "Microphone (USB PnP Audio Device)",
     "output_device": "CABLE Input (VB-Audio Virtual Cable)",
     "listen": false,
     "listen_device": "",
     "gain_db": 0}

Use --list-devices to print the available WASAPI endpoints as JSON.

--raw-listen bypasses the model entirely while the bridge is stopped: it
captures the chosen microphone (with the configured gain) and plays it
straight to the Listen device so the raw input can be auditioned.
"""
from __future__ import annotations

import argparse
import contextlib
import json
import os
import queue
import sys
import threading
import time
import traceback
from pathlib import Path

import numpy as np
import sounddevice as sd

BASE_DIR = Path(__file__).resolve().parent
DEFAULT_CONFIG = BASE_DIR / "settings.json"
RATE = 48000
BLOCK = 480  # 10 ms at 48 kHz; one model hop

DEFAULTS = {
    "model": "dpdfnet2_48khz_hr",
    "input_device": "Microphone (USB PnP Audio Device)",
    "output_device": "CABLE Input (VB-Audio Virtual Cable)",
    "listen": False,
    "listen_device": "",
    "gain_db": 0.0,
    "bass_db": 0.0,
    "treble_db": 0.0,
    "pitch_semitones": 0.0,
    "tuning_enabled": True,
    "voice_preset": "natural",
}

GAIN_MAX_DB = 30.0
BASS_LIMIT_DB = 6.0
TREBLE_LIMIT_DB = 6.0
PITCH_LIMIT_SEMITONES = 5.0
NUMERIC_RANGES = {
    "gain_db": (0.0, GAIN_MAX_DB),
    "bass_db": (-BASS_LIMIT_DB, BASS_LIMIT_DB),
    "treble_db": (-TREBLE_LIMIT_DB, TREBLE_LIMIT_DB),
    "pitch_semitones": (-PITCH_LIMIT_SEMITONES, PITCH_LIMIT_SEMITONES),
}


class FirProcessor:
    """Streaming FIR filter (keeps just enough history for seamless 10 ms blocks)."""

    def __init__(self, taps):
        self.taps = np.asarray(taps, dtype=np.float32)
        self.hist = np.zeros(max(0, len(self.taps) - 1), dtype=np.float32)

    def process(self, x):
        x = np.asarray(x, dtype=np.float32)
        if len(x) == 0 or len(self.taps) == 0:
            return x
        full = np.concatenate((self.hist, x)) if len(self.hist) else x
        y = np.convolve(full, self.taps, mode="valid")
        if len(self.taps) > 1:
            self.hist = full[-(len(self.taps) - 1):].copy()
        return y.astype(np.float32, copy=False)


def _biquad_shelf_taps(gain_db: float, freq_hz: float, low: bool, taps: int = 257) -> np.ndarray:
    """Turn an RBJ shelving biquad into a short FIR impulse response for block convolution."""
    a = 10.0 ** (gain_db / 40.0)
    w0 = 2.0 * np.pi * freq_hz / RATE
    cosw = np.cos(w0)
    sinw = np.sin(w0)
    alpha = sinw / 2.0 * np.sqrt((a + 1.0 / a) * (1.0 / 0.75 - 1.0) + 2.0)
    if low:
        b0 = a * ((a + 1) - (a - 1) * cosw + 2 * np.sqrt(a) * alpha)
        b1 = 2 * a * ((a - 1) - (a + 1) * cosw)
        b2 = a * ((a + 1) - (a - 1) * cosw - 2 * np.sqrt(a) * alpha)
        a0 = (a + 1) + (a - 1) * cosw + 2 * np.sqrt(a) * alpha
        a1 = -2 * ((a - 1) + (a + 1) * cosw)
        a2 = (a + 1) + (a - 1) * cosw - 2 * np.sqrt(a) * alpha
    else:
        b0 = a * ((a + 1) + (a - 1) * cosw + 2 * np.sqrt(a) * alpha)
        b1 = -2 * a * ((a - 1) + (a + 1) * cosw)
        b2 = a * ((a + 1) + (a - 1) * cosw - 2 * np.sqrt(a) * alpha)
        a0 = (a + 1) - (a - 1) * cosw + 2 * np.sqrt(a) * alpha
        a1 = 2 * ((a - 1) - (a + 1) * cosw)
        a2 = (a + 1) - (a - 1) * cosw - 2 * np.sqrt(a) * alpha
    b0, b1, b2, a1, a2 = b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0
    h = np.zeros(taps, dtype=np.float64)
    x1 = x2 = y1 = y2 = 0.0
    for n in range(taps):
        x0 = 1.0 if n == 0 else 0.0
        y0 = b0 * x0 + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        h[n] = y0
        x2, x1 = x1, x0
        y2, y1 = y1, y0
    return h.astype(np.float32)


class RealTimePitchShifter:
    """Delay-line pitch shifter with two equal-power crossfaded read heads.

    Works on streaming blocks without changing duration; adds roughly 20 ms latency and
    is intended for small voice shifts (a few semitones), not music.
    """

    def __init__(self, semitones: float, window: int = 1024, min_delay: int = 96):
        self.p = 2.0 ** (float(semitones) / 12.0)
        self.window = int(window)
        self.min_delay = int(min_delay)
        self.size = 4096
        self.buf = np.zeros(self.size, dtype=np.float32)
        self.write = 0
        self.u = 0.0

    def process(self, x):
        x = np.asarray(x, dtype=np.float32)
        if len(x) == 0 or abs(self.p - 1.0) < 1e-9:
            return x
        n = len(x)
        idx = (self.write + np.arange(n)) % self.size
        self.buf[idx] = x
        nu = float(n)
        dv = (1.0 - self.p) / float(self.window)
        u = (self.u + dv * np.arange(n, dtype=np.float64)) % 1.0
        self.u = (self.u + dv * nu) % 1.0
        d1 = self.min_delay + u * self.window
        d2 = self.min_delay + ((u + 0.5) % 1.0) * self.window
        positions = (self.write + np.arange(n, dtype=np.float64))
        out = np.zeros(n, dtype=np.float32)
        for d, shifted in ((d1, False), (d2, True)):
            pos = (positions - d) % self.size
            i0 = np.floor(pos).astype(np.int64) % self.size
            frac = (pos - np.floor(pos)).astype(np.float32)
            i1 = (i0 + 1) % self.size
            sample = self.buf[i0] * (1.0 - frac) + self.buf[i1] * frac
            if not shifted:
                tri = 1.0 - np.abs(2.0 * u - 1.0)
                weight = np.sin(0.5 * np.pi * tri).astype(np.float32)
                out += sample * weight
            else:
                tri = 1.0 - np.abs(2.0 * u - 1.0)
                weight = np.cos(0.5 * np.pi * tri).astype(np.float32)
                out += sample * weight
        self.write = (self.write + n) % self.size
        return out


class TuningChain:
    """Optional voice shaping after the model: bass shelf, treble shelf and pitch."""

    def __init__(self, cfg: dict):
        self.enabled = bool(cfg.get("tuning_enabled", True))
        self.bass_db = float(cfg.get("bass_db", 0.0) or 0.0)
        self.treble_db = float(cfg.get("treble_db", 0.0) or 0.0)
        self.pitch_semitones = float(cfg.get("pitch_semitones", 0.0) or 0.0)
        self.bass = None
        self.treble = None
        self.pitch = None
        if self.enabled:
            if abs(self.bass_db) >= 0.05:
                self.bass = FirProcessor(_biquad_shelf_taps(self.bass_db, 150.0, True))
            if abs(self.treble_db) >= 0.05:
                self.treble = FirProcessor(_biquad_shelf_taps(self.treble_db, 4000.0, False))
            if abs(self.pitch_semitones) >= 0.05:
                self.pitch = RealTimePitchShifter(self.pitch_semitones)
        self.active = self.enabled and (self.bass is not None or self.treble is not None or self.pitch is not None)

    def process(self, x):
        if not self.active:
            return np.asarray(x, dtype=np.float32)
        y = np.asarray(x, dtype=np.float32)
        if self.bass is not None:
            y = self.bass.process(y)
        if self.treble is not None:
            y = self.treble.process(y)
        if self.pitch is not None:
            y = self.pitch.process(y)
        return y

    def describe(self) -> str:
        if not self.enabled:
            return "Tuning: off"
        parts = []
        if abs(self.bass_db) >= 0.05:
            parts.append(f"bass {self.bass_db:+g}")
        if abs(self.treble_db) >= 0.05:
            parts.append(f"treble {self.treble_db:+g}")
        if abs(self.pitch_semitones) >= 0.05:
            parts.append(f"pitch {self.pitch_semitones:+g}")
        return "Tuning: on (" + ", ".join(parts) + ")" if parts else "Tuning: on (neutral)"


def load_config(path: Path) -> dict:
    cfg = dict(DEFAULTS)
    try:
        data = json.loads(Path(path).read_text(encoding="utf-8"))
        if isinstance(data, dict):
            for key, default in DEFAULTS.items():
                value = data.get(key)
                if isinstance(default, bool):
                    if isinstance(value, bool):
                        cfg[key] = value
                elif isinstance(default, (int, float)):
                    if isinstance(value, (int, float)) and not isinstance(value, bool):
                        lo, hi = NUMERIC_RANGES.get(key, (0.0, GAIN_MAX_DB))
                        cfg[key] = max(lo, min(hi, float(value)))
                elif isinstance(value, str) and value.strip():
                    cfg[key] = value.strip()
            # Older settings files used a boolean "gain" (+20 dB when true).
            if "gain_db" not in data and data.get("gain") is True:
                cfg["gain_db"] = 20.0
    except FileNotFoundError:
        pass
    except Exception as exc:
        print(f"Warning: could not read {path}: {exc}", file=sys.stderr, flush=True)
    return cfg


def wasapi_devices():
    """Return [(index, name)] lists for WASAPI inputs and outputs."""
    devs = sd.query_devices()
    apis = sd.query_hostapis()
    inputs, outputs = [], []
    for i, d in enumerate(devs):
        if apis[d["hostapi"]]["name"] != "Windows WASAPI":
            continue
        if d["max_input_channels"] > 0:
            inputs.append((i, d["name"]))
        if d["max_output_channels"] > 0:
            outputs.append((i, d["name"]))
    return inputs, outputs


def default_wasapi_output() -> str:
    """Name of the Windows default playback device (WASAPI), or ''."""
    return _default_wasapi_device("default_output_device")


def default_wasapi_input() -> str:
    """Name of the Windows default recording device (WASAPI), or ''."""
    return _default_wasapi_device("default_input_device")


def _default_wasapi_device(key: str) -> str:
    try:
        devs = sd.query_devices()
        for api in sd.query_hostapis():
            if api["name"] != "Windows WASAPI":
                continue
            idx = api.get(key, -1)
            if isinstance(idx, int) and 0 <= idx < len(devs):
                return devs[idx]["name"]
    except Exception:
        pass
    return ""


def pick_output_format(device_index: int):
    """Find a (channels, rate) pair a WASAPI output device accepts in shared mode.

    Some endpoints only accept their native mix rate (e.g. a Bluetooth headset at
    96 kHz, speakers at 48 kHz); in that case the bridge resamples for Listen.
    """
    info = sd.query_devices(device_index)
    rates = []

    def add_rate(value):
        try:
            r = int(round(float(value)))
        except Exception:
            return
        if r > 0 and r not in rates:
            rates.append(r)

    add_rate(48000)
    add_rate(info.get("default_samplerate", 48000))
    for r in (44100, 32000, 24000, 16000, 96000, 88200, 192000, 8000):
        add_rate(r)
    max_ch = int(info.get("max_output_channels", 2))
    channels_list = [2, 1] if max_ch >= 2 else [1]
    last_error = None
    for ch in channels_list:
        for r in rates:
            try:
                sd.check_output_settings(device=device_index, channels=ch, samplerate=r, dtype="float32")
                return ch, r
            except Exception as exc:
                last_error = exc
    raise RuntimeError(
        f"Listen device {info.get('name')!r} rejected every tried format (last error: {last_error})"
    )


def pick_input_format(device_index: int):
    """Find a sample rate the WASAPI input device accepts in shared mode.

    Some microphones only accept their native mix rate (44.1 kHz, 96 kHz, ...).
    The bridge opens them at the accepted rate and resamples to 48 kHz automatically.
    """
    info = sd.query_devices(device_index)
    rates = []

    def add_rate(value):
        try:
            r = int(round(float(value)))
        except Exception:
            return
        if r > 0 and r not in rates:
            rates.append(r)

    add_rate(RATE)
    add_rate(info.get("default_samplerate", RATE))
    for r in (44100, 32000, 24000, 16000, 96000, 88200, 192000, 8000):
        add_rate(r)
    last_error = None
    for r in rates:
        try:
            sd.check_input_settings(device=device_index, channels=1, samplerate=r, dtype="float32")
            return r
        except Exception as exc:
            last_error = exc
    name = info.get("name", "input device")
    raise RuntimeError(
        f"Microphone {name!r} rejected every common sample rate (last error: {last_error}). "
        "In Windows open Settings > System > Sound > More sound settings > Recording > "
        f"{name} > Properties > Advanced, set Default Format to 48000 Hz, or choose another "
        "Input device in Neural Speak."
    )


def resolve(name: str, direction: str):
    """Find the single WASAPI device whose name matches `name`."""
    inputs, outputs = wasapi_devices()
    pool = inputs if direction == "input" else outputs
    exact = [(i, n) for i, n in pool if n == name]
    if len(exact) == 1:
        return exact[0]
    needle = name.lower()
    fuzzy = [(i, n) for i, n in pool if needle in n.lower() or n.lower() in needle]
    if len(fuzzy) == 1:
        return fuzzy[0]
    available = "\n  ".join(n for _, n in pool)
    raise RuntimeError(
        f"Could not resolve {direction} device {name!r} "
        f"(matches found: {len(fuzzy)}). Available WASAPI {direction} devices:\n  {available}"
    )


def run(cfg: dict) -> int:
    from dpdfnet import StreamEnhancer  # imported lazily so --list-devices stays fast
    from dpdfnet.models import get_model_info

    ii, in_name = resolve(cfg["input_device"], "input")
    oi, out_name = resolve(cfg["output_device"], "output")
    print(f"Input: [{ii}] {in_name}", flush=True)
    print(f"Output: [{oi}] {out_name}", flush=True)
    input_rate = pick_input_format(ii)
    print(f"Input format: {input_rate} Hz", flush=True)
    try:
        sd.check_output_settings(device=oi, channels=2, samplerate=RATE, dtype="float32")
    except Exception as exc:
        raise RuntimeError(
            f"Output device {out_name!r} rejected 48000 Hz ({exc}). Choose another Output device in "
            "Neural Speak, or set that device to 48000 Hz in Windows Sound settings."
        )
    input_resampler = None
    if input_rate != RATE:
        try:
            import soxr
            input_resampler = soxr.ResampleStream(input_rate, RATE, 1, dtype="float32", quality="HQ")
            print(f"Resampling input {input_rate} Hz -> 48 kHz with streaming soxr", flush=True)
        except Exception as exc:
            raise RuntimeError(
                f"Input device runs at {input_rate} Hz but soxr resampling is unavailable: {exc}"
            )
    tuning = TuningChain(cfg)
    print(tuning.describe(), flush=True)

    listen_i = None
    listen_name = None
    listen_ch = 2
    listen_rate = RATE
    listen_resampler = None
    if cfg.get("listen"):
        target = (cfg.get("listen_device") or "").strip() or default_wasapi_output()
        if not target:
            raise RuntimeError("Listen is enabled but no WASAPI playback device is available.")
        listen_i, listen_name = resolve(target, "output")
        listen_ch, listen_rate = pick_output_format(listen_i)
        print(f"Listen: [{listen_i}] {listen_name} ({listen_rate} Hz, {listen_ch} ch)", flush=True)
        if listen_rate != RATE:
            try:
                import soxr
                listen_resampler = soxr.ResampleStream(RATE, listen_rate, 1, dtype="float32", quality="HQ")
                print(f"Resampling 48 kHz -> {listen_rate} Hz for Listen", flush=True)
            except Exception as exc:
                raise RuntimeError(
                    f"Listen device needs {listen_rate} Hz but soxr resampling is unavailable: {exc}"
                )
    else:
        print("Listen: off", flush=True)

    model_name = cfg["model"]
    from dpdfnet.models import get_cache_model_dir

    info = get_model_info(model_name)
    search_dirs = [get_cache_model_dir()]
    env_dir = os.environ.get("DPDFNET_MODEL_DIR")
    if env_dir:
        search_dirs.append(Path(env_dir))
    if not any((d / info.onnx_filename).is_file() for d in search_dirs):
        raise RuntimeError(
            f"Model '{model_name}' is not installed. Open Models in Neural Speak to install it."
        )
    print(f"Loading {model_name}...", flush=True)
    model = StreamEnhancer(model=model_name)
    model_sr = info.sample_rate

    gain_db = float(cfg.get("gain_db", 0.0) or 0.0)
    gain_factor = 10.0 ** (gain_db / 20.0) if gain_db > 0 else 1.0
    print(f"Gain: +{gain_db:g} dB" if gain_db > 0 else "Gain: off", flush=True)

    # 16 kHz / 8 kHz models run natively; the 48 kHz device stream is resampled
    # with stateful soxr streams instead of StreamEnhancer's per-chunk librosa
    # resample (which was too slow and clicked at 10 ms block boundaries).
    in_stream = None
    out_stream = None
    if model_sr != RATE:
        try:
            import soxr
            in_stream = soxr.ResampleStream(RATE, model_sr, 1, dtype="float32", quality="HQ")
            out_stream = soxr.ResampleStream(model_sr, RATE, 1, dtype="float32", quality="HQ")
            print(f"Resampling 48 kHz <-> {model_sr} Hz with streaming soxr", flush=True)
        except Exception as exc:
            print(f"Warning: soxr unavailable ({exc}); using internal resampling", file=sys.stderr, flush=True)
            in_stream = None
            out_stream = None

    q: queue.Queue = queue.Queue(maxsize=20)
    lock = threading.Lock()
    buffer = np.zeros(0, dtype=np.float32)
    listen_buffer = np.zeros(0, dtype=np.float32)
    stats = {
        "in": 0, "out": 0, "drops": 0, "under": 0, "errors": 0,
        "rmsin": 0.0, "rmsout": 0.0, "lunder": 0, "ldrops": 0,
    }
    stop = threading.Event()

    in_pending = np.zeros(0, dtype=np.float32)

    def input_cb(data, frames, t, status):
        nonlocal in_pending
        if status:
            stats["errors"] += 1
        x = data[:, 0].copy()
        if gain_factor != 1.0:
            x = np.clip(x * gain_factor, -1.0, 1.0).astype(np.float32, copy=False)
        stats["in"] += frames
        stats["rmsin"] = float(np.sqrt(np.mean(x * x)))
        if input_resampler is None:
            try:
                q.put_nowait(x)
            except queue.Full:
                stats["drops"] += 1
            return
        y = input_resampler.resample_chunk(x)
        if y.size:
            in_pending = np.concatenate((in_pending, y.astype(np.float32, copy=False)))
        while len(in_pending) >= BLOCK:
            chunk = in_pending[:BLOCK].copy()
            in_pending = in_pending[BLOCK:]
            try:
                q.put_nowait(chunk)
            except queue.Full:
                stats["drops"] += 1

    def output_cb(data, frames, t, status):
        nonlocal buffer
        if status:
            stats["errors"] += 1
        data.fill(0)
        with lock:
            n = min(frames, len(buffer))
            data[:n, :] = buffer[:n, None]
            buffer = buffer[n:]
        if n < frames:
            stats["under"] += 1
        stats["out"] += n

    def listen_cb(data, frames, t, status):
        nonlocal listen_buffer
        if status:
            stats["errors"] += 1
        data.fill(0)
        with lock:
            n = min(frames, len(listen_buffer))
            data[:n, :] = listen_buffer[:n, None]
            listen_buffer = listen_buffer[n:]
        if n < frames:
            stats["lunder"] += 1

    def worker():
        nonlocal buffer, listen_buffer
        try:
            while not stop.is_set():
                try:
                    x = q.get(timeout=0.2)
                except queue.Empty:
                    continue
                if in_stream is None:
                    y = model.process(x, sample_rate=RATE)
                else:
                    xm = in_stream.resample_chunk(x)
                    if xm.size == 0:
                        continue
                    ym = model.process(xm)
                    if ym.size == 0:
                        continue
                    y = out_stream.resample_chunk(ym)
                if not np.isfinite(y).all():
                    raise RuntimeError("Nonfinite model output")
                if tuning.active and len(y):
                    y = tuning.process(y)
                    if not np.isfinite(y).all():
                        raise RuntimeError("Nonfinite tuned output")
                if len(y):
                    stats["rmsout"] = float(np.sqrt(np.mean(y * y)))
                    clipped = np.clip(y, -1.0, 1.0)
                    with lock:
                        buffer = np.concatenate((buffer, clipped))
                        if len(buffer) > RATE // 4:
                            buffer = buffer[-RATE // 10:]
                            stats["drops"] += 1
                        if listen_i is not None:
                            yl = clipped if listen_resampler is None else listen_resampler.resample_chunk(clipped)
                            if len(yl):
                                listen_buffer = np.concatenate((listen_buffer, yl))
                                if len(listen_buffer) > listen_rate // 4:
                                    listen_buffer = listen_buffer[-listen_rate // 10:]
                                    stats["ldrops"] += 1
        except Exception:
            traceback.print_exc()
            stop.set()

    threading.Thread(target=worker, daemon=True).start()
    streams = [
        sd.InputStream(
            device=ii, channels=1, samplerate=input_rate, blocksize=max(1, int(round(input_rate * 0.010))),
            dtype="float32", callback=input_cb
        ),
        sd.OutputStream(
            device=oi, channels=2, samplerate=RATE, blocksize=BLOCK, dtype="float32", callback=output_cb
        ),
    ]
    if listen_i is not None:
        streams.append(
            sd.OutputStream(
                device=listen_i, channels=listen_ch, samplerate=listen_rate,
                blocksize=int(listen_rate * 0.010), dtype="float32", callback=listen_cb
            )
        )
    with contextlib.ExitStack() as stack:
        for stream in streams:
            stack.enter_context(stream)
        print(
            f"RUNNING: model={model_name}; listen={'on' if listen_i is not None else 'off'}; "
            "select the virtual cable Output as the microphone in your app.",
            flush=True,
        )
        next_stats = time.monotonic() + 5.0
        while not stop.wait(0.08):
            print(f"level {stats['rmsin']:.6f} {stats['rmsout']:.6f}", flush=True)
            if time.monotonic() >= next_stats:
                print(f"stats {stats}", flush=True)
                next_stats = time.monotonic() + 5.0
    if stop.is_set():
        raise RuntimeError("Audio worker stopped")
    return 0


def run_raw_listen(cfg: dict) -> int:
    """Route the raw microphone (no model) to the listen device while the bridge is stopped."""
    ii, in_name = resolve(cfg["input_device"], "input")
    target = (cfg.get("listen_device") or "").strip() or default_wasapi_output()
    if not target:
        raise RuntimeError("Listen is enabled but no WASAPI playback device is available.")
    li, listen_name = resolve(target, "output")
    listen_ch, listen_rate = pick_output_format(li)
    print(f"Input: [{ii}] {in_name}", flush=True)
    print(f"Raw listen: [{li}] {listen_name} ({listen_rate} Hz, {listen_ch} ch)", flush=True)
    input_rate = pick_input_format(ii)
    print(f"Input format: {input_rate} Hz", flush=True)

    gain_db = float(cfg.get("gain_db", 0.0) or 0.0)
    gain_factor = 10.0 ** (gain_db / 20.0) if gain_db > 0 else 1.0
    print(f"Gain: +{gain_db:g} dB" if gain_db > 0 else "Gain: off", flush=True)

    resampler = None
    if listen_rate != input_rate:
        try:
            import soxr
            resampler = soxr.ResampleStream(input_rate, listen_rate, 1, dtype="float32", quality="HQ")
        except Exception as exc:
            raise RuntimeError(
                f"Input runs at {input_rate} Hz and Listen needs {listen_rate} Hz but soxr resampling is unavailable: {exc}"
            )

    lock = threading.Lock()
    buffer = np.zeros(0, dtype=np.float32)
    state = {"rmsin": 0.0}
    stop = threading.Event()

    def input_cb(data, frames, t, status):
        nonlocal buffer
        x = data[:, 0].copy()
        if gain_factor != 1.0:
            x = np.clip(x * gain_factor, -1.0, 1.0).astype(np.float32, copy=False)
        state["rmsin"] = float(np.sqrt(np.mean(x * x)))
        y = x if resampler is None else resampler.resample_chunk(x)
        if y.size == 0:
            return
        with lock:
            buffer = np.concatenate((buffer, y.astype(np.float32, copy=False)))
            if len(buffer) > listen_rate // 4:
                buffer = buffer[-listen_rate // 10:]

    def output_cb(data, frames, t, status):
        nonlocal buffer
        data.fill(0)
        with lock:
            n = min(frames, len(buffer))
            data[:n, :] = buffer[:n, None]
            buffer = buffer[n:]

    streams = [
        sd.InputStream(
            device=ii, channels=1, samplerate=input_rate, blocksize=max(1, int(round(input_rate * 0.010))),
            dtype="float32", callback=input_cb
        ),
        sd.OutputStream(
            device=li, channels=listen_ch, samplerate=listen_rate,
            blocksize=int(listen_rate * 0.010), dtype="float32", callback=output_cb
        ),
    ]
    with contextlib.ExitStack() as stack:
        for stream in streams:
            stack.enter_context(stream)
        print("RAW_RUNNING", flush=True)
        while not stop.wait(0.08):
            print(f"level {state['rmsin']:.6f} {state['rmsin']:.6f}", flush=True)
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description="DPDFNet live microphone bridge")
    parser.add_argument("--config", default=str(DEFAULT_CONFIG), help="path to settings.json")
    parser.add_argument("--list-devices", action="store_true", help="print WASAPI devices as JSON")
    parser.add_argument("--model", help="override the model for this run")
    parser.add_argument("--raw-listen", action="store_true", help="monitor the raw microphone on the listen device instead of running the model")
    args = parser.parse_args()

    if args.list_devices:
        inputs, outputs = wasapi_devices()
        print(json.dumps({
            "inputs": [n for _, n in inputs],
            "outputs": [n for _, n in outputs],
            "default_output": default_wasapi_output(),
            "default_input": default_wasapi_input(),
        }))
        return 0

    cfg = load_config(Path(args.config))
    if args.model:
        cfg["model"] = args.model
    print(f"Config: {args.config}", flush=True)
    if args.raw_listen:
        return run_raw_listen(cfg)
    return run(cfg)


if __name__ == "__main__":
    try:
        sys.exit(main())
    except KeyboardInterrupt:
        print("Stopped.")
        sys.exit(0)
    except Exception as exc:
        traceback.print_exc()
        if "Invalid sample rate" in str(exc):
            print(
                "Sample rate error: this audio device rejected the requested sample rate. "
                "In Windows open Settings > System > Sound > More sound settings > the device > Properties > "
                "Advanced, set Default Format to 48000 Hz, or choose another device in Neural Speak.",
                flush=True,
            )
        sys.exit(1)
