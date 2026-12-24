"""Turns the game's code-made sounds and our two songs into assignment-ready WAVs (48 kHz, 16 bit, -1 dBFS).

1) In Unity: Tools > Sound Design > Export code-made sounds   (synth code: Assets/Scripts/Audio/Sfx*.cs)
2) python Tools/import_game_sounds.py                         (needs numpy, scipy, soundfile)
The songs are written in Tools/Music/muzik.py. World sounds become mono, music and jingles stay stereo.
"""
import glob
import os
import numpy as np
import soundfile as sf
from scipy.signal import resample

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.path.join(ROOT, "Assets", "Resources", "SoundDesign")


def convert(x, rate, name, stereo, loop):
    if not stereo:
        x = x.mean(axis=1, keepdims=True)
    n = len(x)
    if not loop:
        x = np.vstack([x, np.zeros((rate // 10, x.shape[1]))])
    y = resample(x, int(round(len(x) * 48000 / rate)))          # circular, so loops stay seamless
    if not loop:                                                # cut silence at both ends, short fade out
        y = y[:int(n * 48000 / rate)]
        a = np.abs(y).max(axis=1)
        start = max(0, np.argmax(a > a.max() * 0.004) - 24)
        y = y[start:len(a) - np.argmax(a[::-1] > a.max() * 0.0015)]
        k = min(960, len(y) // 4)
        y[-k:] *= np.linspace(1, 0, k)[:, None]
    sf.write(os.path.join(OUT, name + ".wav"), y * 10 ** (-1 / 20) / np.abs(y).max(), 48000, subtype="PCM_16")
    print(name)


for path in glob.glob(os.path.join(ROOT, "Temp", "SoundExport", "*.f32")):
    name, rate, channels, _ = os.path.basename(path).split(".")
    convert(np.fromfile(path, "<f4").reshape(-1, int(channels)), int(rate), name, name.startswith("ui_jingle"), "loop" in name or "screech" in name)
for path, name in (("Assets/music/menu_muzik.ogg", "mus_menu_loop_01"), ("Assets/Resources/Driver/Audio/drive_music.ogg", "mus_drive_loop_01")):
    x, rate = sf.read(os.path.join(ROOT, path), always_2d=True)
    convert(x, rate, name, True, True)
