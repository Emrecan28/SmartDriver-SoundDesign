# Oyunun muzikleri: melodi, akor, ritim ve sesler bastan sona bu dosyada yazilidir (kayit ya da ornek ses kullanilmaz).
# Calistirma:  blender -b --python Tools/Music/muzik.py -- <cikti klasoru> [menu|oyun]
import sys, numpy as np, aud
SR = 44100
rng = np.random.default_rng(1907)
NOTE = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}


def hz(n):
    k = NOTE[n[0]] + (1 if '#' in n else -1 if 'b' in n else 0)
    return 440.0 * 2 ** ((k + 12 * (int(n[-1]) + 1) - 69) / 12)


class Song:
    """Dongu uzunlugunda tampon: sona tasan ses basa sarilir, bu yuzden dongu eki duyulmaz."""
    def __init__(s, bpm, bars):
        s.b = 60.0 / bpm; s.N = int(round(bars * 4 * s.b * SR)); s.bus = {}

    def put(s, bus, beat, x, vol=1.0, pan=0.0, human=0.004):
        B = s.bus.setdefault(bus, np.zeros((s.N, 2)))
        i = int((beat * s.b + rng.uniform(-human, human)) * SR) % s.N
        v = vol * rng.uniform(0.93, 1.05); a = (pan + 1) * np.pi / 4
        idx = (i + np.arange(len(x))) % s.N
        B[idx, 0] += x * v * np.cos(a) * 1.2; B[idx, 1] += x * v * np.sin(a) * 1.2


def env(n, a, d, sus, r, hold):
    t = np.arange(n) / SR
    e = np.minimum(1, t / a) * (sus + (1 - sus) * np.exp(-np.maximum(0, t - a) / d))
    k = t > hold
    e[k] *= np.exp(-(t[k] - hold) / r)
    e[-200:] *= np.linspace(1, 0, 200)
    return e


def wave(f, n, harm, vib=0.0, det=0.0):
    t = np.arange(n) / SR
    ph = 2 * np.pi * f * (1 + det) * t
    if vib: ph += vib * np.clip((t - 0.18) * 5, 0, 1) * f / 5.5 * np.sin(2 * np.pi * 5.5 * t)
    y = np.zeros(n)
    for h, a in harm:
        if f * h < 11000: y += a * np.sin(h * ph + h * 0.7)
    return y


PULSE = [(h, np.sin(np.pi * h * 0.25) / h * 1.3 * np.exp(-h / 14)) for h in range(1, 24)]
SOFT = [(h, 1 / h ** 1.7) for h in range(1, 14)]
TRI = [(1, 1), (2, 0.32), (3, 0.22), (4, 0.08), (5, 0.07)]


def lead(f, d):
    n = int((d + 0.25) * SR)
    y = wave(f, n, PULSE, 0.010) + 0.35 * wave(f / 2, n, TRI)
    return y * env(n, 0.006, 0.25, 0.55, 0.05, d * 0.88) * 0.5


def pluck(f, d):
    n = int(0.75 * SR); t = np.arange(n) / SR
    return (np.sin(2 * np.pi * f * t) * np.exp(-t / 0.22) + 0.30 * np.sin(2 * np.pi * f * 3.93 * t) * np.exp(-t / 0.05)
            + 0.10 * np.sin(2 * np.pi * f * 9.1 * t) * np.exp(-t / 0.015)) * np.minimum(1, t / 0.0015)


def keys(f, d):
    n = int((d + 0.5) * SR); t = np.arange(n) / SR
    m = np.sin(2 * np.pi * f * t) * 1.1 * np.exp(-t / 0.5) + 0.22 * np.sin(2 * np.pi * f * 7 * t) * np.exp(-t / 0.06)
    return np.sin(2 * np.pi * f * t + m) * env(n, 0.004, 0.9, 0.25, 0.14, d) * 0.6


def bass(f, d):
    n = int((d + 0.12) * SR)
    return np.tanh(1.6 * wave(f, n, TRI) * env(n, 0.005, 0.3, 0.6, 0.035, d * 0.85)) * 0.7


def pad(f, d, det):
    n = int((d + 0.7) * SR)
    return wave(f, n, SOFT, 0, det) * env(n, 0.25, 1.5, 0.8, 0.25, d) * 0.3


def noise(n, lo, hi):
    S = np.fft.rfft(rng.standard_normal(n)); q = np.fft.rfftfreq(n, 1 / SR)
    S *= 1 / (1 + (lo / np.maximum(q, 1)) ** 4) / (1 + (q / hi) ** 4)
    y = np.fft.irfft(S, n); return y / np.abs(y).max()


def kick():
    n = int(0.28 * SR); t = np.arange(n) / SR
    ph = 2 * np.pi * (52 * t + 95 * 0.028 * (1 - np.exp(-t / 0.028)))
    return np.tanh(1.5 * np.sin(ph) * np.exp(-t / 0.11)) + 0.25 * noise(n, 1500, 6000) * np.exp(-t / 0.004)


def snare():
    n = int(0.26 * SR); t = np.arange(n) / SR
    return 0.55 * np.sin(2 * np.pi * 196 * t) * np.exp(-t / 0.05) + 0.7 * noise(n, 1100, 8500) * np.exp(-t / 0.06)


def rim():
    n = int(0.12 * SR); t = np.arange(n) / SR
    return (np.sin(2 * np.pi * 820 * t) + 0.6 * np.sin(2 * np.pi * 1730 * t)) * np.exp(-t / 0.014) * 0.6 + 0.3 * noise(n, 1500, 7000) * np.exp(-t / 0.01)


def hat(d=0.028):
    n = int(0.16 * SR); t = np.arange(n) / SR
    return noise(n, 7000, 15000) * np.exp(-t / d) * np.minimum(1, t / 0.001)


def melody(s, bus, inst, start, text, vol, pan=0.0, shift=1.0):
    """'D5:1.5 B4:.5 -:1' : nota ve vurus uzunlugu, '-' sus."""
    p = start
    for w in text.split():
        n, d = w.split(':'); d = float(d)
        if n != '-': s.put(bus, p, inst(hz(n) * shift, d * s.b), vol * (1.06 if p % 1 == 0 else 0.95), pan)
        p += d
    return p


CH = {'G': 'G3 B3 D4', 'Em7': 'G3 B3 D4 E4', 'C9': 'G3 C4 D4 E4', 'D': 'F#3 A3 D4', 'Bm7': 'F#3 A3 B3 D4', 'Am7': 'G3 A3 C4 E4', 'Em': 'G3 B3 E4', 'C': 'G3 C4 E4',
      'Dm9': 'F3 A3 C4 E4', 'G13': 'F3 A3 B3 E4', 'Cmaj9': 'E3 G3 B3 D4', 'Am9': 'G3 B3 C4 E4', 'Fmaj9': 'E3 G3 A3 C4', 'E7': 'E3 G#3 B3 D4', 'Em9': 'F#3 G3 B3 D4'}
ROOT = {'G': 'G2', 'Em7': 'E2', 'C9': 'C3', 'D': 'D3', 'Bm7': 'B2', 'Am7': 'A2', 'Em': 'E2', 'C': 'C3', 'Dm9': 'D3', 'G13': 'G2', 'Cmaj9': 'C3', 'Am9': 'A2', 'Fmaj9': 'F2', 'E7': 'E2', 'Em9': 'E2'}


def menu():
    s = Song(120, 32)
    A = 'G Em7 C9 D G Bm7 C9 D'.split(); B = 'Em C G D Em C Am7 D'.split()
    prog = A + A + B + A
    a1 = 'D5:1.5 B4:.5 G4:1 A4:1  B4:1 D5:.5 E5:1.5 -:1  E5:1 D5:.5 C5:.5 E5:1 G5:1  F#5:1.5 E5:.5 D5:2 '
    a2 = 'G5:1 F#5:.5 D5:1.5 B4:1  F#5:1 D5:1 B4:.5 A4:1.5  C5:.5 D5:.5 E5:1 G5:1 E5:1  D5:1.5 C5:.5 A4:1 F#4:1 '
    a3 = 'G5:1 F#5:.5 D5:1.5 B4:1  F#5:1 D5:1 B4:.5 A4:1.5  C5:.5 D5:.5 E5:1 A5:1 G5:1  F#5:.5 E5:.5 F#5:1 G5:2 '
    b1 = 'B5:2 G5:1 E5:1  E5:1.5 G5:.5 A5:2  G5:1 D5:1 B4:1 D5:1  A5:3 F#5:1 '
    b2 = 'G5:1.5 F#5:.5 E5:2  E5:1 G5:1 C6:2  B5:.5 A5:.5 G5:1 E5:1 C5:1  D5:1 E5:1 F#5:1 A5:1 '
    melody(s, 'lead', lead, 0, a1 + a2, 0.42, -0.08)
    melody(s, 'lead', lead, 32, a1 + a3, 0.42, -0.08)
    melody(s, 'mel', pluck, 32, a1 + a3, 0.30, 0.25, 2.0)
    melody(s, 'mel', pluck, 64, b1 + b2, 0.55, 0.0)
    melody(s, 'mel', keys, 64, b1 + b2, 0.38, -0.2)
    melody(s, 'lead', lead, 96, a1 + a3, 0.42, -0.08)
    melody(s, 'lead', lead, 96, 'B4:1.5 G4:.5 D4:1 F#4:1 G4:1 B4:.5 B4:1.5 -:1 C5:1 B4:.5 G4:.5 C5:1 E5:1 D5:1.5 C5:.5 A4:2 '
           'B4:1 A4:.5 B4:1.5 G4:1 D5:1 B4:1 F#4:.5 F#4:1.5 G4:.5 G4:.5 C5:1 E5:1 E5:1 D5:.5 C5:.5 D5:1 B4:2', 0.17, 0.35)
    for bar, c in enumerate(prog):
        t = bar * 4; part = bar // 8; notes = CH[c].split()
        for i, n in enumerate(notes):
            s.put('pad', t, pad(hz(n), 4 * s.b, 0.0025 * (i % 2 * 2 - 1)), 0.26, -0.5 + i * 0.33)
        for q in ([0.5, 1.5, 2.5, 3.5] if part != 2 else [0.0, 1.5, 3.0]):
            for i, n in enumerate(notes): s.put('keys', t + q, keys(hz(n) * 2, 0.16), 0.13, 0.3)
        arp = [notes[k % len(notes)] for k in (0, 1, 2, 1, 2, 0, 2, 1)]
        for k, n in enumerate(arp):
            s.put('arp', t + k * 0.5 + 0.25 * (part == 2 and k % 2), pluck(hz(n) * 4, 0.2), 0.10 if part != 2 else 0.14, 0.55 * (-1) ** k)
        r = hz(ROOT[c]); nxt = hz(ROOT[prog[(bar + 1) % 32]])
        for p, d, m in [(0, 0.9, 1), (1, 0.4, 1), (1.5, 0.45, 2), (2, 0.9, 1), (3, 0.4, 1.5)]: s.put('bass', t + p, bass(r * m, d * s.b), 0.50)
        s.put('bass', t + 3.5, bass(nxt * (1.0595 if nxt < r else 0.9439), 0.4 * s.b), 0.40)
        for p in (0, 2) + ((3.5,) if bar % 4 == 3 else ()): s.put('kick', t + p, kick(), 0.62)
        for p in (1, 3): s.put('drum', t + p, snare() if part != 2 else rim(), 0.36 if part != 2 else 0.42, 0.05)
        for k in range(8): s.put('drum', t + k * 0.5, hat(0.06 if k % 4 == 3 else 0.026), 0.13 if k % 2 else 0.08, 0.3)
        if bar % 8 == 7:
            for k in range(4): s.put('drum', t + 3 + k * 0.25, snare(), 0.12 + 0.06 * k, -0.2 + 0.12 * k)
    return s, dict(lead=(1.0, 0.22, 0.20), mel=(1.0, 0.30, 0.22), keys=(1.0, 0.20, 0), pad=(0.8, 0.35, 0), arp=(1.0, 0.30, 0.25), bass=(0.85, 0.02, 0), kick=(0.9, 0.02, 0), drum=(0.95, 0.12, 0))


def oyun():
    s = Song(100, 32)
    A = 'Am9 Fmaj9 Dm9 Em9'.split(); B = 'Fmaj9 G13 Cmaj9 Am9 Dm9 G13 Cmaj9 E7'.split()
    prog = A * 4 + B + A * 2
    h1 = '-:1 E5:.5 G5:.5 A5:1.5 G5:.5  E5:1 C5:.5 D5:2.5  -:.5 F5:.5 E5:.5 D5:.5 C5:1 A4:1  B4:1.5 D5:.5 E5:2 '
    h2 = '-:1 E5:.5 G5:.5 B5:1.5 A5:.5  G5:1 E5:.5 C5:2.5  -:.5 D5:.5 F5:.5 A5:.5 G5:1 F5:1  E5:1.5 D5:.5 B4:2 '
    b = ('A5:1.5 G5:.5 E5:1 C5:1  D5:1 E5:.5 F5:1.5 -:1  G5:1.5 E5:.5 D5:1 B4:1  C5:3 -:1 '
         'F5:1.5 E5:.5 D5:1 A4:1  B4:1 D5:.5 G5:1.5 -:1  E5:1 D5:.5 E5:.5 G5:2  G#5:1.5 E5:.5 D5:1 B4:1 ')
    melody(s, 'mel', keys, 16, h1, 0.42, -0.15)
    melody(s, 'mel', keys, 32, h1 + h2, 0.42, -0.15)
    melody(s, 'mel', pluck, 48, h2, 0.26, 0.3, 2.0)
    melody(s, 'mel', pluck, 64, b, 0.50, 0.1)
    melody(s, 'mel', keys, 64, b, 0.26, -0.2)
    melody(s, 'mel', keys, 96, h2, 0.40, -0.15)
    for bar, c in enumerate(prog):
        t = bar * 4; notes = CH[c].split(); r = hz(ROOT[c]); quiet = bar < 4 or bar >= 28
        for i, n in enumerate(notes):
            s.put('pad', t, pad(hz(n), 4 * s.b, 0.003 * (i % 2 * 2 - 1)), 0.22, -0.55 + i * 0.36)
            for p, d in ((0, 1.2), (1.75, 0.4), (2.5, 1.1)): s.put('keys', t + p + i * 0.012, keys(hz(n) * (2 if i == 0 else 1), d * s.b), 0.20, 0.2)
        for p, d, m in ((0, 0.65, 1), (0.75, 0.2, 1), (1.5, 0.45, 2), (2.5, 0.4, 1), (3.0, 0.4, 1.5), (3.5, 0.4, 2)):
            s.put('bass', t + p, bass(r * m, d * s.b), 0.42)
        for p in (0, 1.75, 2.5) if not quiet else (0, 2.5): s.put('kick', t + p, kick(), 0.52)
        for p in (1, 3): s.put('drum', t + p, rim() if quiet or bar % 8 < 4 else snare(), 0.36, 0.06)
        for k in range(16): s.put('drum', t + k * 0.25 + (0.03 if k % 2 else 0), hat(0.05 if k == 14 else 0.018), (0.10, 0.035, 0.075, 0.035)[k % 4], 0.35)
        for k, i in enumerate((0, 2, 1, 3, 2, 1)): s.put('arp', t + (0.5, 1.25, 2.0, 2.25, 3.25, 3.75)[k], pluck(hz(notes[i]) * 4, 0.2), 0.10, 0.6 * (-1) ** k)
    return s, dict(mel=(1.0, 0.28, 0.25), keys=(1.0, 0.20, 0), pad=(0.8, 0.35, 0), arp=(1.0, 0.35, 0.3), bass=(0.75, 0.02, 0), kick=(0.8, 0.02, 0), drum=(0.95, 0.10, 0))


def mix(s, m):
    N = s.N; t = np.arange(int(1.6 * SR)) / SR
    ir = np.zeros((N, 2))
    for c in (0, 1): ir[:len(t), c] = noise(len(t), 350, 6500) * np.exp(-t / 0.32) * np.minimum(1, t / 0.012) * 0.045
    IR = np.fft.rfft(ir, axis=0); dry = np.zeros((N, 2)); wet = np.zeros((N, 2))
    k = np.abs(s.bus['kick']).max(1); w = int(0.09 * SR)
    duck = 1 - 0.28 * np.clip(np.fft.irfft(np.fft.rfft(k) * np.fft.rfft(np.exp(-np.arange(N) / w) / w * 2.2), N), 0, 1)
    for name, (g, rev, dl) in m.items():
        x = s.bus[name] * g
        if name in ('pad', 'keys', 'bass'): x = x * duck[:, None]
        if dl:
            e = int(0.75 * s.b * SR); x = x + dl * np.roll(x[:, ::-1], e, 0) + dl ** 2 * np.roll(x, 2 * e, 0)
        dry += x; wet += x * rev
    y = dry + np.fft.irfft(np.fft.rfft(wet, axis=0) * IR, N, axis=0)
    q = np.fft.rfftfreq(N, 1 / SR); eq = 1 / np.sqrt(1 + (42 / np.maximum(q, 1)) ** 6) * (1 + 0.35 / (1 + (3200 / np.maximum(q, 1)) ** 2)) / np.sqrt(1 + (q / 16000) ** 8)
    y = np.fft.irfft(np.fft.rfft(y, axis=0) * eq[:, None], N, axis=0)
    return y


def loud(y):
    """Kulaga gore agirliklandirilmis ortalama seviye (dB)."""
    q = np.fft.rfftfreq(len(y), 1 / SR); K = 1 / np.sqrt(1 + (60 / np.maximum(q, 1)) ** 4) * (1 + 0.585 / (1 + (1500 / np.maximum(q, 1)) ** 4))
    z = np.fft.irfft(np.fft.rfft(y, axis=0) * K[:, None], len(y), axis=0)
    return -0.7 + 10 * np.log10((z ** 2).mean(0).sum())


def master(y, target=-14.0):
    for _ in range(4):
        y = y * 10 ** ((target - loud(y)) / 20); a = np.abs(y); th = 0.62
        y = np.where(a > th, np.sign(y) * (th + (0.93 - th) * np.tanh((a - th) / (0.93 - th))), y)
    return y


if __name__ == '__main__':
    arg = sys.argv[sys.argv.index('--') + 1:]
    for name, f in (('menu', menu), ('oyun', oyun)):
        if len(arg) > 1 and arg[1] != name: continue
        rng = np.random.default_rng(1907); y = master(mix(*f()))
        p = f'{arg[0]}/{name}_muzik.ogg'
        aud.Sound.buffer(y.astype(np.float32), SR).write(p, SR, 2, aud.FORMAT_S16, aud.CONTAINER_OGG, aud.CODEC_VORBIS, 128000)
        z = aud.Sound(p).data()
        print(name, 'sure %.2f' % (len(y) / SR), 'seviye %.1f' % loud(y), 'tepe %.2f' % np.abs(y).max(), 'ornek', len(y), len(z), 'dongu eki %.3f' % np.abs(y[0] - y[-1]).max())
