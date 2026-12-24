"""Dusk and night skies from Poly Haven belfast_sunset_puresky (CC0). Unity layout: forward (+Z) at u = 0.25."""
import bpy, os
import numpy as np
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TEX = ROOT / 'Assets/Angkot3D/Art/Textures'
SRC = Path(os.environ.get('ANGKOT_SOURCES', '/tmp/src'))
im = bpy.data.images.load(str(SRC / 'hdri/belfast_sunset_puresky.hdr'))
w, h = im.size
a = np.empty(w * h * 4, 'f')
im.pixels.foreach_get(a)
a = a.reshape(h, w, 4)[..., :3]
lum = a.mean(2)
band = lum[h // 2:h // 2 + h // 12]
sun = int(np.argmax(np.convolve(np.r_[band.mean(0), band.mean(0)], np.ones(41), 'same')[:w]))
a = np.roll(a, int(.25 * w - .115 * w) - sun, 1)                   # glow ahead and to the left
a = np.minimum(a, 12)
v = (np.arange(h) + .5) / h
up = np.clip((v - .5) * 2, 0, 1)[:, None, None]
low = np.exp(-up * 5.5)
# peach near the horizon, purple above, as in the handover mood
grey = a.mean(2, keepdims=True)
cloud = np.clip(grey / np.maximum(grey.mean(1, keepdims=True), 1e-4), .35, 2.4)
u = (np.arange(w) + .5) / w
side = np.exp(-((np.minimum(abs(u - .135), 1 - abs(u - .135))) / .17) ** 2)[None, :, None]
glow = np.exp(-up * (9.5 - 4.5 * side))
dusk = cloud * (glow * (np.array([1.45, .47, .15]) * (.36 + .95 * side)) + (1 - glow) * np.array([.050, .072, .230]) * (1 - .45 * up) + np.exp(-up * 3.6) * np.array([.30, .075, .10]))
dusk *= .9
night = grey * np.array([.050, .070, .150]) * (1 - .55 * up) + np.array([.0030, .0046, .0120]) + low * np.array([.060, .030, .018]) * .55
r = np.random.default_rng(4)
for _ in range(900):
    y, x = int(h * (.53 + .45 * r.random())), r.integers(w)
    night[y, x] += r.random() ** 5 * .9 * np.clip(1.2 - 6 * grey[y, x], 0, 1)
for name, q in (('SkyDusk', dusk), ('SkyNight', night)):
    q = q.copy()
    q[:h // 2] = q[h // 2:h // 2 + 3].mean((0, 1)) * .35            # ground half
    o = bpy.data.images.new(name, w, h, float_buffer=True, is_data=True)     # otherwise the values are saved with a gamma curve
    o.pixels.foreach_set(np.concatenate([q, np.ones((h, w, 1))], 2).astype('f').ravel())
    o.file_format, o.filepath_raw = 'HDR', str(TEX / (name + '.hdr'))
    o.save()
    o.scale(512, 256)
    o.filepath_raw = str(TEX / (name + 'Reflection.hdr'))
    o.save()
print('sun column', sun, 'of', w)
