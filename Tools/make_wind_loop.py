"""Cuts a quiet, even minute out of a CC0 wind recording and closes it into a seamless loop.

python -I Tools/make_wind_loop.py <storm_arwen_2022.flac> Assets/_Game/Audio/Resources/Audio/wind/A_Wind_Loop_StormArwen.ogg
Source: "Storm Arwen 2022", CC0, https://opengameart.org/content/storm-arwen-2022
"""
import sys
import numpy as np
import soundfile as sf

START, LENGTH, FADE, LOW, RMS = 12.0, 64.0, 5.0, 60.0, 0.12   # s, s, s, Hz (rumble below goes), loudness

a, rate = sf.read(sys.argv[1], always_2d=True)
a = a[int(START * rate):int((START + LENGTH + FADE) * rate)]
f = np.fft.rfftfreq(len(a), 1 / rate)
a = np.fft.irfft(np.fft.rfft(a, axis=0) * (1 / (1 + (LOW / np.maximum(f, 1e-3)) ** 4))[:, None], len(a), axis=0)
n, k = int(LENGTH * rate), int(FADE * rate)
t = np.linspace(0, np.pi / 2, k)[:, None]
loop = a[:n].copy()
loop[:k] = a[:k] * np.sin(t) + a[n:n + k] * np.cos(t)      # the end runs on into the start (equal power)
loop *= RMS / np.sqrt((loop ** 2).mean())
loop = np.tanh(loop / 0.9) * 0.9                            # only the rare hardest gusts touch this
print("peak", np.abs(loop).max().round(2), "jump at the seam", np.abs(loop[0] - loop[-1]).max().round(4), "usual step", np.abs(np.diff(loop, axis=0)).mean().round(4))
with sf.SoundFile(sys.argv[2], "w", rate, 2, format="OGG", subtype="VORBIS") as out:
    for i in range(0, n, 65536):
        out.write(np.clip(loop[i:i + 65536], -1, 1))
