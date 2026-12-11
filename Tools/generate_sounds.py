"""Smart Driver - procedural sound generator.

Generates the code-made sounds of the sound list (own work, no external samples):
  #2 engine loop (low/mid/high)   #3 tyre screech      #4 brake
  #6 crash (light/heavy)          #7 passing car       #13 countdown beeps
  #15 win / game over jingles     #16 background music

Usage:  python Tools/generate_sounds.py
Output: Assets/Audio/Generated/*.wav  (44.1 kHz, 16 bit, mono)
"""
import os
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Audio", "Generated")
rng = np.random.default_rng(42)


def t_(d):
    return np.arange(int(SR * d)) / SR


def noise(d):
    return rng.standard_normal(int(SR * d))


def bandpass(x, lo, hi, order=2):
    return sosfilt(butter(order, [lo, hi], btype="band", fs=SR, output="sos"), x)


def lowpass(x, f, order=2):
    return sosfilt(butter(order, f, btype="low", fs=SR, output="sos"), x)


def highpass(x, f, order=2):
    return sosfilt(butter(order, f, btype="high", fs=SR, output="sos"), x)


def env(n, a=0.005, r=0.05):
    e = np.ones(n)
    na, nr = max(1, int(a * SR)), max(1, int(r * SR))
    e[:na] = np.linspace(0, 1, na)
    e[-nr:] = np.minimum(e[-nr:], np.linspace(1, 0, nr))
    return e


def norm(x, peak=0.89):
    return x / (np.max(np.abs(x)) + 1e-9) * peak


def save(name, x):
    os.makedirs(OUT, exist_ok=True)
    x = np.clip(x, -1, 1)
    wavfile.write(os.path.join(OUT, name + ".wav"), SR, (x * 32767).astype(np.int16))
    print("wrote", name + ".wav", f"{len(x) / SR:.2f}s")


def loop_xfade(x, fade=0.15):
    """Make x seamlessly loopable by cross-fading its tail into its head."""
    n = int(fade * SR)
    head, tail = x[:n].copy(), x[-n:].copy()
    w = np.linspace(0, 1, n)
    out = x[:-n].copy()
    out[:n] = head * w + tail * (1 - w)
    return out


# ---------- #2 engine loop layers ----------
def engine_layer(freq, d, rough, bright):
    t = t_(d)
    # whole number of cycles so the loop is click-free
    f = round(freq * d) / d
    sig = np.zeros_like(t)
    for h in range(1, 14):
        sig += np.sin(2 * np.pi * f * h * t + h) / (h ** 0.9)
    # firing pulses (amplitude modulation at half the firing rate)
    pulse = 0.65 + 0.35 * np.sin(2 * np.pi * (f / 2) * t)
    sig *= pulse
    sig += rough * lowpass(noise(d), bright)
    sig = lowpass(sig, bright * 1.6)
    return loop_xfade(norm(sig), 0.1)


# ---------- #3 tyre screech ----------
def tyre_screech(d=1.2):
    t = t_(d)
    n = noise(d)
    wob = 1 + 0.15 * np.sin(2 * np.pi * 7 * t)
    f0 = 1700 + 300 * np.sin(2 * np.pi * 3 * t)
    body = bandpass(n, 1400, 3200, 3) * wob
    tone = np.sin(2 * np.pi * np.cumsum(f0) / SR) * 0.35 + np.sin(2 * np.pi * np.cumsum(f0 * 1.51) / SR) * 0.2
    sig = body + tone * bandpass(n, 800, 4000)
    return norm(sig) * env(len(t), 0.06, 0.25) * 0.9


# ---------- #4 brake (air hiss + low squeal) ----------
def brake(d=1.0):
    t = t_(d)
    hiss = highpass(noise(d), 2500) * np.exp(-3.2 * t)
    squeal_f = 900 - 350 * t / d
    squeal = np.sin(2 * np.pi * np.cumsum(squeal_f) / SR) * np.exp(-2.5 * t) * 0.25
    thump = np.sin(2 * np.pi * 70 * t) * np.exp(-14 * t) * 0.6
    sig = hiss * 0.8 + squeal + thump
    return norm(sig) * env(len(t), 0.004, 0.15)


# ---------- #6 crash ----------
def crash(heavy, d=None):
    d = d or (1.6 if heavy else 0.55)
    t = t_(d)
    n = noise(d)
    decay = 4.5 if heavy else 11
    metal = bandpass(n, 600, 7000) * np.exp(-decay * t)
    for fr in (310, 520, 777, 1230, 1890):  # ringing metal
        metal += 0.12 * np.sin(2 * np.pi * fr * t) * np.exp(-(decay + 2) * t)
    thud_f = (55 if heavy else 90) * np.exp(-6 * t) + 40
    thud = np.sin(2 * np.pi * np.cumsum(thud_f) / SR) * np.exp(-(7 if heavy else 16) * t)
    glass = highpass(noise(d), 5000) * np.exp(-9 * t) * (0.5 if heavy else 0.15)
    sig = metal * 0.8 + thud * (1.3 if heavy else 0.9) + glass
    return norm(sig) * env(len(t), 0.001, 0.1)


# ---------- #7 passing car (doppler pass-by) ----------
def passing_car(d=2.4):
    t = t_(d)
    pos = np.linspace(-1, 1, len(t))              # car moves from left to right
    dist = np.sqrt(0.12 + pos ** 2)
    gain = 0.12 / dist
    f = 95 * (1 + 0.28 * (-np.tanh(pos * 4)))      # doppler pitch fall
    ph = np.cumsum(f) / SR
    sig = sum(np.sin(2 * np.pi * ph * h) / h for h in range(1, 9))
    road = bandpass(noise(d), 300, 2500)
    sig = (sig * 0.5 + road * 0.8) * gain
    # brighter when close: blend a dark and a bright version by distance
    w = gain / gain.max()
    sig = lowpass(sig, 1200) * (1 - w) + lowpass(sig, 5000) * w
    return norm(sig) * env(len(t), 0.2, 0.3)


# ---------- #13 countdown beeps ----------
def beep(freq, d):
    t = t_(d)
    sig = np.sin(2 * np.pi * freq * t) + 0.25 * np.sin(2 * np.pi * freq * 2 * t)
    return norm(sig, 0.8) * env(len(t), 0.004, 0.04)


def countdown():
    gap = np.zeros(int(SR * 0.65))
    b = beep(660, 0.25)
    go = beep(1320, 0.7)
    return np.concatenate([b, gap, b, gap, b, gap, go]), b, go


# ---------- notes / jingles / music ----------
def midi(n):
    return 440.0 * 2 ** ((n - 69) / 12)


def tone(f, d, kind="square", vol=1.0):
    t = t_(d)
    ph = 2 * np.pi * f * t
    if kind == "square":
        s = np.sign(np.sin(ph)) * 0.5 + 0.5 * np.sin(ph)
    elif kind == "tri":
        s = (2 / np.pi) * np.arcsin(np.sin(ph))
    else:
        s = np.sin(ph) + 0.3 * np.sin(2 * ph)
    return s * vol * env(len(t), 0.005, min(0.08, d * 0.5)) * np.exp(-1.2 * t)


def place(track, x, start):
    i = int(start * SR)
    track[i:i + len(x)] += x[:len(track) - i]


def jingle(notes, step, kind="square", tail=0.6):
    total = step * len(notes) + tail
    out = np.zeros(int(SR * total))
    for i, n in enumerate(notes):
        place(out, tone(midi(n), step * 1.6 if i == len(notes) - 1 else step * 1.1, kind), i * step)
    return norm(out, 0.85)


def music(bpm=132, bars=8):
    beat = 60 / bpm
    total = bars * 4 * beat
    out = np.zeros(int(SR * total))
    # chord progression (Am - F - C - G), 2 bars each... one chord per bar, repeated
    prog = [(57, [57, 60, 64]), (53, [53, 57, 60]), (48, [48, 52, 55]), (55, [55, 59, 62])]
    melody = [
        [76, 0, 79, 76, 74, 0, 72, 74], [72, 0, 76, 72, 69, 0, 72, 69],
        [67, 0, 72, 76, 79, 0, 76, 72], [71, 0, 74, 71, 67, 0, 71, 74],
    ]
    for bar in range(bars):
        root, chord = prog[bar % 4]
        b0 = bar * 4 * beat
        for k in range(8):  # bass eighth notes
            place(out, tone(midi(root - 12), beat * 0.45, "tri", 0.55), b0 + k * beat / 2)
        for k in range(4):  # arpeggio
            for j, c in enumerate(chord):
                place(out, tone(midi(c + 12), beat * 0.22, "square", 0.12), b0 + k * beat + j * beat / 3)
        for k, m in enumerate(melody[bar % 4]):
            if m:
                place(out, tone(midi(m), beat * 0.45, "square", 0.22), b0 + k * beat / 2)
        # drums: kick on beats, hat on offbeats, snare on 2 & 4
        for k in range(4):
            tt = t_(0.15)
            kick = np.sin(2 * np.pi * np.cumsum(120 * np.exp(-30 * tt) + 45) / SR) * np.exp(-18 * tt)
            place(out, kick * 0.9, b0 + k * beat)
            hat = highpass(noise(0.05), 7000) * np.exp(-60 * t_(0.05))
            place(out, hat * 0.18, b0 + k * beat + beat / 2)
            if k % 2:
                sn = bandpass(noise(0.18), 1200, 6000) * np.exp(-22 * t_(0.18))
                place(out, sn * 0.35, b0 + k * beat)
    return norm(out, 0.8)


def main():
    save("engine_loop_low", engine_layer(38, 2.0, 0.25, 500))
    save("engine_loop_mid", engine_layer(70, 2.0, 0.2, 1100))
    save("engine_loop_high", engine_layer(125, 2.0, 0.15, 2200))
    save("tyre_screech", tyre_screech())
    save("brake", brake())
    save("crash_light", crash(False))
    save("crash_heavy", crash(True))
    save("passing_car", passing_car())
    seq, b, go = countdown()
    save("countdown_sequence", seq)
    save("countdown_beep", b)
    save("countdown_go", go)
    save("jingle_win", jingle([72, 76, 79, 84, 79, 84], 0.13))
    save("jingle_gameover", jingle([67, 64, 60, 55], 0.28, "tri", 0.9))
    save("music_loop", music())


if __name__ == "__main__":
    main()
