"""Smart Driver - final sound pass.

1) Restores our own recordings from the raw takes in Assets/Audio/Recordings
   (noise removal, cutting to the action, EQ). The raw files are never changed.
2) Builds the engine layers, bumps, crashes and the passing car from those recordings,
   synthesis and one Pixabay crash sample (see README, Credits).

The sounds made by the game's own synth code come from Tools/import_game_sounds.py.

Usage:  python Tools/polish_sounds.py [output folder]
Needs:  numpy, scipy, soundfile
Output: Assets/Resources/SoundDesign/*.wav  (48 kHz, 16 bit, peak -1 dBFS)
"""
import os
import sys
import numpy as np
import soundfile as sf
from scipy.ndimage import gaussian_filter, uniform_filter1d
from scipy.signal import butter, istft, resample_poly, sosfilt, stft

SR = 48000
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
RAW = os.path.join(ROOT, "Assets", "Audio", "Recordings")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets", "Resources", "SoundDesign")
rng = np.random.default_rng(7)
TAU = 2 * np.pi


# ------------------------------------------------------------------ helpers
def t_(d):
    return np.arange(int(round(SR * d))) / SR


def noise(n):
    return rng.standard_normal(n)


def filt(x, f, kind, order=2):
    return sosfilt(butter(order, f, btype=kind, fs=SR, output="sos"), x)


def eq(x, points):
    """Zero-phase EQ from (Hz, dB) points. Circular, so a loop stays a seamless loop."""
    q = np.fft.rfftfreq(len(x), 1 / SR)
    f, g = zip(*points)
    db = np.interp(np.log(np.maximum(q, 1)), np.log(f), g)
    return np.fft.irfft(np.fft.rfft(x) * 10 ** (db / 20), len(x))


def unit(x):
    return x / (np.abs(x).max() + 1e-12)


def edges(x, a=0.001, r=0.03):
    """Click-free start and end for one-shots."""
    x = x.copy()
    na, nr = max(1, int(a * SR)), max(1, int(r * SR))
    x[:na] *= np.linspace(0, 1, na)
    x[-nr:] *= 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, nr))
    return x


def save(name, x):
    x = x - x.mean(axis=0)
    x = x / np.abs(x).max() * 10 ** (-1 / 20)
    os.makedirs(OUT, exist_ok=True)
    sf.write(os.path.join(OUT, name + ".wav"), x, SR, subtype="PCM_16")
    print(f"{name:32}{len(x) / SR:6.2f} s")


def raw(name):
    x, sr = sf.read(os.path.join(RAW, name), always_2d=True)
    x = x.mean(axis=1)
    return x if sr == SR else resample_poly(x, SR // 300, sr // 300)


def cut(x, a, b):
    return x[int(a * SR):int(b * SR)].copy()


def denoise(x, profile, amount_db=18, strength=1.6):
    """Spectral gate: turns down every time/frequency cell that is not above the noise profile."""
    n = 2048
    _, _, N = stft(profile, SR, nperseg=n, noverlap=n * 3 // 4)
    _, _, X = stft(x, SR, nperseg=n, noverlap=n * 3 // 4)
    floor = np.sqrt((np.abs(N) ** 2).mean(axis=1, keepdims=True)) * strength
    gain = np.clip(1 - (floor / (np.abs(X) + 1e-12)) ** 2, 0, 1)
    gain = gaussian_filter(gain, (1.0, 1.0))
    low = 10 ** (-amount_db / 20)
    _, y = istft(X * (low + (1 - low) * gain), SR, nperseg=n, noverlap=n * 3 // 4)
    return y[:len(x)]


def add(track, x, start):
    """Mix x into track at `start` seconds; tails wrap around, which keeps loops seamless."""
    idx = (int(start * SR) + np.arange(len(x))) % len(track)
    np.add.at(track, idx, x)


# ------------------------------------------------------------------ own recordings
def horn():
    """Clio 5 horn: the note is 418 Hz + harmonics, buried in engine rumble. Keep only the note."""
    def clean(x, noise_part, f0):
        x = denoise(filt(x, 330, "high", 4), filt(noise_part, 330, "high", 4), 24, 1.8)
        q = np.fft.rfftfreq(len(x), 1 / SR)
        h = np.maximum(1, np.round(q / f0))
        width = 9 + 0.006 * q
        comb = 0.05 + 0.95 * np.exp(-0.5 * ((q - h * f0) / width) ** 2)
        x = np.fft.irfft(np.fft.rfft(x) * comb, len(x))
        return eq(x, [(300, -20), (400, 0), (900, 3), (2500, 5), (6000, 0), (12000, -8)])

    def level(x):          # even out the honk so both takes are equally loud
        e = np.sqrt(uniform_filter1d(x ** 2, int(0.03 * SR)))
        return x / np.maximum(e, 0.35 * e.max())

    a = raw("horn_clio5_raw_take1.wav")
    save("sfx_car_horn_01", edges(level(clean(cut(a, 0.90, 1.60), cut(a, 0.1, 0.85), 418))[int(0.06 * SR):int(0.64 * SR)], 0.004, 0.05))

    b = raw("horn_clio5_raw_take2.wav")
    x = clean(cut(b, 5.0, 8.0), cut(b, 7.3, 8.2), 417)
    e = np.sqrt(uniform_filter1d(x ** 2, int(0.03 * SR)))
    on = e > 0.4 * e.max()
    starts = np.flatnonzero(on[1:] & ~on[:-1]) + 1
    ends = np.array([s + np.argmax(~on[s:]) if (~on[s:]).any() else len(on) for s in starts])
    keep = (ends - starts) > 0.06 * SR
    starts, ends = starts[keep], ends[keep]
    # the loudest pair of honks played one after the other = "beep-beep"
    k = max(range(len(starts) - 1), key=lambda i: min(e[starts[i]:ends[i]].max(), e[starts[i + 1]:ends[i + 1]].max()))
    pad = int(0.02 * SR)
    honks = [edges(level(x[max(0, starts[i] - pad):ends[i] + pad]), 0.006, 0.03) for i in (k, k + 1)]
    save("sfx_car_horn_02", np.concatenate([honks[0], np.zeros(int(0.07 * SR)), honks[1]]))


def engine_start():
    x = raw("engine_start.mp3")
    # the raw take has a 50 ms drop-out at 4.03 s: remove it and cross-fade the two sides
    a, b, f = x[:int(4.025 * SR)], x[int(4.095 * SR):], int(0.04 * SR)
    w = np.sin(np.linspace(0, np.pi / 2, f))
    x = np.concatenate([a[:-f], a[-f:] * w[::-1] + b[:f] * w, b[f:]])
    x = denoise(x, cut(x, 0.7, 1.1), 14, 1.4)
    x = filt(cut(x, 2.22, 5.0), 32, "high", 2)
    # 80 % of the energy sits under 80 Hz (inaudible on laptops): add harmonics and lift the body
    x = unit(x)
    x = 0.55 * x + 0.45 * filt(np.tanh(4 * x), 90, "high", 2)
    x = eq(x, [(30, -6), (60, -5), (140, 4), (400, 6), (1500, 6), (5000, 4), (12000, -4)])
    e = np.sqrt(uniform_filter1d(x ** 2, int(0.12 * SR)))
    x = x / np.maximum(e, 0.25 * e.max()) ** 0.45          # gentle compression: starter vs. engine catch
    n = len(x)
    x *= np.interp(np.arange(n) / SR, [0, 1.75, n / SR], [1, 1, 0])   # hands over to the engine loops at GO
    save("sfx_engine_start_01", edges(x, 0.003, 0.05))


def small_recordings():
    s = raw("puzzle_slide.mp3")
    sos = [(80, -8), (200, 2), (600, 3), (3000, 0), (7000, -3), (14000, -9)]
    for i, (a, b) in enumerate([(0.345, 0.83), (0.925, 1.44)], 1):    # two real slides -> two variations
        x = eq(filt(cut(s, a, b), 90, "high"), sos)
        n = len(x)
        x = np.tanh(1.6 * unit(x)) * np.interp(np.arange(n) / n, [0, 0.45, 1], [1, 0.9, 0])
        save(f"foley_puzzle_car_slide_0{i}", edges(x, 0.003, 0.08))

    c = raw("ui_click.mp3")
    at = int(0.36 * SR) + np.argmax(np.abs(c[int(0.36 * SR):int(0.42 * SR)]))
    x = filt(c[at - int(0.0025 * SR):at + int(0.085 * SR)], 180, "high")
    t = np.arange(len(x)) / SR
    x = unit(x) * np.exp(-t * 28)
    x = eq(np.pad(x, (0, 2000)), [(150, 0), (500, 7), (1500, 4), (4000, 0), (9000, -5)])[:len(x)]
    save("ui_button_click_01", edges(x, 0.0005, 0.02))

    k = raw("coin_pickup.mp3")
    at = np.argmax(np.abs(k) > 0.25 * np.abs(k).max())
    x = filt(k[at - int(0.002 * SR):at + int(0.62 * SR)], 250, "high")
    x = eq(x, [(250, 0), (1500, 8), (4000, 5), (8000, -2), (14000, -9)])
    t = np.arange(len(x)) / SR
    # real coin on top, a short quiet two-note bell underneath gives it a pitch for the streaks
    bell = np.zeros(len(x))
    for f, t0, v in ((1318.5, 0, 0.8), (1975.5, 0.06, 1.0)):
        u = np.maximum(0, t - t0)
        bell += v * (t >= t0) * (np.sin(TAU * f * u) + 0.25 * np.sin(TAU * 2.76 * f * u) * np.exp(-u * 20)) * np.exp(-u * 11) * np.minimum(1, u / 0.002)
    save("sfx_coin_pickup_01", edges(unit(x) * np.exp(-t * 3) + 0.38 * bell, 0.001, 0.12))


# ------------------------------------------------------------------ engine
def engine_loop(fire, dur=3.2, bright=1.0, rough=0.06):
    """4-cylinder engine: a row of exhaust pulses through pipe resonances. fire = firings per second."""
    n = int(dur * SR)
    count = int(round(fire * dur / 4)) * 4               # whole engine cycles -> perfect loop
    cyl = np.array([1.0, 0.86, 0.95, 0.8])               # cylinders are never identical
    shift = np.array([0.0, 0.012, -0.008, 0.01])
    pulses, burst = np.zeros(n), np.zeros(n)
    period = n / count
    hiss = filt(noise(n), 700, "high")
    L = int(period * 0.9)
    shape = np.exp(-np.arange(L) / (period * 0.16))
    for i in range(count):
        amp = cyl[i % 4] * (1 + rough * noise(1)[0])
        idx = (int((i + shift[i % 4]) * period + rough * 0.02 * period * noise(1)[0]) + np.arange(L)) % n
        pulses[idx] += amp * shape
        burst[idx] += amp * shape ** 2 * hiss[idx]
    x = unit(pulses - pulses.mean()) + 0.16 * bright * unit(burst)
    q = np.fft.rfftfreq(n, 1 / SR)
    g = 0.25 / (1 + (q / (900 * bright)) ** 2)
    for f, w, v in ((105, 45, 1.0), (215, 70, 0.9), (390, 110, 0.7), (720, 200, 0.5 * bright), (1350, 380, 0.32 * bright), (2600, 800, 0.14 * bright)):
        g += v * np.exp(-0.5 * ((q - f) / w) ** 2)
    g *= 1 / (1 + (28 / np.maximum(q, 1)) ** 4)
    x = unit(np.fft.irfft(np.fft.rfft(x) * g, n))
    x = np.tanh(1.9 * x)
    return unit(eq(x, [(25, -14), (50, -5), (110, -2), (300, 0), (700, 6), (2500, 9), (6000, 2), (16000, -20)]))


def real_engine(speed, dur):
    """Own recording (Karahan): the idling engine from engine_start.mp3, sped up and looped by cross-fade."""
    r = filt(cut(raw("engine_start.mp3"), 4.35, 6.25), 38, "high")
    r = np.interp(np.arange(0, len(r) - 1, speed), np.arange(len(r)), r)
    e = np.sqrt(uniform_filter1d(r ** 2, int(0.15 * SR)))
    r = r / np.maximum(e, 0.3 * e.max())                  # steady level, the loop does not pump
    f, n = int(0.18 * SR), int(dur * SR)
    w = np.sin(np.linspace(0, np.pi / 2, f))
    out = np.zeros(n)
    hops = max(1, int(np.ceil(n / (len(r) - f))))
    hop = n / hops                                        # overlapping copies, wrapped around the loop end
    seg = r[:int(hop) + f].copy()
    seg[:f] *= w
    seg[-f:] *= w[::-1]
    for i in range(hops):
        add(out, seg, i * hop / SR)
    return unit(np.tanh(2.2 * unit(eq(out, [(40, -8), (90, 0), (400, 5), (1500, 8), (5000, 4), (12000, -12)]))))


def engine_layers():
    # the recording leads, the synth only keeps the revs in tune
    save("sfx_engine_loop_low_01", 0.75 * real_engine(50 / 43, 3.2) + 0.55 * engine_loop(50, bright=0.75, rough=0.16))
    save("sfx_engine_loop_mid_01", 0.7 * real_engine(90 / 43, 3.2) + 0.6 * engine_loop(90, bright=0.9, rough=0.13))
    save("sfx_engine_loop_high_01", 0.6 * real_engine(150 / 43, 3.2) + 0.65 * engine_loop(150, bright=1.05, rough=0.11))


# ------------------------------------------------------------------ impacts
def modes(t, freqs, decays, vols):
    return sum(v * np.sin(TAU * f * t + rng.uniform(0, TAU)) * np.exp(-t * d) for f, d, v in zip(freqs, decays, vols))


def shards(n, count, t0, spread, f_lo, f_hi, vol):
    """Small glass / metal pieces: many short, high, inharmonic pings."""
    out = np.zeros(n)
    for _ in range(count):
        s = int((t0 + rng.exponential(spread)) * SR)
        if s >= n - 200:
            continue
        L = min(n - s, int(0.12 * SR))
        u = np.arange(L) / SR
        f = np.exp(rng.uniform(np.log(f_lo), np.log(f_hi)))
        out[s:s + L] += vol * rng.uniform(0.2, 1) * np.exp(-s / SR * 1.6) * (np.sin(TAU * f * u) + 0.5 * np.sin(TAU * f * 2.41 * u)) * np.exp(-u * rng.uniform(35, 90))
    return out


def pixabay_crash():
    """Real car crash, Pixabay sound 394903 by u_mgq59j5ayf (Pixabay Content License)."""
    x, sr = sf.read(os.path.join(ROOT, "Assets", "Audio", "ThirdParty", "sfx_car_crash_pixabay_394903.mp3"))
    x = resample_poly(x, SR // 150, sr // 150)
    return unit(x[np.argmax(np.abs(x) > 0.12 * np.abs(x).max()):])


def crash_heavy():
    real = pixabay_crash()
    n = max(len(real), int(1.7 * SR))
    t = np.arange(n) / SR
    real = np.pad(real, (0, n - len(real)))
    sub = np.sin(TAU * np.cumsum(42 + 95 * np.exp(-t * 22)) / SR) * np.exp(-t * 7)
    glass = shards(n, 70, 0.05, 0.22, 2300, 7000, 0.1)
    x = np.tanh(2.2 * eq(real, [(60, 0), (300, 0), (1500, 4), (5000, 5), (11000, 0)])) + 0.35 * sub + glass
    save("sfx_car_crash_heavy_01", edges(x, 0.0008, 0.3))


def crash_light():
    # first hit of the real crash, brighter and shorter: the debris layer and the puzzle bump
    x = pixabay_crash()[:int(0.55 * SR)]
    t = np.arange(len(x)) / SR
    x = filt(np.tanh(2 * x), 160, "high") * np.exp(-t * 6)
    x = eq(np.pad(x, (0, 4000)), [(160, -4), (500, 0), (2000, 3), (8000, 0)])[:len(x)]
    save("sfx_car_crash_light_01", edges(x + shards(len(x), 25, 0.03, 0.12, 1900, 6000, 0.08), 0.0008, 0.15))


def bumps():
    """Blocked car: rubber bumper + body panel knock, three clearly different hits."""
    for i, (f0, m, dec) in enumerate([(98, 340, 26), (112, 415, 30), (86, 290, 23)], 1):
        t = t_(0.32)
        n = len(t)
        thud = np.sin(TAU * np.cumsum(f0 + f0 * 0.9 * np.exp(-t * 55)) / SR) * np.exp(-t * dec)
        panel = modes(t, [m, m * 1.58, m * 2.31, m * 3.17], [38, 48, 62, 80], [1, 0.7, 0.5, 0.3])
        contact = eq(noise(n), [(150, -10), (500, 0), (1800, -5), (6000, -22)]) * np.exp(-t * 95)
        save(f"foley_puzzle_car_bump_0{i}", edges(np.tanh(1.2 * (0.8 * thud + 0.4 * unit(panel) + 0.6 * unit(contact))), 0.001, 0.08))


def passing_car():
    """Near miss. The game triggers it when the car is already beside us, so the peak comes at once."""
    d, peak, v = 1.25, 0.10, 34.0                        # v = relative speed, m/s
    t = t_(d)
    n = len(t)
    y = (t - peak) * v
    dist = np.sqrt(y ** 2 + 1.9 ** 2)
    doppler = 343 / (343 + v * y / dist)
    gain = (1.9 / dist) ** 0.8
    ph = np.cumsum(96 * doppler) / SR
    motor = sum(np.sin(TAU * ph * h + h * h) / h ** 0.8 for h in range(1, 12))
    air = eq(noise(n), [(80, -14), (250, 0), (900, 0), (2600, -6), (8000, -22)])
    bright = eq(noise(n), [(900, -24), (2200, 0), (5000, -5), (12000, -20)]) * gain ** 2
    dull = filt(motor, 700, "low") * (1 - gain) + filt(motor, 2600, "low") * gain
    # own recording (Karahan): a real car driving past in highway_ambience.mp3, background removed
    h = raw("highway_ambience.mp3")
    real = denoise(filt(cut(h, 2.2, 6.0), 120, "high"), filt(cut(h, 0.6, 2.0), 120, "high"), 16, 1.3)
    real = real[int(0.55 * SR):]
    real = np.interp(np.arange(n) * 1.9, np.arange(len(real)), real)     # it passed at town speed: faster
    x = 0.8 * unit(real) * gain ** 0.4 + (0.35 * unit(dull) + 0.45 * unit(air)) * gain + 0.2 * unit(bright)
    save("sfx_traffic_car_pass_01", edges(x, 0.012, 0.3))


if __name__ == "__main__":
    horn()
    engine_start()
    small_recordings()
    engine_layers()
    crash_heavy()
    crash_light()
    bumps()
    passing_car()
