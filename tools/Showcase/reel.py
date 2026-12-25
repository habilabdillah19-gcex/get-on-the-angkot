"""Puts the driving display and pages over the Blender pictures and shows them on a phone inside an editor window.

  python3 tools/Showcase/reel.py runs_dir pictures_dir fonts_dir out.mp4
  python3 tools/Showcase/reel.py runs_dir pictures_dir fonts_dir out.jpg second [second ...]     stills to check
Every number comes from the recorded trip, and a control lights up when a thumb of that trip is on it.
fonts_dir holds Inter.ttf and JetBrainsMono.ttf (variable fonts, SIL OFL) for the window; the game uses its own."""
import json, math, re, subprocess, sys
from concurrent.futures import ProcessPoolExecutor
from functools import lru_cache
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = Path(__file__).resolve().parent
SCRIPTS = HERE.parents[1] / 'godot/scripts'
sys.path[:0] = [str(HERE), str(HERE.parents[1] / 'blender')]
import plan
from hud_overlay import AMBER, CHARCOAL, CITRUS, IVORY, K, MAP, RED, RES, bare, control, disc, icon, minimap, rgb, text

# the phone screen: 360 x 780 dp, with the status bar above the part that the game uses
W, FULL, BAR = 360 * K, 780 * K, 30 * K
H = FULL - BAR
GRAPHITE = '#111315'
TONE = {'Good': CITRUS, 'Warn': AMBER, 'Bad': RED, 'Info': IVORY}
ACTION = {'Door': 'Door', 'Engine': 'Engine', 'Reverse': 'Reverse', 'Inspect': 'Inspect', 'Refuel': 'Fuel', 'Repair': 'Wrench', 'Rescue': 'Fuel', 'FinishRit': 'Flag', 'DriveOn': 'Go', 'PayDamage': 'Pay', 'RefusePay': 'Refuse', 'Sorry': 'Sorry'}


@lru_cache(None)
def shade(top, bottom, W=W, FULL=FULL, BAR=BAR):
    y = np.arange(FULL) / K
    s = lambda v: v * v * (3 - 2 * v)
    a = np.maximum(top[0] * s(np.clip(1 - (y - BAR / K) / top[1], 0, 1)), bottom[0] * s(np.clip(1 - (FULL / K - y) / bottom[1], 0, 1)))
    return Image.fromarray(np.repeat((a * 255).astype('u1')[:, None], W, 1))


def width(s, size):
    return ImageFont.truetype(str(RES / 'art/fonts/Manrope-ExtraBold.ttf'), size * K).getlength(s) / K


def bar(im, x, y, w, color, alpha, h=4):
    m = Image.new('L', (round(w * K) * 2, h * K * 2))
    ImageDraw.Draw(m).rounded_rectangle((0, 0, m.width - 1, m.height - 1), m.height // 2, fill=round(255 * alpha))
    im.paste(rgb(color), (round(x * K), round(y * K)), m.resize((m.width // 2, m.height // 2), Image.LANCZOS))


def places(wide, high):
    """HudLayout.cs for the right hand: left, top and size of every control in dp."""
    low = lambda x, y, w: (x, high - y - w, w)
    if wide < high:
        return dict(Pause=(304, 6, 48), Camera=(304, 108, 48), Steer=low(12, 18, 116), Left=low(14, 156, 48), Right=low(78, 156, 48), Map=low(14, 230, 84), Brake=low(284, 30, 64), Gas=low(284, 116, 64),
                    Horn=low(222, 38, 48), Mirror=low(222, 116, 48), Action1=low(292, 212, 52), Action2=low(222, 212, 52), Action3=low(152, 212, 52))
    r = wide - 360
    return dict(Pause=(r + 304, 6, 48), Camera=(r + 304, 66, 48), Steer=low(14, 18, 116), Left=low(148, 30, 48), Right=low(212, 30, 48), Map=(r + 206, 8, 84), Brake=low(r + 284, 26, 64), Gas=low(r + 284, 98, 64),
                Horn=low(r + 218, 30, 48), Mirror=low(r + 218, 106, 48), Action1=low(r + 148, 30, 52), Action2=low(r + 148, 106, 52), Action3=low(r + 78, 106, 52))


def display(im, f):
    h = f['hud']
    on = {t[2] for t in f['touch']}
    d = ImageDraw.Draw(im)
    text(d, 17, 9, '03', 18, CITRUS, True)
    text(d, 46, 14, 'BARANANGSIANG → BUBULAK', 10, bold=True)
    text(d, 17, 33, f['clock'], 14, AMBER, True)
    text(d, 66, 35, h['revenue'], 12, bold=True)
    x = 20 + 270 * min(1, max(0, f['progress']))
    d.rectangle((60, 180, 870, 184), fill='#7d7b74')
    d.rectangle((60, 178, x * K, 186), fill=CITRUS)
    for s in f['stops']: disc(im, 20 + 270 * s[0] - 2, 58.7, 4, AMBER if s[1] else IVORY, 1)
    disc(im, x - 5, 55.7, 10, IVORY, 1, ring=5)
    text(d, 17, 68, '%s, RIT %d' % (h['place'].upper(), h['rit']), 8, CITRUS)
    text(d, 17, 84, h['title'], 12, CITRUS if h['tone'] == 'Info' and not h['news'] else TONE[h['tone']], True)
    text(d, 17, 100, h['detail'], 9)
    for i, (name, value, share, tone) in enumerate(h['bars']):
        x, y, w = 17 + i % 2 * 120, 130 + i // 2 * 19, 106
        text(d, x, y - 12, name, 8, bold=True)
        text(d, x + w - width(value, 8), y - 12, value, 8, bold=True)
        bar(im, x, y, w, IVORY, .28)
        if share > 0: bar(im, x, y, max(4, w * share), TONE[tone], 1)
    if h.get('mood'):
        mood, tone = h['mood'].split()
        icon(im, mood, 17 + 120 + 46, 130 - 13.5, 12, TONE[tone])
    if f['redLeft'] > 0: text(d, 150, 37, 'Hijau dalam %.0f dtk' % f['redLeft'], 9, RED)
    if f['low'] and f['phase'] == 'Driving':
        for name, modeled, near in h['stations']:
            if modeled: text(d, 17, 184, name, 9, CITRUS if near else AMBER)
    lit = f['signal'] if f['lit'] else ''
    b, mid, at = im.height / K, im.width / K / 2 if im.width < im.height else im.width / K - 256, places(im.width / K, im.height / K)
    control(im, d, 'Pause', *at['Pause'], '', CITRUS if 'Pause' in on else None)
    control(im, d, 'Camera', *at['Camera'], 'BELAKANG' if f['rig']['rear'] else 'POV', CITRUS if 'Camera' in on else None)
    bare(im, 'Steer', *at['Steer'], CITRUS if 'Steer' in on else None, -f['steer'] * 75)
    bare(im, 'Brake', *at['Brake'], RED if f['brake'] > 0 else None)
    bare(im, 'Gas', *at['Gas'], CITRUS if f['gas'] > 0 else None)
    for n, c, lights in (('Left', 'SEIN KIRI', lit == 'Left' and CITRUS), ('Right', 'SEIN KANAN', lit == 'Right' and CITRUS), ('Horn', 'KLAKSON', f['horn'] < .35 and AMBER), ('Mirror', 'CEK SPION', f['mirror'] and CITRUS)):
        control(im, d, n, *at[n], c, lights or None)
    for i, (name, label) in enumerate(h['actions']):
        key = 'Action%d' % (i + 1)
        control(im, d, 'Walk' if name == 'Inspect' and h.get('stepOut') else ACTION[name], *at[key], label.upper(), CITRUS if key in on or name == 'Reverse' and f['reverse'] else None)
    minimap(im, *at['Map'], f['x'], f['z'], waiting=f['waiting'])
    text(d, mid - 30, b - 62, h['kmh'], 22, TONE[h.get('kmhTone', 'Info')], True, middle=60)
    text(d, mid - 40, b - 34, 'batas %d' % h['limit'] if h['engine'] and 'limit' in h else 'km/jam' if h['engine'] else 'MESIN MATI', 8, middle=80)


def pill(im, x, y, w, h, label, primary=False, pressed=False):
    m = Image.new('L', (round(w * K) * 2, round(h * K) * 2))
    ImageDraw.Draw(m).rounded_rectangle((0, 0, m.width - 1, m.height - 1), m.height // 2, fill=255 if primary else 33)
    color = tuple(round(v * (.78 if pressed else 1)) for v in rgb(CITRUS if primary else IVORY))
    im.paste(color, (round(x * K), round(y * K)), m.resize((m.width // 2, m.height // 2), Image.LANCZOS))
    text(ImageDraw.Draw(im), x, y + h / 2 - 8.5, label, 12, GRAPHITE if primary else IVORY, True, w)


def press(im, from_bottom, label, primary=False, pressed=False):
    pill(im, 28, H / K - 84 - 62 * from_bottom, 304, 50, label, primary, pressed)


def begin(im, title, sub):
    d = ImageDraw.Draw(im)
    text(d, 28, 64, title, 20, bold=True)
    text(d, 28, 92, sub, 10, CITRUS)
    return d


def row(d, y, name, value, color=IVORY):
    text(d, 28, y, name, 11)
    f = ImageFont.truetype(str(RES / 'art/fonts/Manrope-ExtraBold.ttf'), 11 * K)
    text(d, 332 - d.textlength(value, f) / K, y, value, 11, color, True)


def money(v): return ('-' if v < 0 else '') + 'Rp' + f'{abs(v):,}'.replace(',', '.')


def page_welcome(im, f, run, pressed):
    d = begin(im, 'Get On The Angkot', 'Trayek 03, Bubulak ke Baranangsiang')
    for i, line in enumerate(('Senja di Kapten Muslihat. Jemput penumpang di halte, antar', 'sampai ujung segmen, dan bawa pulang setoran.')): text(d, 28, 116 + 15 * i, line, 11)
    press(im, 0, 'Mulai narik', True, pressed)


def page_map(im, f, run, pressed):
    d = begin(im, 'Peta segmen', 'Jl. Kapten Muslihat, Bogor. Data peta \u00a9 kontributor OpenStreetMap')
    y, w, tall = 116, 332, 650
    h = H / K - y - 170
    px, x0, mid = h / tall, 14, -132
    at = lambda x, z: ((x0 + w / 2 + x * px) * K, (y + h / 2 - (z - mid) * px) * K)
    box = (x0 * K, y * K, (x0 + w) * K, (y + h) * K)
    d.rectangle(box, fill='#242627')
    for key, c in (('parks', '#3C623E'), ('sidewalks', '#4A4D4D'), ('buildings', '#5E5B55'), ('roads', '#9A9C98'), ('forecourts', '#86723C')):
        for r in MAP[key]:
            a, b = at(r['minX'], r['maxZ']), at(r['maxX'], r['minZ'])
            a, b = (max(a[0], box[0]), max(a[1], box[1])), (min(b[0], box[2]), min(b[1], box[3]))
            if a[0] < b[0] and a[1] < b[1]: d.rectangle((*a, *b), fill=c)
    for m in MAP['landmarks']:
        a, b = at(m['x'], m['z'])
        bold = not m['label'].startswith('Jl.')
        font = ImageFont.truetype(str(RES / 'art/fonts' / ('Manrope-ExtraBold.ttf' if bold else 'Manrope-SemiBold.ttf')), 8 * K)
        text(d, a / K - (d.textlength(m['label'], font) / K if m['x'] < 0 else 0), b / K - 5.5, m['label'], 8, bold=bold)
    for s in MAP['stops']:
        a, b = at(s['x'], s['z'])
        c = {'Restricted': RED, 'Fuel': AMBER, 'Workshop': IVORY}.get(s['kind'], CITRUS)
        d.ellipse((a - 12, b - 12, a + 12, b + 12), fill=c)
        a, b = a / K, b / K
        if s['kind'] == 'End': text(d, a - 64, b + 10, s['label'], 8, c)
        else: text(d, a + 12, b - 6, s['label'], 8, c)
    a, b = at(f['x'], f['z'])
    icon(im, 'Left', a / K - 9, b / K - 9, 18, IVORY, -90 - math.degrees(f['h']))
    y += h + 8
    for s, modeled, _ in f['hud']['stations']:
        text(d, 28, y, s, 9, CITRUS if modeled else IVORY)
        y += 13
    press(im, 0, 'Tutup peta', True, pressed)


def page_pump(im, f, run, pressed):
    h = f['hud']
    liters = lambda v: ('%.1f' % v).replace('.', ',') + ' L'
    d = begin(im, 'SPBU Veteran', 'Isi %s dari %s' % (liters(h['liters']), liters(f['tank'])))
    row(d, 116, 'Uang', money(h['cash']))
    row(d, 137, 'Harga simulasi', money(h['price']) + ' per liter')
    amounts = [v for v in dict.fromkeys((int(h['room']), 5, 3)) if v <= h['room'] and v * h['price'] <= h['cash']]
    press(im, 0, 'Tidak jadi')
    for i, v in enumerate(amounts): press(im, len(amounts) - i, '%d liter, %s' % (v, money(v * h['price'])), i == 0, pressed and v == 3)


def rows(d, r):
    y = 122
    table = [('Ongkos penumpang', money(r['revenue']), CITRUS)] + [(n, money(-r[k]), AMBER) for n, k in (('Bensin', 'fuel'), ('Bengkel', 'repair'), ('Setoran', 'setoran')) if r[k]]
    table += [('Laba bersih', money(r['net']), RED if r['net'] < 0 else CITRUS), ('Uang', money(r['cash']), IVORY), ('Penumpang diantar', str(r['served']), IVORY),
              ('Kondisi angkot', '%d%%' % r['condition'], IVORY), ('Reputasi', '%d%%' % r['reputation'], RED if r['reputation'] < 60 else IVORY)]
    for name, value, color in table:
        row(d, y, name, value, color)
        y += 21


def page_result(im, f, run, pressed):
    r = run['result']
    rows(begin(im, 'Rit %d selesai' % r['rit'], '%s, hari ke-%d' % (r['clock'], r['day'])), r)
    press(im, 1, 'Rit berikutnya', True)
    press(im, 0, 'Pulang, setor', False, pressed)


def page_day(im, f, run, pressed):
    r = run['day']
    rows(begin(im, 'Hari ke-%d selesai' % r['day'], r['title']), r)
    press(im, 1, 'Belanja dan armada')
    press(im, 0, 'Hari berikutnya', True, pressed)


# page and how dark the street behind it gets, as in Pages.cs
PAGES = {'welcome': (page_welcome, .38), 'map': (page_map, .80), 'pump': (page_pump, .72), 'result': (page_result, .72), 'day': (page_day, .72)}


def drops(im, n):
    """Falling rain outside the windscreen; the roof, mirror and dashboard cover it."""
    layer = Image.new('L', (480, 1040))
    d = ImageDraw.Draw(layer)
    rnd = np.random.default_rng(4)
    for x, y, z in rnd.random((420, 3)):
        fast, long = 26 + 44 * z, 14 + 34 * z
        q = (y * 700 + n * fast) % 700
        slope = (x - .5) * .5
        a = x * 480 + slope * q * .4
        d.line((a, q, a + slope * long, q + long), fill=int(50 + 70 * z), width=1 if z < .8 else 2)
    m = Image.new('L', layer.size)
    q = ImageDraw.Draw(m)
    q.polygon([(0, 190), (480, 162), (480, 628), (0, 614)], fill=255)
    q.polygon([(0, 100), (230, 100), (241, 150), (225, 187), (190, 206), (100, 222), (0, 229)], fill=0)
    layer.paste(0, (0, 0), m.point(lambda v: 255 - v))
    im.paste((206, 214, 226), (0, 0), layer.resize(im.size, Image.BILINEAR))


# ------------------------------------------------------------ the window around the phone

CX, LINE, TOP, FOOT = 798, 30, 136, 1866
SCREEN = (47, 210, 720, 1560)
PANEL, TAB, EDITOR, WHITE, DIM, BLUE = (30, 31, 34), (43, 45, 48), (26, 27, 31), (223, 225, 229), (140, 143, 150), (84, 126, 210)
WORDS = set('using namespace public private protected internal static readonly const sealed class struct interface enum void bool int float double string return if else for foreach in while do new true false null this get set switch case break default continue out ref var is as params'.split())
COLOR = dict(k=(199, 146, 220), t=(78, 190, 165), c=(106, 140, 95), s=(214, 150, 110), n=(180, 205, 160), f=(110, 170, 235), v=(170, 205, 240), p=(200, 203, 208))
TOKEN = re.compile(r'(?P<c>//.*)|(?P<s>"(?:\\.|[^"\\])*")|(?P<n>\b\d[\w.]*)|(?P<w>[A-Za-z_]\w*)|(?P<p>\s+|.)')
FONTS = Path('.')


@lru_cache(None)
def face(name, size, weight):
    f = ImageFont.truetype(str(FONTS / (name + '.ttf')), size)
    f.set_variation_by_axes([weight])
    return f


@lru_cache(None)
def code(file):
    lines, s = (SCRIPTS / file).read_text(encoding='utf-8-sig').split('\n'), 2
    f = face('JetBrainsMono', 20 * s, 430)
    step = f.getlength('x')
    im = Image.new('RGB', ((1080 - CX) * s, (len(lines) + 70) * LINE * s), EDITOR)
    d = ImageDraw.Draw(im)
    for i, line in enumerate(lines):
        y = (i + .5) * LINE * s
        d.text((46 * s, y), str(i + 1), font=f, fill=(92, 96, 104), anchor='rm')
        x, line = 66 * s, line[min(8, len(line) - len(line.lstrip())):]     # the indent of namespace and class is folded away
        for m in TOKEN.finditer(line):
            t, k = m.group(), m.lastgroup
            if x > im.width: break
            if k == 'w': k = 'k' if t in WORDS else 'f' if line[m.end():m.end() + 1] == '(' else 't' if t[0].isupper() else 'v'
            if t.strip(): d.text((x, y), t, font=f, fill=COLOR[k], anchor='lm')
            x += step * len(t)
    return im.resize((im.width // s, im.height // s), Image.LANCZOS), lines


@lru_cache(1)
def window():
    s = 2
    im = Image.new('RGB', (1080 * s, 1920 * s), PANEL)
    d = ImageDraw.Draw(im)
    q = lambda *a: tuple(round(v * s) for v in a)
    t = lambda word, x, y, size, weight, c, a='lm': d.text((x * s, y * s), word, font=face('Inter', size * s, weight), fill=c, anchor=a)
    x0, y0, w, h = SCREEN
    x0, y0, x1, y1 = x0 - 13, y0 - 13, x0 + w + 12, y0 + h + 12
    d.rectangle(q(0, 0, 1080, 73), fill=TAB)
    d.rectangle(q(0, 73, 1080, 125), fill=(37, 38, 42))
    d.line(q(0, 125, 1080, 125), fill=(24, 25, 28), width=s)
    d.rounded_rectangle(q(26, 18, 63, 55), 9 * s, fill=rgb(CITRUS))
    t('03', 44.5, 37, 21, 850, rgb(GRAPHITE), 'mm')
    t('Angkot', 76, 37, 24, 680, WHITE)
    t('main', 172, 37, 22, 450, DIM)
    d.rounded_rectangle(q(430, 15, 727, 60), 9 * s, fill=(58, 60, 65))
    d.rounded_rectangle(q(448, 26, 463, 49), 3 * s, outline=DIM, width=2 * s)
    t('Samsung Galaxy S26', 476, 37, 22, 500, WHITE)
    d.line([q(704, 34), q(710, 41), q(716, 34)], fill=DIM, width=2 * s)
    d.rounded_rectangle(q(756, 15, 849, 60), 9 * s, fill=(58, 60, 65))
    t('app', 802, 37, 22, 500, WHITE, 'mm')
    green = (95, 173, 101)
    d.polygon([q(878, 26), q(878, 50), q(900, 38)], fill=green)
    d.ellipse(q(933, 29, 955, 50), outline=green, width=round(2.5 * s))
    for y, o in ((33, 0), (39, 3), (46, 0)):
        d.line(q(928 - o, y, 934, y), fill=green, width=2 * s)
        d.line(q(954, y, 960 + o, y), fill=green, width=2 * s)
    d.line(q(937, 30, 951, 30), fill=green, width=2 * s)
    d.rounded_rectangle(q(990, 27, 1011, 48), 4 * s, fill=(210, 96, 86))
    t('Running Devices', 50, 99, 22, 500, WHITE)
    d.rectangle(q(42, 120, 235, 124), fill=BLUE)
    d.rectangle(q(CX, 126, 1080, FOOT), fill=EDITOR)
    d.rectangle(q(CX, 120, 1080, 124), fill=BLUE)
    # the phone: shadow, metal edge, side keys, black rim
    m = Image.new('L', im.size)
    ImageDraw.Draw(m).rounded_rectangle(q(x0, y0 + 20, x1, y1 + 32), 94 * s, fill=130)
    m = m.resize((270, 480)).filter(ImageFilter.GaussianBlur(6)).resize(im.size, Image.BICUBIC)
    ImageDraw.Draw(m).rectangle(q(CX, 0, 1080, 1920), fill=0)
    im.paste((12, 12, 14), (0, 0), m)
    edge = (128, 130, 168)
    for a, b in ((537, 728), (791, 903)): d.rounded_rectangle(q(x1 - 3, a, x1 + 7, b), 3 * s, fill=edge)
    d.rounded_rectangle(q(x0, y0, x1, y1), 94 * s, fill=edge)
    d.rounded_rectangle(q(x0 + 4, y0 + 4, x1 - 4, y1 - 4), 90 * s, fill=(6, 6, 8))
    d.rectangle(q(0, FOOT, 1080, 1920), fill=TAB)
    for word, x in (('app  \u203a  angkot', 26), ('Simulasi render, bukan rekaman HP', 250), ('UTF-8', 846), ('4 spasi', 925), ('main', 1010)): t(word, x, 1893, 20, 450, DIM)
    return im.resize((1080, 1920), Image.LANCZOS)


@lru_cache(1)
def glass():
    """Status bar, camera hole and gesture bar of the phone, and the round corners."""
    s, (_, _, w, h) = 3, SCREEN
    corners = Image.new('L', (w * s, h * s))
    ImageDraw.Draw(corners).rounded_rectangle((0, 0, w * s - 1, h * s - 1), 78 * s, fill=255)
    o = Image.new('RGBA', (w * s, h * s), (255, 255, 255, 0))
    d = ImageDraw.Draw(o)
    q = lambda *a: tuple(round(v * s) for v in a)
    white = (255, 255, 255, 255)
    d.ellipse(q(345, 16, 375, 46), fill=(2, 2, 3, 255))
    d.ellipse(q(354, 25, 366, 37), fill=(18, 20, 34, 255))
    d.text(q(48, 31), '17.35', font=face('Inter', 25 * s, 620), fill=white, anchor='lm')
    d.rounded_rectangle(q(624, 18, 673, 44), 13 * s, fill=white)
    d.text(q(648.5, 31), '86', font=face('Inter', 20 * s, 750), fill=(20, 20, 24, 255), anchor='mm')
    for i in range(4): d.rounded_rectangle(q(584 + 7.2 * i, 35 - 5.2 * i, 589 + 7.2 * i, 42), s, fill=white)
    for r in (18, 11.5): d.arc(q(558 - r, 41 - r, 558 + r, 41 + r), -135, -45, fill=white, width=round(3.4 * s))
    d.pieslice(q(553, 35, 563, 45), -135, -45, fill=white)
    d.rounded_rectangle(q(260, h - 12, 460, h - 7), 3 * s, fill=(255, 255, 255, 225))
    return o.resize((w, h), Image.LANCZOS), corners.resize((w, h), Image.LANCZOS)


# ------------------------------------------------------------ frames

class Reel:
    def __init__(self, runs, pictures):
        self.runs, self.pictures, self.pages = {k: json.loads((runs / (k + '.json')).read_text()) for k in {s['run'] for s in plan.SHOTS}}, pictures, {}

    def moment(self, shot, i):
        log = self.runs[shot['run']]['frames']
        k = round((plan.moment(shot, i) - log[0]['t']) / .04)
        return log[min(len(log) - 1, max(0, k))]

    def screen(self, shot, i):
        page = shot.get('page')
        pressed = page and i >= round(shot['sec'] * plan.FPS) - 5
        if (shot['id'], pressed) in self.pages: return self.pages[shot['id'], pressed]
        im = Image.open(self.pictures / ('%s_%04d.png' % (shot['id'], 0 if page else i))).convert('RGB').resize((W, FULL), Image.LANCZOS)
        f = self.moment(shot, i)
        if shot.get('rain'): drops(im, i)
        if page: im.paste(rgb(GRAPHITE), (0, 0, W, FULL), Image.new('L', (W, FULL), round(PAGES[page][1] * 255)))
        else: im.paste((10, 11, 17), (0, 0), shade((.62, 420), (.32, 330)))
        safe = im.crop((0, BAR, W, FULL))
        if page: PAGES[page][0](safe, f, self.runs[shot['run']], pressed)
        else: display(safe, f)
        im.paste(safe, (0, BAR))
        im = im.resize(SCREEN[2:], Image.LANCZOS)
        im.paste(glass()[0], (0, 0), glass()[0])
        if page: self.pages[shot['id'], pressed] = im
        return im

    def frame(self, n):
        for shot in plan.SHOTS:
            count = round(shot['sec'] * plan.FPS)
            if n < count: break
            n -= count
        im = window().copy()
        file, words = shot['code']
        picture, lines = code(file)
        top = round((next(i for i, s in enumerate(lines) if words in s) - 6) * LINE + n * .5)
        top = max(0, top)
        im.paste(picture.crop((0, top, 1080 - CX, top + FOOT - TOP)), (CX, TOP))
        ImageDraw.Draw(im).text((806, 99), file.split('/')[-1], font=face('Inter', 22, 500), fill=WHITE, anchor='lm')
        im.paste(self.screen(shot, n), SCREEN[:2], glass()[1])
        return im


def start(runs, pictures, fonts):
    global reel, FONTS
    FONTS, reel = Path(fonts), Reel(Path(runs), Path(pictures))


def draw(n): return reel.frame(n).tobytes()


def main():
    *source, out = sys.argv[1:5]
    if not out.endswith('.mp4'):
        start(*source)
        seconds = [float(v) for v in sys.argv[5:]]
        sheet = Image.new('RGB', (540 * len(seconds), 960))
        for i, s in enumerate(seconds): sheet.paste(reel.frame(int(s * plan.FPS)).resize((540, 960), Image.LANCZOS), (540 * i, 0))
        sheet.save(out)
        return
    ff = subprocess.Popen(['ffmpeg', '-y', '-loglevel', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', '1080x1920', '-r', str(plan.FPS), '-i', '-', '-c:v', 'libx264', '-preset', 'medium', '-crf', '18',
                           '-pix_fmt', 'yuv420p', '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709', '-vf', 'scale=out_color_matrix=bt709', '-movflags', '+faststart', out], stdin=subprocess.PIPE)
    total = sum(round(s['sec'] * plan.FPS) for s in plan.SHOTS)
    with ProcessPoolExecutor(3, initializer=start, initargs=source) as pool:
        for a in range(0, total, 24):     # one second at a time, so finished frames do not pile up
            for picture in pool.map(draw, range(a, min(total, a + 24))): ff.stdin.write(picture)
    ff.stdin.close()
    sys.exit(ff.wait())


if __name__ == '__main__':
    main()
