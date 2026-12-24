"""Puts the driving display, pages and captions over the Blender pictures and writes the showcase film.

  python3 tools/Showcase/film.py runs_dir pictures_dir out.mp4
  python3 tools/Showcase/film.py runs_dir pictures_dir out.jpg second [second ...]     stills to check
Every number comes from the recorded trip. The display is only drawn where the game shows it: driver
view and rear camera. Outside cameras get captions only."""
import json, math, subprocess, sys
from functools import lru_cache
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parents[1] / 'blender')]
import plan
from hud_overlay import AMBER, CHARCOAL, CITRUS, IVORY, K, MAP, RED, RES, control, disc, icon, minimap, rgb, text

W, H = 1080, 1920
GRAPHITE = '#111315'
TONE = {'Good': CITRUS, 'Warn': AMBER, 'Bad': RED, 'Info': IVORY}
ACTION = {'Door': 'Door', 'Engine': 'Engine', 'Reverse': 'Reverse', 'Inspect': 'Inspect', 'Refuel': 'Fuel', 'Repair': 'Wrench', 'Rescue': 'Fuel', 'FinishRit': 'Flag'}
LABEL, SHORT = 'Render dari model dan simulasi game, bukan rekaman APK', 'Render, bukan rekaman APK'
# (caption, second line, colour). A second line of None shows the message of the game at that moment.
CAPTION = {
    'halte': ('Jemput dan antar di halte', None), 'lane': ('Pindah lajur tanpa sein', 'Kesalahan kecil di jalan ramai'), 'crash': ('Tabrakan punya akibat', None),
    'shop': ('Ketok penyok di bengkel', None), 'board': ('Penumpang baru, ongkos masuk', None), 'fuel': ('Mesin mati, isi bensin', '3 liter, Rp30.000'),
    'jam': ('Macet, motor selap-selip', 'Antrean lampu merah di depan Stasiun'), 'rain': ('Hujan: jalan licin, penumpang ramai', ''), 'end': ('Sampai ujung segmen', 'Semua penumpang turun'),
}


def smooth(t):
    t = min(1, max(0, t))
    return t * t * (3 - 2 * t)


@lru_cache(None)
def shade(top, bottom, flat=0.0):
    y = np.arange(H) / K
    s = lambda v: v * v * (3 - 2 * v)
    a = np.maximum(top[0] * s(np.clip(1 - y / top[1], 0, 1)), bottom[0] * s(np.clip(1 - (H / K - y) / bottom[1], 0, 1)))
    return Image.fromarray(np.repeat((np.maximum(a, flat) * 255).astype('u1')[:, None], W, 1))


def darken(im, top, bottom, flat=0.0, color=(10, 11, 17)):
    im.paste(color, (0, 0), shade(top, bottom, flat))


def width(s, size):
    return ImageFont.truetype(str(RES / 'Fonts/Manrope-ExtraBold.ttf'), size * K).getlength(s) / K


def bar(im, x, y, w, color, alpha, h=5):
    m = Image.new('L', (round(w * K) * 2, h * K * 2))
    ImageDraw.Draw(m).rounded_rectangle((0, 0, m.width - 1, m.height - 1), m.height // 2, fill=round(255 * alpha))
    im.paste(rgb(color), (round(x * K), round(y * K)), m.resize((m.width // 2, m.height // 2), Image.LANCZOS))


def display(im, f, view):
    h = f['hud']
    darken(im, (.62, 420), (.32, 330))
    d = ImageDraw.Draw(im)
    text(d, 17, 8, '03', 25, CITRUS, True)
    text(d, 56, 13, 'BUBULAK → BARANANGSIANG', 14, bold=True)
    text(d, 17, 40, f['clock'], 21, AMBER, True)
    text(d, 92, 42, h['revenue'], 17, bold=True)
    x = 20 + 270 * min(1, max(0, f['progress']))
    d.rectangle((60, 252, 870, 256), fill='#7d7b74')
    d.rectangle((60, 250, x * K, 258), fill=CITRUS)
    for s in (.31, .55, .68, 1): disc(im, 20 + 270 * s - 3, 81.7, 6, IVORY, 1)
    disc(im, x - 6, 78.7, 12, IVORY, 1, ring=5)
    text(d, 17, 92, 'KAPTEN MUSLIHAT / STASIUN, RIT %d' % h['rit'], 10, CITRUS)
    text(d, 17, 114, h['title'], 16, CITRUS if h['tone'] == 'Info' and not h['news'] else TONE[h['tone']], True)
    text(d, 17, 134, h['detail'], 11.5)
    for i, (name, value, share, tone) in enumerate(h['bars']):
        x, y, w = 17 + i % 2 * 142, 169 + i // 2 * 24, 126
        text(d, x, y - 15, name, 10, bold=True)
        text(d, x + w - width(value, 10), y - 15, value, 10, bold=True)
        bar(im, x, y, w, IVORY, .28)
        if share > 0: bar(im, x, y, max(5, w * share), TONE[tone], 1)
    if f['main'] == 'Red' and 90 < f['z'] < 150: text(d, 196, 47, 'Hijau dalam %.0f dtk' % f['redLeft'], 11, RED)
    if f['low'] and f['phase'] == 'Driving':
        text(d, 17, 230, 'PILIH SPBU, JARAK SIMULASI', 10)
        for i, (name, modeled, near) in enumerate(h['stations'][:3]):
            text(d, 17, 245 + 15 * i, name, 11.5, CITRUS if modeled else IVORY if near else AMBER)
    lit = f['signal'] if f['lit'] else ''
    b = H / K
    control(im, d, 'Pause', 304, 6, 48, '')
    control(im, d, 'Camera', 304, 108, 48, 'POV' if view == 'pov' else 'BELAKANG')
    control(im, d, 'Steer', 12, b - 134, 116, 'SETIR', CITRUS if abs(f['steer']) > .02 else None, -f['steer'] * 75)
    for n, x, low, w, c, on in (('Left', 14, 156, 48, 'SEIN KIRI', lit == 'Left' and CITRUS), ('Right', 78, 156, 48, 'SEIN KANAN', lit == 'Right' and CITRUS), ('Brake', 284, 30, 64, 'REM', f['brake'] > 0 and RED),
                               ('Gas', 284, 116, 64, 'GAS', f['gas'] > 0 and CITRUS), ('Horn', 222, 38, 48, 'KLAKSON', f['horn'] < .35 and AMBER), ('Mirror', 222, 116, 48, 'CEK SPION', f['mirror'] and CITRUS)):
        control(im, d, n, x, b - low - w, w, c, on or None)
    for (name, label), x in zip(h['actions'], (292, 222, 152)):
        control(im, d, ACTION[name], x, b - 264, 52, label.upper(), CITRUS if name == 'Reverse' and f['reverse'] else None)
    minimap(im, 14, b - 314, 84, f['x'], f['z'])
    text(d, 150, b - 74, h['kmh'], 30, bold=True, middle=60)
    text(d, 140, b - 36, 'km/jam' if h['engine'] else 'MESIN MATI', 10, middle=80)


def pill(im, x, y, w, h, label, primary=False):
    m = Image.new('L', (round(w * K) * 2, round(h * K) * 2))
    ImageDraw.Draw(m).rounded_rectangle((0, 0, m.width - 1, m.height - 1), m.height // 2, fill=255 if primary else 33)
    im.paste(rgb(CITRUS if primary else IVORY), (round(x * K), round(y * K)), m.resize((m.width // 2, m.height // 2), Image.LANCZOS))
    text(ImageDraw.Draw(im), x, y + h / 2 - 10.5, label, 15, GRAPHITE if primary else IVORY, True, w)


def begin(im, title, sub, dark):
    im.paste(rgb(GRAPHITE), (0, 0, W, H), Image.new('L', (W, H), round(dark * 255)))
    d = ImageDraw.Draw(im)
    text(d, 28, 64, title, 27, bold=True)
    text(d, 28, 102, sub, 13, CITRUS)
    return d


def row(d, y, name, value, color=IVORY):
    text(d, 28, y, name, 14)
    f = ImageFont.truetype(str(RES / 'Fonts/Manrope-ExtraBold.ttf'), 14 * K)
    text(d, 332 - d.textlength(value, f) / K, y, value, 14, color, True)


def money(v): return ('-' if v < 0 else '') + 'Rp' + f'{abs(v):,}'.replace(',', '.')


def page_map(im, f, run):
    d = begin(im, 'Peta segmen', 'Kapten Muslihat, ilustrasi, bukan survei jalan', .80)
    y, metres = 128, 236
    h = max(260, H / K - y - 220)
    w = min(332, h * metres / 320)
    h = w * 320 / metres
    x0, px = 180 - w / 2, w / metres
    at = lambda x, z: ((x0 + w / 2 + x * px) * K, (y + h / 2 - (z - 26) * px) * K)
    box = (x0 * K, y * K, (x0 + w) * K, (y + h) * K)
    d.rectangle(box, fill='#242627')
    for key, c in (('parks', '#3C623E'), ('sidewalks', '#4A4D4D'), ('buildings', '#5E5B55'), ('roads', '#9A9C98'), ('forecourts', '#86723C')):
        for r in MAP[key]:
            a, b = at(r['minX'], r['maxZ']), at(r['maxX'], r['minZ'])
            a, b = (max(a[0], box[0]), max(a[1], box[1])), (min(b[0], box[2]), min(b[1], box[3]))
            if a[0] < b[0] and a[1] < b[1]: d.rectangle((*a, *b), fill=c)
    for s in MAP['stops']:
        a, b = at(s['x'], s['z'])
        d.ellipse((a - 15, b - 15, a + 15, b + 15), fill={'Restricted': RED, 'Fuel': AMBER, 'Workshop': IVORY}.get(s['kind'], CITRUS))
        a, b = a / K, b / K
        if s['kind'] == 'End':
            text(d, a - 170, b + 12, s['label'], 11)
        else:
            text(d, a + 19, b - 8, s['label'], 11)
        if s['kind'] == 'Halte': text(d, a + 19, b + 5, '%d menunggu' % f['hud']['waitA' if s['id'] == 'A' else 'waitB'], 12, CITRUS, True)
    a, b = at(f['x'], f['z'])
    icon(im, 'Left', a / K - 11, b / K - 11, 22, IVORY, -90 - math.degrees(f['h']))
    y += h + 10
    for s, modeled, _ in f['hud']['stations']:
        text(d, 28, y, s, 12, CITRUS if modeled else IVORY)
        y += 17
    pill(im, 28, H / K - 84, 304, 50, 'Tutup peta', True)


def page_result(im, f, run):
    r = run['result']
    d = begin(im, 'Rit %d selesai' % r['rit'], '%s, hari ke-%d' % (r['clock'], r['day']), .72)
    y = 134
    for name, value, color in (('Ongkos penumpang', money(r['revenue']), CITRUS), ('Bensin', money(-r['fuel']), AMBER), ('Bengkel', money(-r['repair']), AMBER), ('Laba bersih', money(r['net']), CITRUS), ('Uang', money(r['cash']), IVORY),
                               ('Penumpang diantar', str(r['served']), IVORY), ('Kondisi angkot', '%d%%' % r['condition'], IVORY), ('Reputasi', '%d%%' % r['reputation'], IVORY)):
        row(d, y, name, value, color)
        y += 25
    pill(im, 28, H / K - 146, 304, 50, 'Rit berikutnya', True)
    pill(im, 28, H / K - 84, 304, 50, 'Pulang, setor')


def page_shop(im, f, run):
    r = run['day']
    begin(im, 'Belanja dan armada', '%s, uang %s' % (r['title'], money(r['cash'])), .72)
    for i, name in enumerate(('Beli angkot sendiri', 'Rem lebih pakem', 'Servis mesin, lebih irit', 'Jok lebih nyaman', 'Tambah angkot armada')):
        pill(im, 28, 128 + 58 * i, 304, 48, name + ', ' + money(r['prices'][i]))
    pill(im, 28, H / K - 84, 304, 50, 'Kembali', True)


def page_title(im, f, run):
    im.paste(rgb(GRAPHITE), (0, 0, W, H), Image.new('L', (W, H), 150))
    d = ImageDraw.Draw(im)
    text(d, 0, 232, 'Get On The', 38, bold=True, middle=360)
    text(d, 0, 274, 'Angkot', 58, CITRUS, True, 360)
    text(d, 0, 352, 'Trayek 03, Bubulak ke Baranangsiang', 14, middle=360)
    text(d, 0, 374, 'Game 3D Android, masih dikembangkan', 12, AMBER, middle=360)


def drops(im, n):
    """Falling rain outside the windscreen; the roof, mirror and dashboard cover it."""
    layer = Image.new('L', (W // 2, H // 2))
    d = ImageDraw.Draw(layer)
    rnd = np.random.default_rng(4)
    for x, y, z in rnd.random((420, 3)):
        fast, long = 26 + 44 * z, 14 + 34 * z
        q = (y * 700 + n * fast) % 700 - 60
        slope = (x - .5) * .5
        a = x * 540 + slope * q * .4
        d.line((a, q, a + slope * long, q + long), fill=int(50 + 70 * z), width=1 if z < .8 else 2)
    m = Image.new('L', layer.size)
    q = ImageDraw.Draw(m)
    q.polygon([(0, 104), (540, 72), (540, 578), (380, 572), (0, 538)], fill=255)
    q.polygon([(24, 126), (60, 100), (250, 86), (280, 110), (264, 172), (226, 194), (60, 206), (28, 176)], fill=0)
    layer.paste(0, (0, 0), m.point(lambda v: 255 - v))
    im.paste((206, 214, 226), (0, 0), layer.resize((W, H), Image.BILINEAR))


@lru_cache(None)
def band(y, half):
    t = np.clip(1 - np.abs(np.arange(H) / K - y) / half, 0, 1)
    return Image.fromarray(np.repeat((.5 * 255 * t * t * (3 - 2 * t)).astype('u1')[:, None], W, 1))


def fade_text(im, alpha, draw):
    if alpha <= 0: return
    layer = im.copy()
    draw(ImageDraw.Draw(layer))
    im.paste(Image.blend(im, layer, alpha) if alpha < 1 else layer)


def caption(im, shot, f, s):
    free = shot['view'] == 'free'
    if shot['id'] == 'dusk':
        def name(d):
            text(d, 0, 240, 'Get On The', 30, bold=True, middle=360)
            text(d, 0, 272, 'Angkot', 46, CITRUS, True, 360)
        fade_text(im, smooth(s / .4) * smooth((2.3 - s) / .4), name)
        fade_text(im, smooth((s - 2.4) / .3), lambda d: text(d, 0, 246, 'Narik senja di Kapten Muslihat', 17, bold=True, middle=360))
        return
    if shot['id'] not in CAPTION: return
    head, sub = CAPTION[shot['id']]
    color = IVORY
    if sub is None:
        h = f['hud']
        sub, color = (h['title'] + ', ' + h['detail'][:1].lower() + h['detail'][1:], TONE[h['tone']]) if h['news'] else ('', IVORY)
    y = 520 if free else 303 if f['low'] else 242
    lines = [sub]
    if width(sub, 13) > 320:    # breaks at the comma nearest the middle
        cut = min((i for i, c in enumerate(sub) if c == ','), key=lambda i: abs(i - len(sub) / 2))
        lines = [sub[:cut + 1], sub[cut + 2:]]

    def words(d):
        text(d, 0, y, head, 20 if free else 17, bold=True, middle=360)
        for i, line in enumerate(lines): text(d, 0, y + (30 if free else 25) + 17 * i, line, 13, color, middle=360)
    fade_text(im, smooth(s / .25), words)


PAGES = {'map': page_map, 'result': page_result, 'shop': page_shop, 'title': page_title}


class Film:
    def __init__(self, runs, pictures):
        self.runs = {k: json.loads((runs / (k + '.json')).read_text()) for k in ('trip', 'rain')}
        self.pictures, self.still = pictures, {}

    def picture(self, shot, i):
        im = Image.open(self.pictures / ('%s_%04d.png' % (shot['id'], i))).convert('RGB').resize((W, H), Image.LANCZOS)
        return im

    def moment(self, shot, i):
        log = self.runs[shot['run']]['frames']
        t = plan.moment(shot, i)
        k = min(len(log) - 1, max(0, round((t - log[0]['t']) / .04)))
        return log[k]

    def frame(self, n):
        for shot in plan.SHOTS:
            count = round(shot['sec'] * plan.FPS)
            if n < count: break
            n -= count
        s = n / plan.FPS
        if shot.get('page'):
            if shot['id'] not in self.still:
                im = self.picture(shot, 0)
                PAGES[shot['page']](im, self.moment(shot, 0), self.runs[shot['run']])
                self.finish(im)
                self.still = {shot['id']: im}
            return self.still[shot['id']]
        im, f = self.picture(shot, n), self.moment(shot, n)
        if shot.get('rain'): drops(im, n)
        if shot['view'] == 'free': darken(im, (.0, 100), (.62, 260))
        else:
            y = 280 if shot['id'] == 'dusk' else 314 if f['low'] else 258
            if shot['id'] == 'dusk' or shot['id'] in CAPTION: im.paste((10, 11, 17), (0, 0), band(y, 80 if shot['id'] == 'dusk' else 62))
            display(im, f, shot['view'])
        caption(im, shot, f, s)
        self.finish(im, shot['view'] != 'free')
        return im

    @staticmethod
    def finish(im, short=False):
        # over the driving display there is only room between the steering and brake controls
        text(ImageDraw.Draw(im), 134 if short else 0, H / K - 15, SHORT if short else LABEL, 9, '#D9D5C5', middle=138 if short else 360)


def main():
    film = Film(Path(sys.argv[1]), Path(sys.argv[2]))
    out = sys.argv[3]
    if out.endswith('.mp4'):
        ff = subprocess.Popen(['ffmpeg', '-y', '-loglevel', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{W}x{H}', '-r', str(plan.FPS), '-i', '-', '-c:v', 'libx264', '-preset', 'medium', '-crf', '19',
                               '-pix_fmt', 'yuv420p', '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709', '-vf', 'scale=out_color_matrix=bt709', '-movflags', '+faststart', out], stdin=subprocess.PIPE)
        for n in range(45 * plan.FPS): ff.stdin.write(film.frame(n).tobytes())
        ff.stdin.close()
        sys.exit(ff.wait())
    seconds = [float(v) for v in sys.argv[4:]]
    sheet = Image.new('RGB', (540 * len(seconds), 960))
    for i, s in enumerate(seconds): sheet.paste(film.frame(int(s * plan.FPS)).resize((540, 960), Image.LANCZOS), (540 * i, 0))
    sheet.save(out)


if __name__ == '__main__':
    main()
