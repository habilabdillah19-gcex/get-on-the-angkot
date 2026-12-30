"""Noise that rust, dust and old asphalt share. Red: large blotches, green: ragged middle size, blue: fine grain."""
import os
import numpy as np
from PIL import Image

SIZE = 512
OUT = os.path.join(os.path.dirname(__file__), '..', 'godot', 'art', 'textures', 'Wear.png')


def cloud(rnd, low, high, slope):
    """Tiles without a seam, because it is made from whole waves only."""
    f = np.fft.fftfreq(SIZE, 1 / SIZE)
    r = np.hypot(*np.meshgrid(f, f))
    keep = (r >= low) & (r <= high)
    wave = np.where(keep, np.maximum(r, 1) ** -slope, 0) * np.exp(2j * np.pi * rnd.random((SIZE, SIZE)))
    v = np.fft.ifft2(wave).real
    order = v.ravel().argsort().argsort().reshape(v.shape) / (SIZE * SIZE - 1)     # every value equally often: easy to cut at a share
    return order


if __name__ == '__main__':
    rnd = np.random.default_rng(3)
    layers = cloud(rnd, 2, 60, 1.7), cloud(rnd, 5, 200, 1.35), cloud(rnd, 40, 256, .4)
    Image.fromarray((np.dstack(layers) * 255).round().astype('uint8')).save(OUT)
    # one puff of smoke: a soft disc eaten by the same noise
    w = np.asarray(Image.open(OUT).resize((256, 256))) / 255
    y, x = np.mgrid[-1:1:256j, -1:1:256j]
    r = np.hypot(x, y)
    a = np.clip(1 - r, 0, 1) ** .8 * np.clip(.25 + 1.25 * w[..., 0], 0, 1) * np.clip((1 - r) * 3, 0, 1)
    puff = np.dstack([200 + 55 * w[..., 1]] * 3 + [a * 255])
    Image.fromarray(puff.round().clip(0, 255).astype('uint8')).save(os.path.join(os.path.dirname(OUT), 'Smoke.png'))
