"""Parts of the driving display for pictures made outside the game: text, round controls and the small map.

Looks follow UiKit.cs and MapView.cs. tools/Showcase/reel.py puts them in place."""
import json, sys
import numpy as np
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
RES = ROOT / 'godot'
MAP = json.loads((RES / 'data/route_map.json').read_text())
IVORY, CITRUS, AMBER, RED, CHARCOAL = '#FBF7E5', '#C2EB5D', '#FFD064', '#FF6B5D', '#242627'
ICONS = 'Steer Gas Brake Horn Left Right Mirror Camera Pause Door Engine Reverse Inspect Fuel Wrench Flag Walk Sorry Pay Refuse Happy Calm Scared Angry Go Home Garage Map Fleet Career Gear Back'.split()
K, H = 3, 640
sheet = Image.open(RES / 'art/ui/Icons.png').convert('RGBA')


def rgb(c): return tuple(int(c[i:i + 2], 16) for i in (1, 3, 5))


def text(d, x, y, s, size, color=IVORY, bold=False, middle=None):
    f = ImageFont.truetype(str(RES / 'art/fonts' / f'Manrope-{"ExtraBold" if bold else "SemiBold"}.ttf'), round(size * K))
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
    disc(im, x, y, w, on or CHARCOAL, .66 if on else .22)
    disc(im, x, y, w, on or IVORY, 1 if on else .62, ring=5)
    s = w * (.34 if w > 90 else .5)
    icon(im, name, x + (w - s) / 2, y + (w - s) / 2, s, '#111315' if on else IVORY, turn)
    text(d, x - 20, y + w + 1, caption, 8, middle=w + 40)


def bare(im, name, x, y, w, on=None, turn=0):
    """Steering wheel and pedals: only the picture, as RoundControl draws them."""
    if on and name != 'Steer':
        x, y, w = x + w * .04, y + w * .04, w * .92
    s = w * 1.05
    i, c = ICONS.index(name), sheet.width // 4
    a = sheet.crop((i % 4 * c, i // 4 * c, i % 4 * c + c, i // 4 * c + c)).getchannel('A').rotate(turn, Image.BICUBIC).resize((round(s * K),) * 2, Image.LANCZOS)
    im.paste(rgb('#111315'), (round((x - w * .025) * K), round((y - w * .025) * K)), a.point(lambda v: int(v * .42)))
    a = a.resize((round(w * K),) * 2, Image.LANCZOS)
    im.paste(rgb(on or IVORY), (round(x * K), round(y * K)), a if on else a.point(lambda v: int(v * .88)))


def minimap(im, x, y, w, px, pz, metres=92, waiting={}):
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
        c = {'Restricted': RED, 'Fuel': AMBER, 'Workshop': IVORY}.get(s['kind'], CITRUS)
        d.ellipse((a - 10, b - 10, a + 10, b + 10), fill=c)
        if waiting.get(s['id']): text(d, a / K + 5, b / K - 6, str(waiting[s['id']]), 8, CITRUS, True)
    a = sheet.width // 4
    arrow = sheet.crop((0, a, a, 2 * a)).getchannel('A').rotate(-90).resize((54, 54), Image.LANCZOS)
    m.paste(rgb(IVORY), (n // 2 - 27, n // 2 - 27), arrow)
    mask = Image.new('L', (n * 4, n * 4))
    ImageDraw.Draw(mask).ellipse((0, 0, n * 4 - 1, n * 4 - 1), fill=255)
    im.paste(m, (round(x * K), round(y * K)), mask.resize((n, n), Image.LANCZOS))
    disc(im, x, y, w, IVORY, .6, ring=5)
