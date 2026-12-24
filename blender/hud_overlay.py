"""Draws the driving display over a Blender preview, to check the layout without Unity.

Positions follow HudLayout.cs and Hud.cs at 360 x 640 dp. The texts are examples, not a running game.
usage: hud_overlay.py render.png out.jpg [--night]"""
import json, sys
import numpy as np
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
RES = ROOT / 'Assets/Angkot3D/Resources/Angkot3D'
MAP = json.loads((RES / 'Data/route_map.json').read_text())
IVORY, CITRUS, AMBER, RED, CHARCOAL = '#FBF7E5', '#C2EB5D', '#FFD064', '#FF6B5D', '#242627'
ICONS = 'Steer Gas Brake Horn Left Right Mirror Camera Pause Door Engine Reverse Inspect Fuel Wrench Flag'.split()
K, H = 3, 640
sheet = Image.open(RES / 'UI/Icons.png').convert('RGBA')


def rgb(c): return tuple(int(c[i:i + 2], 16) for i in (1, 3, 5))


def text(d, x, y, s, size, color=IVORY, bold=False, middle=None):
    f = ImageFont.truetype(str(RES / 'Fonts' / f'Manrope-{"ExtraBold" if bold else "SemiBold"}.ttf'), round(size * K))
    if middle is not None:
        x += (middle - d.textlength(s, f) / K) / 2
    d.text((x * K, y * K), s, font=f, fill=color)


def disc(im, x, y, w, color, alpha, ring=None):
    s = 4
    m = Image.new('L', (int(w * K * s),) * 2)
    d = ImageDraw.Draw(m)
    n = m.width - 1
    d.ellipse((0, 0, n, n), fill=255)
    if ring:
        t = ring / 128 * n / 2
        d.ellipse((t, t, n - t, n - t), fill=0)
    m = m.resize((int(w * K),) * 2, Image.LANCZOS).point(lambda v: int(v * alpha))
    im.paste(rgb(color), (round(x * K), round(y * K)), m)


def icon(im, name, x, y, w, color, turn=0):
    i = ICONS.index(name)
    c = sheet.width // 4
    a = sheet.crop((i % 4 * c, i // 4 * c, i % 4 * c + c, i // 4 * c + c)).getchannel('A').rotate(turn, Image.BICUBIC).resize((round(w * K),) * 2, Image.LANCZOS)
    im.paste(rgb(color), (round(x * K), round(y * K)), a)


def control(im, d, name, x, y, w, caption, on=None, turn=0):
    disc(im, x, y, w, on or CHARCOAL, .26 if on else .22)
    disc(im, x, y, w, on or IVORY, 1 if on else .62, ring=5)
    s = w * (.34 if w > 90 else .5)
    icon(im, name, x + (w - s) / 2, y + (w - s) / 2, s, on or IVORY, turn)
    text(d, x - 20, y + w + 1, caption, 10, middle=w + 40)


def minimap(im, x, y, w, px, pz, metres=92):
    n = round(w * K)
    m = Image.new('RGB', (n, n), '#242627')
    d = ImageDraw.Draw(m)
    q = lambda a, b: ((a - px) / metres * n + n / 2, n / 2 - (b - pz) / metres * n)
    def rect(r, c):
        a, b = q(r['minX'], r['maxZ']), q(r['maxX'], r['minZ'])
        if a[0] < b[0] and a[1] < b[1]: d.rectangle((*a, *b), fill=c)
    for key, c in (('parks', '#3C623E'), ('sidewalks', '#4A4D4D'), ('buildings', '#5E5B55'), ('roads', '#9A9C98'), ('forecourts', '#86723C')):
        for r in MAP[key]: rect(r, c)
    for s in MAP['stops']:
        a, b = q(s['x'], s['z'])
        c = {'A': CITRUS, 'B': CITRUS, 'END': CITRUS, 'C': AMBER}.get(s['id'], IVORY)
        d.ellipse((a - 10, b - 10, a + 10, b + 10), fill=c)
    a = sheet.width // 4
    arrow = sheet.crop((0, a, a, 2 * a)).getchannel('A').rotate(-90).resize((54, 54), Image.LANCZOS)
    m.paste(rgb(IVORY), (n // 2 - 27, n // 2 - 27), arrow)
    mask = Image.new('L', (n * 4, n * 4))
    ImageDraw.Draw(mask).ellipse((0, 0, n * 4 - 1, n * 4 - 1), fill=255)
    im.paste(m, (round(x * K), round(y * K)), mask.resize((n, n), Image.LANCZOS))
    disc(im, x, y, w, IVORY, .6, ring=5)


def main(src, out, night):
    a = np.asarray(Image.open(src).convert('RGB').resize((360 * K, H * K), Image.LANCZOS)).astype('f4')
    y = np.arange(H * K) / K
    smooth = lambda t: t * t * (3 - 2 * t)
    dark = np.maximum(.54 * smooth(np.clip(1 - y / 270, 0, 1)), .32 * smooth(np.clip(1 - (H - y) / 330, 0, 1)))[:, None, None]
    im = Image.fromarray((a * (1 - dark) + np.array([10, 11, 17]) * dark).astype('u1'))
    d = ImageDraw.Draw(im)
    text(d, 17, 8, '03', 25, CITRUS, True)
    text(d, 56, 13, 'BUBULAK → BARANANGSIANG', 14, bold=True)
    text(d, 17, 40, '18:52' if night else '17:48', 21, AMBER, True)
    text(d, 92, 42, 'Rp35.000' if night else 'Rp10.000', 17, bold=True)
    text(d, 200, 40, '10/10 penumpang' if night else '9/10 penumpang', 11, AMBER if night else IVORY)
    text(d, 200, 54, '4,1 L BBM, 25 km' if night else '1,3 L BBM, 8 km', 11, IVORY if night else AMBER)
    share = .86 if night else .27
    d.rectangle((20 * K, 84 * K, 290 * K, 85.5 * K), fill='#7d7b74')
    d.rectangle((20 * K, 83.5 * K, (20 + 270 * share) * K, 86 * K), fill=CITRUS)
    for s in (.31, .55, .68, 1): disc(im, 20 + 270 * s - 3, 81.7, 6, IVORY, 1)
    disc(im, 20 + 270 * share - 6, 78.7, 12, IVORY, 1, ring=5)
    text(d, 17, 92, 'KAPTEN MUSLIHAT / STASIUN, RIT 1', 10, CITRUS)
    text(d, 17, 114, 'Berhenti di lampu merah' if night else 'Menuju Halte Latihan A', 16, RED if night else CITRUS, True)
    text(d, 17, 134, 'Setoran Rp35.000 / Rp80.000' if night else 'Setoran Rp10.000 / Rp80.000', 11.5)
    text(d, 17, 154, 'Kesabaran 82%', 11)
    text(d, 136, 154, 'Tekanan jalan 12%', 11)
    text(d, 17, 170, 'Kondisi angkot 100%', 11)
    if night: text(d, 136, 170, 'Hijau dalam 9 dtk', 11, RED)
    control(im, d, 'Pause', 304, 6, 48, '')
    control(im, d, 'Camera', 304, 108, 48, 'BELAKANG' if night else 'POV')
    for n, x, b, w, c, on in (('Steer', 12, 18, 116, 'SETIR', None), ('Left', 14, 156, 48, 'SEIN KIRI', None if night else CITRUS), ('Right', 78, 156, 48, 'SEIN KANAN', None), ('Brake', 284, 30, 64, 'REM', RED if night else None), ('Gas', 284, 116, 64, 'GAS', None if night else CITRUS), ('Horn', 222, 38, 48, 'KLAKSON', None), ('Mirror', 222, 116, 48, 'CEK SPION', None)):
        control(im, d, n, x, H - b - w, w, c, on)
    minimap(im, 14, H - 230 - 84, 84, -1.4 if night else -4, 146 if night else -44)
    text(d, 150, H - 74, '0' if night else '24', 30, bold=True, middle=60)
    text(d, 140, H - 36, 'km/jam', 10, middle=80)
    im.save(out, quality=92)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2], '--night' in sys.argv)
