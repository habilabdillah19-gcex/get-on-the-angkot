"""Makes the sound of a tired four-cylinder engine from scratch: no recording, no samples of others.
Every loop holds whole engine cycles and is filtered in a circle, so it repeats without a click."""
import os
import wave
import numpy as np

RATE = 32000
OUT = os.path.join(os.path.dirname(__file__), '..', 'godot', 'art', 'sounds')


def loop(name, rpm, cycles, rough, bright, tick, seed):
    rnd = np.random.default_rng(seed)
    cycle = 120 / rpm
    n = round(cycle * cycles * RATE)
    t = np.arange(n) / RATE
    fire = np.zeros(n)
    hiss = np.zeros(n)
    for c in range(cycles):
        for k, strength in enumerate((1, .84, .95, .76)):               # cylinders that no longer pull alike
            at = (c + k / 4 + rnd.normal(0, .004)) * cycle
            a = strength * (1 + rnd.normal(0, .05 + .10 * rough))
            d = (t - at) % (n / RATE)
            fire += a * np.exp(-d / .0035) * (d < .05)
            hiss += a * np.exp(-d / (.004 + .004 * rough)) * (d < .05)
    noise = rnd.normal(0, 1, n)
    f = np.fft.rfftfreq(n, 1 / RATE)
    bump = lambda mid, wide, gain: gain * np.exp(-((f - mid) / wide) ** 2)
    pipe = bump(75, 45, 1.0) + bump(150, 60, .85) + bump(290, 90, .50) + bump(520, 160, .26 * bright) + bump(1050, 420, .13 * bright)
    body = np.fft.irfft(np.fft.rfft(fire) * pipe, n)
    air = np.fft.irfft(np.fft.rfft(noise * hiss) * (bump(650, 500, .8) + bump(2100, 1300, .45 * bright)), n)
    clatter = np.fft.irfft(np.fft.rfft(noise * np.maximum(0, np.cos(2 * np.pi * t / (cycle / 8))) ** 40) * bump(3300, 1100, 1), n)     # valves
    level = lambda v: v / np.sqrt((v ** 2).mean())
    v = level(body) + (.16 + .26 * rough) * level(air) + tick * level(clatter)
    v = np.tanh(v / np.abs(v).max() * (1.3 + 1.6 * rough))
    v = v / np.abs(v).max() * .86
    os.makedirs(OUT, exist_ok=True)
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w:
        w.setnchannels(1), w.setsampwidth(2), w.setframerate(RATE)
        w.writeframes((v * 32767).round().astype('<i2').tobytes())
    print(name, 'rpm', rpm, 'seconds %.2f' % (n / RATE), 'jump at the seam %.3f, usual step %.3f' % (abs(v[0] - v[-1]), np.abs(np.diff(v)).mean()), 'loudest', round(f[np.abs(np.fft.rfft(v)).argmax()]), 'Hz, fires at', round(rpm / 30), 'Hz')


if __name__ == '__main__':
    loop('Engine_Idle', 850, 10, .25, .5, .10, 1)
    loop('Engine_Coast', 2000, 20, .10, .45, .05, 2)
    loop('Engine_Pull', 2400, 26, 1.0, 1.25, .04, 3)
