"""Writes the texture set, the sign atlas, the fonts and materials.json.

Raw Poly Haven maps (CC0) are read from ANGKOT_SOURCES/tex, Manrope (OFL) from ANGKOT_SOURCES/font.
Colours in materials.json are linear. Blender previews and the game (Materials.cs) both read that file."""
import json, math, os, random
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / 'godot/art'
TEX = ART / 'textures'
FONTS = ROOT / 'godot/art/fonts'
SRC = Path(os.environ.get('ANGKOT_SOURCES', '/tmp/src'))
FONT = {}


def fonts():
    from fontTools.ttLib import TTFont
    from fontTools.varLib.instancer import instantiateVariableFont
    for name, w in (('SemiBold', 600), ('ExtraBold', 800)):
        p = FONTS / f'Manrope-{name}.ttf'
        f = instantiateVariableFont(TTFont(SRC / 'font/Manrope.ttf'), {'wght': w})
        for r in f['name'].names:
            if r.nameID in (4, 6):
                f['name'].setName(f'Manrope{"-" if r.nameID == 6 else " "}{name}', r.nameID, r.platformID, r.platEncID, r.langID)
        f.save(p)
        FONT[name] = str(p)
    (FONTS / 'OFL.txt').write_text((SRC / 'font/OFL.txt').read_text())


def noise(n, cells, seed):
    """Tileable smooth noise, 0..1."""
    r = np.random.default_rng(seed)
    out, amp, tot = np.zeros((n, n)), 1, 0
    for k in range(4):
        c = cells * 2 ** k
        g = r.random((c, c))
        t = np.arange(n) * c / n
        i = t.astype(int)
        f = t - i
        f = f * f * (3 - 2 * f)
        a = g[i][:, i] * (1 - f) + g[i][:, (i + 1) % c] * f
        b = g[(i + 1) % c][:, i] * (1 - f) + g[(i + 1) % c][:, (i + 1) % c] * f
        out += amp * (a * (1 - f[:, None]) + b * f[:, None])
        tot += amp
        amp *= .5
    return out / tot


def surface(name, src, size=1024, gain=(1, 1, 1), gamma=1.0, puddle=0.0, normal=True):
    a = Image.open(SRC / 'tex' / f'{src}_Diffuse.jpg').convert('RGB').resize((size, size), Image.LANCZOS)
    x = (np.asarray(a) / 255.0) ** gamma * gain
    r = np.asarray(Image.open(SRC / 'tex' / f'{src}_Rough.jpg').convert('L').resize((size, size))) / 255.0
    s = 1 - r
    if puddle:
        n = noise(size, 3, 7)
        wet = np.clip((n - .57) / .08, 0, 1) * puddle
        x *= (1 - .45 * wet)[..., None]
        s = s * (1 - wet) + .93 * wet
    Image.fromarray((np.clip(x, 0, 1) * 255).astype('uint8')).save(TEX / f'{name}.jpg', quality=88)
    Image.fromarray((np.clip(1 - s, 0, 1) * 255).astype('uint8')).resize((size // 2, size // 2)).save(TEX / f'{name}_R.png')
    if normal:
        q = np.asarray(Image.open(SRC / 'tex' / f'{src}_nor_gl.jpg').convert('RGB').resize((size, size), Image.LANCZOS)).astype(float)
        if puddle:
            q = q * (1 - .9 * wet[..., None]) + np.array([128, 128, 255]) * .9 * wet[..., None]
        Image.fromarray(q.astype('uint8')).save(TEX / f'{name}_N.jpg', quality=90)


def leaves():
    """Four sprays of twigs with leaflets, 2 x 2 cells. Single leaves stay readable close to the windscreen."""
    S, K, r = 512, 3, random.Random(41)
    sheet = Image.new('RGBA', (S * 2, S * 2))
    for cell in range(4):
        im = Image.new('RGBA', (S * K, S * K), (62, 88, 34, 0))
        d = ImageDraw.Draw(im)
        c = S * K / 2
        for layer in range(3):                           # dark ones behind, sunlit ones in front
            for i in range((13, 12, 9)[layer]):
                a = i * 2.4 + layer + cell + r.uniform(-.3, .3)
                x, y, n = c + r.uniform(-60, 60) * K, c + r.uniform(-60, 60) * K, r.randint(7, 10)
                bend, step = r.uniform(-.07, .07), (S * K * .5 - 150) / n * r.uniform(.62, 1.0)
                shade = (.50, .78, 1.08)[layer] * r.uniform(.88, 1.12)
                old = r.random() < .025
                for k in range(n):
                    u, v = x + math.cos(a) * step, y + math.sin(a) * step
                    d.line((x, y, u, v), fill=(74, 62, 36, 255), width=max(2, round((5 - 4 * k / n) * K / 2)))
                    x, y, a = u, v, a + bend
                    for s in (-1, 1) if k < n - 1 else (-1, 0, 1):
                        L, w = r.uniform(40, 56) * K * (1 - .25 * k / n) / 1.2, r.uniform(9, 12.5) * K / 1.2
                        b = a + s * r.uniform(.75, 1.05)
                        t = shade * r.uniform(.84, 1.16)
                        base = (168, 140, 52) if old else (92, 128, 46)
                        fill = tuple(min(255, int(q * t)) for q in base) + (255,)
                        e, f = (math.cos(b), math.sin(b)), (-math.sin(b), math.cos(b))
                        q = lambda p, h: (x + e[0] * L * p + f[0] * w * h, y + e[1] * L * p + f[1] * w * h)
                        prof = [(0, 0), (.12, .55), (.35, 1), (.6, .86), (.85, .38), (1.02, 0)]
                        d.polygon([q(p, h) for p, h in prof] + [q(p, -h) for p, h in prof[::-1]], fill=fill)
                        d.polygon([q(p, h) for p, h in prof] + [q(0, 0)], fill=tuple(int(g * .86) for g in fill[:3]) + (255,))
                        d.line((*q(.04, 0), *q(.94, 0)), fill=tuple(min(255, int(g * 1.25)) for g in fill[:3]) + (255,), width=K)
        im = im.resize((S, S), Image.LANCZOS)
        # the colour goes on under the transparent part, or the edges turn dark in the distance
        near = im
        for blur in (2, 6, 20):
            g = im.convert('RGBa').filter(ImageFilter.GaussianBlur(blur)).convert('RGBA')
            g.putalpha(255 if blur == 20 else g.getchannel('A').point(lambda v: min(255, v * 6)))
            near = Image.alpha_composite(g, near) if blur == 2 else Image.alpha_composite(g, near)
        near.putalpha(im.getchannel('A'))
        sheet.paste(near, (cell % 2 * S, cell // 2 * S))
    sheet.save(TEX / 'Leaves.png')


DECALS = ['manhole', 'cracks', 'patch', 'oil', 'tyres', 'litter', 'stain', 'posters']


def decals():
    """Traces of use on road and walls, 4 x 2 cells of 512 px, with alpha."""
    S, g, r = 512, np.random.default_rng(8), random.Random(8)
    sheet = Image.new('RGBA', (S * 4, S * 2))
    soft = lambda seed, n=3: noise(S, n, seed)
    Y, X = np.mgrid[0:S, 0:S] / S - .5
    edge = np.clip((.5 - np.maximum(abs(X), abs(Y))) / .08, 0, 1)

    def plate(rgb, a):
        out = np.zeros((S, S, 4))
        out[..., :3], out[..., 3] = rgb, np.clip(a, 0, 1) * 255
        return Image.fromarray(out.astype('uint8'))
    for i, name in enumerate(DECALS):
        if name == 'manhole':
            im = Image.new('RGBA', (S, S), (30, 30, 30, 0))
            d = ImageDraw.Draw(im)
            d.ellipse((14, 14, S - 14, S - 14), fill=(66, 65, 62, 235)), d.ellipse((44, 44, S - 44, S - 44), fill=(26, 26, 27, 255)), d.ellipse((52, 52, S - 52, S - 52), fill=(74, 72, 69, 255))
            for y in range(76, S - 70, 30):
                for x in range(76, S - 70, 30):
                    if math.hypot(x + 9 - S / 2, y + 9 - S / 2) < 182:
                        d.rounded_rectangle((x, y, x + 18, y + 18), 4, fill=(104, 101, 96, 255) if (x + y) // 30 % 2 else (48, 47, 46, 255))
            d.rounded_rectangle((S / 2 - 78, S / 2 - 24, S / 2 + 78, S / 2 + 24), 6, fill=(74, 72, 69, 255))
            d.text((S / 2, S / 2), 'AIR', fill=(122, 118, 112, 255), font=ImageFont.truetype(str(FONTS / 'Manrope-ExtraBold.ttf'), 40), anchor='mm')
        elif name == 'cracks':
            im = Image.new('RGBA', (S, S), (14, 14, 15, 0))
            d = ImageDraw.Draw(im)
            def crack(x, y, a, w, n):
                for _ in range(n):
                    u, v = x + math.cos(a) * 15, y + math.sin(a) * 15
                    if not (20 < u < S - 20 and 20 < v < S - 20):
                        return
                    d.line((x, y, u, v), fill=(12, 12, 13, 225), width=w)
                    x, y, a = u, v, a + r.uniform(-.55, .55)
                    if r.random() < .16 and n > 5:
                        crack(x, y, a + r.choice([-1, 1]) * r.uniform(.6, 1.3), max(1, w - 1), n // 2)
            for _ in range(4):
                crack(r.uniform(120, 390), r.uniform(120, 390), r.uniform(0, 6.3), 4, 30)
        elif name == 'patch':                            # a repaired rectangle: darker, with a sealed joint
            im = plate((23, 23, 25), .82 * np.clip((.42 - np.maximum(abs(X), abs(Y))) / .012 + soft(3) * 1.2 - .6, 0, 1))
            d = ImageDraw.Draw(im)
            q = [(S * (.5 + a * .42) + r.uniform(-5, 5), S * (.5 + b * .42) + r.uniform(-5, 5)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1), (-1, -1))]
            d.line(q[:4] + q[:1], fill=(9, 9, 10, 240), width=9, joint='curve')
        elif name == 'oil':
            R = np.hypot(X * 1.2, Y) + .16 * (soft(5) - .5)
            im = plate((8, 8, 9), .74 * np.clip((.34 - R) / .14, 0, 1) ** 1.4)
        elif name == 'tyres':
            a = sum(np.exp(-((X - c + .02 * np.sin(Y * 5)) / .035) ** 2) for c in (-.30, .30))
            im = plate((10, 10, 11), .55 * a * np.clip((.5 - abs(Y)) / .22, 0, 1) * (.55 + .6 * soft(6)))
        elif name == 'litter':                           # fallen leaves along the kerb
            im = Image.new('RGBA', (S, S), (80, 70, 30, 0))
            d = ImageDraw.Draw(im)
            for _ in range(150):
                x, y, a, L = r.gauss(256, 105), r.gauss(256, 105), r.uniform(0, 6.3), r.uniform(9, 17)
                if not (20 < x < S - 20 and 20 < y < S - 20):
                    continue
                e, f = (math.cos(a) * L, math.sin(a) * L), (-math.sin(a) * L * .33, math.cos(a) * L * .33)
                t = r.uniform(.6, 1.1)
                c = r.choice([(150, 112, 42), (112, 74, 34), (92, 104, 40), (168, 138, 58)])
                d.polygon([(x - e[0], y - e[1]), (x + f[0], y + f[1]), (x + e[0], y + e[1]), (x - f[0], y - f[1])], fill=tuple(int(v * t) for v in c) + (255,))
        elif name == 'stain':                            # rain streaks below a ledge, dark at the top
            col = np.repeat(np.asarray(Image.fromarray((g.random((1, 46)) * 255).astype('uint8')).resize((S, 1), Image.BICUBIC)) / 255.0, S, 0)
            t = Y + .5
            a = np.clip(col * 1.5 - .35, 0, 1) * np.clip(1.02 - t / (.35 + .65 * col), 0, 1) + .5 * np.clip(1 - t / .10, 0, 1)
            im = plate((34, 36, 28), .62 * a * np.clip((.5 - abs(X)) / .06, 0, 1) * (.6 + .6 * soft(9)))
        else:                                            # small bills on a wall, some torn, only general words
            im = Image.new('RGBA', (S, S), (200, 196, 180, 0))
            for k, (word, sub, bg, fg) in enumerate((('KOST', 'PUTRA PUTRI', '#e9e4d2', '#1c4f8f'), ('SEDOT WC', 'CEPAT', '#f3d23a', '#111315'), ('BADUT', 'ULANG TAHUN', '#e9e4d2', '#b3261e'), ('LES PRIVAT', 'SD SMP', '#cfe3ee', '#1d2a55'), ('DIKONTRAKKAN', 'RUMAH', '#f0ede2', '#111315'), ('PIJAT', 'URUT', '#d9e8c8', '#22502a'))):
                q = Image.new('RGBA', (150, 190), bg)
                d = ImageDraw.Draw(q)
                F = lambda n: ImageFont.truetype(str(FONTS / 'Manrope-ExtraBold.ttf'), n)
                n = 40
                while F(n).getlength(word) > 132: n -= 1
                d.text((75, 62), word, fill=fg, font=F(n), anchor='mm'), d.text((75, 108), sub, fill=fg, font=F(17), anchor='mm')
                for y in (134, 148, 162): d.rectangle((24, y, 126 - (y % 7) * 5, y + 5), fill=fg)
                if k % 3 == 1: d.polygon([(150, 190), (150, 120), (96, 190)], fill=(0, 0, 0, 0))
                q = q.rotate(r.uniform(-6, 6), Image.BICUBIC, expand=True)
                im.alpha_composite(q, (8 + k % 3 * 166, 26 + k // 3 * 238))
        sheet.paste(im, (i % 4 * S, i // 4 * S))
    sheet.save(TEX / 'Decals.png')


def plates():
    """Bogor numbers (F) with random digits: yellow for public vehicles, white or black for private ones."""
    r = random.Random(1911)
    look = dict(y=('#f0b70e', '#111315'), w=('#f3f3ef', '#111315'), b=('#141516', '#f3f3ef'))
    return [(id, 'F %d %s' % (r.randint(1010, 9989), ''.join(r.choice('ABCDEFGHJKLMNPRSTUVW') for _ in range(2))), '%02d·%d' % (r.randint(1, 12), r.randint(27, 30)), *look[k], 3)
            for id, k in (('plat', 'y'), ('plat_angkot', 'y'), ('plat_angkot02', 'y'), ('plat_truk', 'y'), ('plat_mpv', 'w'), ('plat_suv', 'w'), ('plat_sedan', 'y'), ('plat_motor_a', 'b'), ('plat_motor_b', 'w'), ('plat_motor_c', 'b'))]


PLATES = plates()
SIGNS = [  # id, text, small text, background, foreground, aspect
    ('kopi', 'WARUNG KOPI', 'KOPI TUBRUK  •  PISANG GORENG', '#5b2a17', '#ffe6b0', 5), ('sembako', 'TOKO SEMBAKO', 'BERAS  GULA  MINYAK', '#0c5a8a', '#ffffff', 5),
    ('fotokopi', 'FOTOKOPI', 'CETAK  JILID  LAMINASI', '#f2c21a', '#1b2a6b', 5), ('sotomie', 'SOTO MIE', 'NASI  ES TEH  KERUPUK', '#c3261b', '#fff3c9', 5),
    ('apotek', 'APOTEK', 'BUKA SAMPAI MALAM', '#0b7a45', '#ffffff', 5), ('cukur', 'PANGKAS RAMBUT', 'DEWASA  ANAK', '#f4f1e8', '#23272b', 5),
    ('pulsa', 'PULSA & KUOTA', 'AKSESORI PONSEL', '#5a2a84', '#ffe45c', 5), ('kain', 'TOKO KAIN', 'BATIK  KATUN  SERAGAM', '#8a1f3c', '#ffe9d6', 5),
    ('laundry', 'LAUNDRY KILOAN', 'CUCI  SETRIKA', '#1583a8', '#ffffff', 5), ('elektronik', 'ELEKTRONIK', 'SERVIS  KIPAS  LAMPU', '#20242a', '#ff9d2e', 5),
    ('roti', 'TOKO ROTI', 'HANGAT SETIAP PAGI', '#e8b04a', '#4a2410', 5), ('sepatu', 'TOKO SEPATU', 'SANDAL  TAS', '#e8e2d2', '#a02018', 5),
    ('bengkel', 'BENGKEL', 'CAT  KETOK  MESIN', '#1d2226', '#C2EB5D', 5), ('stasiun', 'STASIUN BOGOR', '', '#143a5c', '#ffffff', 7),
    ('jalan', 'JL. KAPTEN MUSLIHAT', '', '#0d5d38', '#ffffff', 6), ('halteA', 'STASIUN BOGOR', 'HALTE TRAYEK 03', '#12507a', '#ffffff', 5), ('halteB', 'DEWI SARTIKA', 'HALTE TRAYEK 03', '#12507a', '#ffffff', 5),
    ('ngetem', 'DILARANG NGETEM', 'NAIK TURUN DI HALTE', '#c3261b', '#ffffff', 4), ('spbu', 'SPBU VETERAN', '', '#b3231c', '#ffffff', 6), ('alunalun', 'ALUN-ALUN', '', '#0d5d38', '#ffffff', 6),
    ('trayek', '03', '', '#fbf7e5', '#111315', 2), *PLATES,
    ('rute', 'BUBULAK - BARANANGSIANG', '', '#111315', '#C2EB5D', 9), ('pump', 'BBM', 'ISI PENUH ATAU ECERAN', '#f3f3ef', '#b3231c', 2), ('masuk', 'MASUK', '', '#143a5c', '#ffffff', 4),
    ('spanduk', 'BUBULAK - BR. SIANG', '', '#f3f3ef', '#1b2a6b', 10), ('atap', '03', '', '#b81f1c', '#ffffff', 2), ('stiker', '03', '', '#f3f3ef', '#c3261b', 2),
    ('atap02', '02', '', '#b81f1c', '#ffffff', 2), ('stiker02', '02', '', '#f3f3ef', '#c3261b', 2), ('spanduk02', 'SUKASARI - BUBULAK', '', '#f3f3ef', '#1b2a6b', 10),
    ('jl_dewi_sartika', 'JL. DEWI SARTIKA', '', '#0d5d38', '#ffffff', 6), ('jl_juanda', 'JL. IR. H. JUANDA', '', '#0d5d38', '#ffffff', 6), ('jl_paledang', 'JL. PALEDANG', '', '#0d5d38', '#ffffff', 6),
    ('jl_mayor_oking', 'JL. MAYOR OKING', '', '#0d5d38', '#ffffff', 6), ('jl_polisi_1', 'JL. POLISI 1', '', '#0d5d38', '#ffffff', 6), ('jpo', 'JPO STASIUN BOGOR', '', '#12507a', '#ffffff', 7),
    ('satpol', 'SATPOL PP', 'KOTA BOGOR', '#3b3a24', '#f4e9b8', 4),
]
# direction boards: rows of (arrow, place, second line)
BOARDS = {
    'arah_stasiun': [('left', 'Stasiun Bogor', ''), ('up', 'Kebun Raya', 'Baranangsiang')],
    'arah_sartika': [('left', 'Pasar Anyar', 'Jl. Dewi Sartika'), ('up', 'Kebun Raya', 'Baranangsiang')],
    'arah_juanda': [('right', 'Baranangsiang', 'Jl. Ir. H. Juanda'), ('right', 'Kebun Raya', 'Ciawi')],
}
# upright plates with a round or square symbol: symbol, first line, second line
PANELS = {
    'larang_berhenti': ('nostop', 'DILARANG', 'BERHENTI'), 'wajib_kanan': ('right', 'BELOK', 'KANAN'), 'zebra': ('walk', 'DAHULUKAN', 'PENYEBERANG'),
    'kereta': ('train', 'AWAS', 'KERETA API'), 'pelan': ('forty', 'BATAS', 'KECEPATAN'),
}


def arrow(d, cx, cy, r, turn, fill):
    """Road sign arrow in a square of half size r. turn: up, left or right."""
    q = [(-.16, 1), (-.16, -.15), (-.62, -.15), (0, -1), (.62, -.15), (.16, -.15), (.16, 1)]
    a = dict(up=0, left=-90, right=90)[turn] * math.pi / 180
    d.polygon([(cx + r * (x * math.cos(a) - y * math.sin(a)), cy + r * (x * math.sin(a) + y * math.cos(a))) for x, y in q], fill=fill)


def board(im, x, y, w, h, rows):
    """Green direction board with one row per direction."""
    d = ImageDraw.Draw(im)
    d.rectangle([x, y, x + w, y + h], fill='#00613a')
    d.rounded_rectangle([x + 12, y + 12, x + w - 12, y + h - 12], 26, outline='#ffffff', width=8)
    rh = (h - 24) / len(rows)
    for i, (turn, big, small) in enumerate(rows):
        cy = y + 12 + rh * (i + .5)
        if i:
            d.rectangle([x + 16, cy - rh / 2 - 3, x + w - 16, cy - rh / 2 + 3], fill='#ffffff')
        arrow(d, x + 105, cy, 66, turn, '#ffffff')
        size = 82
        while d.textlength(big, font=ImageFont.truetype(FONT['ExtraBold'], size)) > w - 240:
            size -= 2
        d.text((x + 205, cy - (30 if small else 0)), big, font=ImageFont.truetype(FONT['ExtraBold'], size), fill='#ffffff', anchor='lm')
        if small:
            d.text((x + 205, cy + 48), small, font=ImageFont.truetype(FONT['SemiBold'], 54), fill='#ffffff', anchor='lm')


def panel(im, x, y, w, h, symbol, one, two):
    d = ImageDraw.Draw(im)
    d.rectangle([x, y, x + w, y + h], fill='#f4f4f0')
    cx, cy, r = x + w / 2, y + w * .5, w * .41
    disc = lambda k, c: d.ellipse([cx - r * k, cy - r * k, cx + r * k, cy + r * k], fill=c)
    font = lambda s: ImageFont.truetype(FONT['ExtraBold'], s)
    if symbol == 'nostop':
        disc(1, '#c3261b'), disc(.80, '#f4f4f0')
        d.text((cx, cy), 'S', font=font(150), fill='#111315', anchor='mm')
        d.line([cx - r * .62, cy - r * .62, cx + r * .62, cy + r * .62], fill='#c3261b', width=24)
    elif symbol == 'forty':
        disc(1, '#c3261b'), disc(.80, '#f4f4f0')
        d.text((cx, cy), '40', font=font(120), fill='#111315', anchor='mm')
    elif symbol == 'right':
        disc(1, '#0d58a6'), arrow(d, cx, cy, r * .72, 'right', '#ffffff')
    elif symbol == 'walk':
        d.rounded_rectangle([cx - r, cy - r, cx + r, cy + r], 18, fill='#0d58a6')
        d.polygon([(cx, cy - r * .86), (cx + r * .92, cy + r * .74), (cx - r * .92, cy + r * .74)], fill='#ffffff')
        d.ellipse([cx - 13, cy - 52, cx + 13, cy - 26], fill='#111315')
        for q in ((cx, cy - 22, cx - 4, cy + 22), (cx - 4, cy + 22, cx - 30, cy + 62), (cx - 4, cy + 22, cx + 26, cy + 62), (cx, cy - 12, cx - 28, cy + 12), (cx, cy - 12, cx + 28, cy + 8)):
            d.line(q, fill='#111315', width=15)
    else:
        d.polygon([(cx, cy - r), (cx + r, cy), (cx, cy + r), (cx - r, cy)], fill='#f2c21a', outline='#111315', width=8)
        d.rounded_rectangle([cx - 40, cy - 46, cx + 40, cy + 34], 14, fill='#111315')
        d.rectangle([cx - 28, cy - 32, cx + 28, cy - 4], fill='#f2c21a')
        d.line([cx - 26, cy + 38, cx - 44, cy + 58], fill='#111315', width=9), d.line([cx + 26, cy + 38, cx + 44, cy + 58], fill='#111315', width=9)
    for i, t in enumerate((one, two)):
        s = 46
        while d.textlength(t, font=font(s)) > w * .90:
            s -= 1
        d.text((cx, y + h * (.77 + .13 * i)), t, font=font(s), fill='#111315', anchor='mm')


ANGKOT_07 = {'trayek': '07', 'atap': '07', 'stiker': '07', 'spanduk': 'CIPARIGI - MERDEKA'}      # what the angkot of route 07 says in place of 03


def signs(route='03'):
    """Shop signs, plates and what is written on the angkot. Route 07 has the same picture with its own number."""
    W, H = 4096, 2048
    im = Image.new('RGB', (W, H), '#808080')
    d = ImageDraw.Draw(im)
    rects, x, y, h = {}, 8, 8, 152
    for id, text, small, bg, fg, ar in SIGNS:
        text = ANGKOT_07.get(id, text) if route == '07' else text
        hh = 70 if id.startswith(('spanduk', 'atap', 'stiker')) else h if ar <= 5 else 118
        if id == 'spanduk':
            x = W                   # the small angkot signs share the last row
        w = int(hh * ar)
        if x + w > W - 8:
            x, y = 8, y + h + 8
        d.rectangle([x, y, x + w, y + hh], fill=bg)
        size = hh * (.86 if ar <= 3 else .62)
        while True:
            f = ImageFont.truetype(FONT['ExtraBold'], int(size))
            if d.textlength(text, font=f) < w * .90:
                break
            size *= .96
        cy = y + hh * (.40 if small else .5)
        d.text((x + w / 2, cy), text, font=f, fill=fg, anchor='mm')
        if small and id.startswith('plat'):
            d.rectangle([x + 4, y + 4, x + w - 4, y + hh - 4], outline=fg, width=4)
        if small:
            s = hh * .16
            while d.textlength(small, font=ImageFont.truetype(FONT['SemiBold'], int(s))) > w * .9:
                s *= .95
            d.text((x + w / 2, y + hh * .80), small, font=ImageFont.truetype(FONT['SemiBold'], int(s)), fill=fg, anchor='mm')
        rects[id] = [round(v, 5) for v in ((x + 1) / W, 1 - (y + hh - 1) / H, (x + w - 1) / W, 1 - (y + 1) / H)] + [ar]
        x += w + 8
    y += h + 8
    x = 8
    for id, rows in BOARDS.items():
        w, hh = 860, 430
        board(im, x, y, w, hh, rows)
        rects[id] = [round(v, 5) for v in ((x + 1) / W, 1 - (y + hh - 1) / H, (x + w - 1) / W, 1 - (y + 1) / H)] + [2]
        x += w + 8
    for id, spec in PANELS.items():
        w, hh = 280, 420
        panel(im, x, y, w, hh, *spec)
        rects[id] = [round(v, 5) for v in ((x + 1) / W, 1 - (y + hh - 1) / H, (x + w - 1) / W, 1 - (y + 1) / H)] + [w / hh]
        x += w + 8
    assert x < W and y + 430 < H, (x, y)
    n = np.tile(noise(2048, 24, 3), (1, 2))
    a = np.asarray(im).astype(float) * (.80 + .28 * n[..., None])
    Image.fromarray(np.clip(a, 0, 255).astype('uint8')).save(TEX / ('Signs.png' if route == '03' else f'Signs_{route}.png'))
    if route != '03':
        return
    (ROOT / 'blender/signs.json').write_text(json.dumps(rects, indent=1))
    print('signs use', y + 430, 'of', H)


INSTITUTIONS = {  # name on the board of public places along the route; private shops carry no real name
    'sdn_bangka': 'SDN BANGKA 3', 'sdn_otista': 'SDN OTISTA', 'al_ikhlas': "MASJID JAMI' AL IKHLAS", 'dhanagun': 'VIHARA DHANAGUN', 'suryakencana': 'LAWANG SURYAKENCANA', 'dayeuh': 'DAYEUH BOGOR', 'kebun_raya': 'KEBUN RAYA BOGOR',
    'kehutanan': 'PLANOLOGI KEHUTANAN', 'museum_tanah': 'MUSEUM TANAH DAN PERTANIAN', 'agro': 'BALAI BESAR INDUSTRI AGRO', 'museum_zoologi': 'MUSEUM ZOOLOGI', 'bpn': 'BADAN PERTANAHAN NASIONAL', 'pajak': 'KANTOR WILAYAH PAJAK', 'kantor_pos': 'KANTOR POS BOGOR',
    'balai_kota': 'BALAI KOTA BOGOR', 'balai_kirti': 'MUSEUM KEPRESIDENAN BALAI KIRTI', 'sman1': 'SMA NEGERI 1 BOGOR', 'pustaka': 'PERPUSTAKAAN PERTANIAN', 'sd_panaragan': 'SDN PANARAGAN 1', 'sd_panaragan2': 'SDN PANARAGAN 2', 'nurul_ikhlas': "MASJID JAMI' NURUL IKHLAS",
    'lelang': 'KANTOR PELAYANAN LELANG', 'diploma': 'KAMPUS DIPLOMA CILIBENDE', 'pasar_gb': 'PASAR GUNUNG BATU', 'nurul_amal': "MASJID JAMI' NURUL AMAL", 'nurul_amal2': 'MASJID NURUL AMAL', 'sd_gb': 'SDN GUNUNG BATU 2', 'alumni': 'GEDUNG ALUMNI', 'smk_infokom': 'SMK INFOKOM',
    'stikes': 'STIKES WIJAYA HUSADA', 'sd_sinbar': 'SDN SINDANG BARANG 2', 'sekolah_pesat': 'SEKOLAH PESAT', 'al_azhar': 'SEKOLAH AL AZHAR', 'distan': 'DINAS PERTANIAN', 'term_laladon': 'TERMINAL LALADON', 'al_madinah': "MASJID JAMI' AL MADINATUL MUNAWAROH",
    'term_bubulak': 'TERMINAL BUBULAK', 'term_bs': 'TERMINAL BARANANGSIANG', 'pos_polisi': 'POS POLISI', 'pasar_bogor': 'PASAR BOGOR', 'hotel': 'HOTEL', 'mall': 'PUSAT BELANJA', 'ruko': 'RUKO DISEWAKAN', 'spbu_loji': 'SPBU SINDANG BARANG LOJI', 'klinik': 'KLINIK', 'kantor': 'KANTOR',
    'ciliwung': 'SUNGAI CILIWUNG', 'cisadane': 'SUNGAI CISADANE', 'jembatan_merah': 'JEMBATAN MERAH', 'spbu_lain': 'SPBU', 'lapas': 'LEMBAGA PEMASYARAKATAN', 'penyeberangan': 'HATI-HATI MENYEBERANG', 'rel100': '100 M PERLINTASAN KERETA API',
    'jalur_bubulak': '03  BARANANGSIANG - BUBULAK', 'jalur_bs': '03  BUBULAK - BARANANGSIANG', 'loket': 'LOKET BUS', 'tunggu': 'RUANG TUNGGU', 'musala': 'MUSALA', 'kantin': 'KANTIN', 'antarkota': 'BUS ANTARKOTA', 'keluar': 'KELUAR', 'bus_jakarta': 'BOGOR - JAKARTA', 'bus_bandung': 'BOGOR - BANDUNG'}
SMALL = ('jalur_bubulak', 'jalur_bs', 'loket', 'tunggu', 'musala', 'kantin', 'antarkota', 'keluar', 'bus_jakarta', 'bus_bandung')      # read from close by
ROUTE_TRADES = [('bakso', 'BAKSO & MIE AYAM', 'ES JERUK', '#c3261b', '#ffe45c'), ('ban', 'TAMBAL BAN', 'ANGIN  OLI', '#20242a', '#f2c21a'), ('bangunan', 'TOKO BANGUNAN', 'CAT  SEMEN  PIPA', '#0c5a8a', '#ffe45c'), ('mebel', 'MEBEL JATI', 'KURSI  LEMARI', '#5b2a17', '#ffe6b0'),
    ('gigi', 'KLINIK GIGI', 'SETIAP HARI', '#f3f3ef', '#1583a8'), ('nasi', 'WARUNG NASI', 'KHAS SUNDA', '#0b7a45', '#ffe45c'), ('motor', 'BENGKEL MOTOR', 'SERVIS  GANTI OLI', '#a02018', '#ffffff'), ('seluler', 'GERAI SELULER', 'PULSA  SERVIS', '#1b2a6b', '#ffffff'),
    ('emas', 'TOKO EMAS', 'JUAL BELI', '#e8b04a', '#7a1410'), ('jahit', 'PENJAHIT', 'SERAGAM  KEBAYA', '#e8e2d2', '#5a2a84'), ('buah', 'TOKO BUAH', 'SEGAR SETIAP HARI', '#2f7a1f', '#ffffff'), ('salon', 'SALON', 'POTONG  CREAMBATH', '#c44d7a', '#ffffff'),
    ('asinan', 'ASINAN BOGOR', 'TALAS  ROTI UNYIL', '#f2c21a', '#7a1410'), ('buku', 'TOKO BUKU', 'ALAT TULIS', '#143a5c', '#ffe6b0')]
ROUTE_BOARDS = {
    'arah_kujang': [('left', 'Pasar Bogor', 'Jl. Otto Iskandardinata'), ('right', 'Warung Jambu', 'Jl. Raya Pajajaran')], 'arah_surken': [('left', 'Sukasari', 'Jl. Suryakencana'), ('up', 'Istana Bogor', 'Jl. Ir. H. Juanda')],
    'arah_muslihat': [('up', 'Stasiun Bogor', 'Jl. Kapten Muslihat'), ('right', 'Air Mancur', 'Jl. Ir. H. Juanda')], 'arah_anyar': [('up', 'Stasiun Bogor', 'Bubulak'), ('right', 'Pasar Anyar', 'Jl. Dewi Sartika')],
    'arah_veteran': [('up', 'Gunung Batu', 'Jl. Veteran'), ('right', 'Merdeka', 'Jl. Perintis Kemerdekaan')], 'arah_gb': [('left', 'Pasir Kuda', 'Jl. Aria Surialaga'), ('up', 'Sindang Barang', 'Bubulak')],
    'arah_laladon': [('left', 'Ciomas', 'Jl. Pagelaran'), ('up', 'Terminal Laladon', 'Bubulak')], 'arah_bubulak': [('up', 'Terminal Bubulak', ''), ('left', 'Dramaga', '')],
}

INSTITUTIONS_07 = {
    'term_merdeka': 'TERMINAL MERDEKA', 'ciparigi': 'CIPARIGI', 'jalur_ciparigi': '07  MERDEKA - CIPARIGI', 'jalur_merdeka': '07  CIPARIGI - MERDEKA', 'loket': 'POS PETUGAS', 'tunggu': 'RUANG TUNGGU', 'kantin': 'KANTIN', 'keluar': 'KELUAR',
    'al_fadhl': 'MASJID AL FADHL', 'al_furqan': 'MASJID AL FURQAN', 'puskesmas': 'PUSKESMAS MERDEKA', 'korem': 'KOREM 061 SURYAKANCANA', 'dinsos': 'DINAS SOSIAL', 'kampus': 'KAMPUS BSI', 'as_sofia': 'MASJID AS SOFIA', 'kel_ciwaringin': 'KELURAHAN CIWARINGIN',
    'bank_kota': 'BPR BANK KOTA BOGOR', 'al_hijri': "MASJID JAMI' AL HIJRI", 'koni': 'GEDUNG KONI', 'pabrik_ban': 'PABRIK BAN', 'al_ikhlas': 'MASJID AL IKHLAS', 'gor': 'GOR PAJAJARAN', 'perpus_or': 'GELANGGANG OLAHRAGA', 'dprd': 'DPRD KOTA BOGOR', 'bpjs': 'KANTOR KETENAGAKERJAAN',
    'balai_uji': 'BALAI PENGUJIAN MUTU', 'bapenda': 'BAPENDA KOTA BOGOR', 'rs': 'PUSAT MEDIS', 'smpn12': 'SMP NEGERI 12', 'al_munawwar': 'MASJID AL MUNAWWAR', 'smpn5': 'SMP NEGERI 5 BOGOR', 'hotel': 'HOTEL', 'rumah_dinas': 'RUMAH DINAS', 'mall': 'PUSAT BELANJA',
    'jambu_dua': 'PLAZA JAMBU DUA', 'bank': 'BANK', 'apartemen': 'APARTEMEN', 'at_taqwa': 'MASJID AT-TAQWA', 'sd_kh': 'SDN KEDUNG HALANG 1', 'arrohmah': 'MADRASAH ARROHMAH', 'kel_kh': 'KELURAHAN KEDUNG HALANG', 'gudang': 'GUDANG', 'nurul_yaqin': 'MASJID NURUL YAQIN',
    'spbu_kh': 'SPBU KEDUNG HALANG', 'spbu_lain': 'SPBU', 'kantor': 'KANTOR', 'cidepit': 'KALI CIDEPIT', 'penyeberangan': 'HATI-HATI MENYEBERANG', 'jpo': 'JPO KEDUNG HALANG', 'air_mancur': 'AIR MANCUR'}
BOARDS_07 = {
    'arah_mawar': [('up', 'Pasar Mawar', 'Jl. Mawar'), ('left', 'Gunung Batu', 'Jl. DR. Sumeru')], 'arah_merdeka': [('up', 'Air Mancur', 'Jl. Merdeka'), ('right', 'Stasiun Bogor', 'Jl. Merdeka')],
    'arah_martadinata': [('up', 'Air Mancur', 'Jl. RE. Martadinata'), ('left', 'Cimanggu', 'Jl. Tentara Pelajar')], 'arah_pemuda': [('up', 'Warung Jambu', 'Jl. Pemuda'), ('right', 'Istana Bogor', 'Jl. Jend. Sudirman')],
    'arah_dadali': [('up', 'Warung Jambu', 'Jl. Dadali'), ('right', 'Taman Sempur', 'Jl. Merak')], 'arah_tubun': [('up', 'Kedung Halang', 'Jl. K.S. Tubun'), ('right', 'Baranangsiang', 'Jl. Raya Pajajaran')],
    'arah_sholeh': [('up', 'Kedung Halang', 'Ciparigi'), ('left', 'Cimanggu', 'Jl. Sholeh Iskandar')], 'arah_ciparigi': [('up', 'Ciparigi', 'Jl. Raya Kedung Halang'), ('right', 'Jakarta', 'Jl. Raya Bogor')],
}


def route_signs(route='03'):
    """Boards of the whole route: stops, streets and public places as they are in the map data."""
    first = route == '03'
    material, tag = 'Signs route' if first else 'Signs route ' + route, '' if first else '_' + route
    institutions, boards = (INSTITUTIONS, ROUTE_BOARDS) if first else (INSTITUTIONS_07, BOARDS_07)
    W = H = 4096
    m = json.loads((ROOT / f'godot/data/route_map{tag}.json').read_text())
    im = Image.new('RGB', (W, H), '#808080')
    d = ImageDraw.Draw(im)
    rects, at = {}, [8, 8]
    # id, text, small text, background, letters, height in pixels, aspect
    todo = [('stop_' + s['id'], s['label'].upper().split(', ')[0], 'HALTE TRAYEK ' + route, '#12507a', '#ffffff', 140, 5) for s in m['stops'] if s['kind'] in ('Halte', 'End')]
    todo += [(id, t, s, a, b, 140, 5) for id, t, s, a, b in ROUTE_TRADES if first]
    names = {}
    for s in m['streets']:
        if s['label'] and s['width'] > 4.4:
            names.setdefault(s['label'].upper().replace(' - ', '-'), 'st_' + s['id'])
            if names[s['label'].upper().replace(' - ', '-')] != 'st_' + s['id']:
                continue
    todo += [(id, t, '', '#0d5d38', '#ffffff', 94, 6) for t, id in names.items()]
    todo += [('st_' + s['id'], s['name'].upper(), '', '#0d5d38', '#ffffff', 94, 6) for s in m['sections']]
    look = lambda id: ('#f2c21a', '#111315') if id in ('rel100', 'penyeberangan', 'jalur_bubulak', 'jalur_bs', 'jalur_ciparigi', 'jalur_merdeka', 'keluar') else ('#0a0c10', '#ffb43c') if id.startswith('bus_') else ('#b3231c', '#ffffff') if id.startswith('spbu') else ('#12507a', '#ffffff') if id in ('ciliwung', 'cisadane', 'jembatan_merah', 'cidepit', 'jpo') else ('#7a1410', '#ffd064') if id in ('dhanagun', 'suryakencana', 'dayeuh') else ('#e9e6da', '#23272b') if len(id) % 3 == 0 else ('#143a5c', '#ffffff') if len(id) % 3 == 1 else ('#1f4a33', '#fff6dc')
    todo += [('pl_' + id, t, '', *look(id), 66 if id in SMALL else 100, 8) for id, t in institutions.items()]
    row = 0
    for id, text, small, bg, fg, h, ar in todo:
        w = int(h * ar)
        if at[0] + w > W - 8 or row and row != h:
            at = [8, at[1] + row + 8]
        row = h
        x, y = at
        d.rectangle([x, y, x + w, y + h], fill=bg)
        size = h * .62
        while d.textlength(text, font=ImageFont.truetype(FONT['ExtraBold'], int(size))) > w * .92:
            size *= .96
        d.text((x + w / 2, y + h * (.40 if small else .5)), text, font=ImageFont.truetype(FONT['ExtraBold'], int(size)), fill=fg, anchor='mm')
        if small:
            d.text((x + w / 2, y + h * .80), small, font=ImageFont.truetype(FONT['SemiBold'], int(h * .16)), fill=fg, anchor='mm')
        rects[id] = [round(v, 5) for v in ((x + 1) / W, 1 - (y + h - 1) / H, (x + w - 1) / W, 1 - (y + 1) / H)] + [ar, material]
        at[0] += w + 8
    for s in m['streets']:                               # streets that meet the route twice share a board
        t = s['label'].upper().replace(' - ', '-')
        if t in names:
            rects['st_' + s['id']] = rects[names[t]]
    x, y = 8, at[1] + row + 8
    for id, rows in boards.items():
        w, h = 760, 380
        if x + w > W - 8:
            x, y = 8, y + h + 8
        board(im, x, y, w, h, rows)
        rects[id] = [round(v, 5) for v in ((x + 1) / W, 1 - (y + h - 1) / H, (x + w - 1) / W, 1 - (y + 1) / H)] + [2, material]
        x += w + 8
    assert y + 388 < H, y
    if y + 388 < 2048:                                   # half the picture is enough
        im, H = im.crop((0, 0, W, 2048)), 2048
        for r in {id(r): r for r in rects.values()}.values():
            r[1], r[3] = round(2 * r[1] - 1, 5), round(2 * r[3] - 1, 5)
    n = np.tile(noise(2048, 24, 3), (H // 2048, 2))
    a = np.asarray(im).astype('float32') * (.82 + .26 * n[..., None]).astype('float32')
    Image.fromarray(np.clip(a, 0, 255).astype('uint8')).save(TEX / f'SignsRoute{tag}.png')
    (ROOT / f'blender/signs_route{tag}.json').write_text(json.dumps(rects, indent=1))
    print(route, len(rects), 'route signs use', y + 440, 'of', H)


def small_maps():
    # speed and fuel dials, 0..100 km/h over 240 degrees and E..F over 100 degrees
    for name, marks, a0, sweep, label in (('Dial_Speed', range(0, 101, 20), 210, -240, 'km/jam'), ('Dial_Fuel', ('E', '', '½', '', 'F'), 140, -100, 'BBM')):
        S = 1024
        im = Image.new('RGB', (S, S), '#0d1113')
        d = ImageDraw.Draw(im)
        c = S / 2
        d.ellipse([20, 20, S - 20, S - 20], outline='#3a4043', width=8)
        marks = list(marks)
        steps = (len(marks) - 1) * 4
        for i in range(steps + 1):
            a = np.radians(a0 + sweep * i / steps)
            big = i % 4 == 0
            r1, r0 = 455, 385 if big else 420
            hot = name == 'Dial_Fuel' and i <= 2
            d.line([c + r0 * np.cos(a), c - r0 * np.sin(a), c + r1 * np.cos(a), c - r1 * np.sin(a)], fill='#ff6b5d' if hot else '#fbf7e5', width=16 if big else 7)
            if big and str(marks[i // 4]):
                d.text((c + 310 * np.cos(a), c - 310 * np.sin(a)), str(marks[i // 4]), font=ImageFont.truetype(FONT['SemiBold'], 92), fill='#fbf7e5', anchor='mm')
        d.text((c, c + 220), label, font=ImageFont.truetype(FONT['SemiBold'], 66), fill='#aab0a8', anchor='mm')
        im.resize((512, 512), Image.LANCZOS).save(TEX / f'{name}.png')
    # paint scratches: grey primer and bare metal streaks, alpha cut
    S = 512
    r = np.random.default_rng(5)
    im = Image.new('RGBA', (S * 2, S * 2), (150, 152, 150, 0))
    d = ImageDraw.Draw(im)
    for k in range(90):
        y = S + r.normal(0, 190)
        x = r.uniform(60, S * 1.4)
        L = r.uniform(120, 700)
        dy = r.normal(0, 16)
        v = int(r.choice([60, 150, 205]))
        d.line([x, y, min(x + L, S * 2 - 40), y + dy], fill=(v, v, v, 255), width=int(r.integers(2, 9)))
    im.resize((S, S), Image.LANCZOS).save(TEX / 'Scratch.png')
    # soft round blob: contact shadow and lamp pool
    y, x = np.mgrid[0:128, 0:128] / 63.5 - 1
    g = np.clip(1 - np.sqrt(x * x + y * y), 0, 1) ** 1.6
    a = np.full((128, 128, 4), 255, 'uint8')
    a[..., 3] = g * 255
    Image.fromarray(a).save(TEX / 'Glow.png')
    # splashed dirt: thick at the lower edge, uneven towards the top
    r = noise(256, 8, 21)
    v = np.linspace(0, 1, 256)[:, None]                  # 0 at the top of the picture
    a = np.zeros((256, 256, 4))
    a[..., :3] = 255
    a[..., 3] = np.clip(v ** 1.6 * 1.15 - (r - .35) * .9 * (1 - v * .5), 0, 1) * 255
    Image.fromarray(a.astype('uint8')).save(TEX / 'Dirt.png')
    # window front with goods, seen through a lit shop
    r = np.random.default_rng(11)
    im = Image.new('RGB', (1024, 512), '#c9a86c')
    d = ImageDraw.Draw(im)
    for row in range(4):
        y = 90 + row * 110
        x = 10
        while x < 1010:
            w, h = int(r.integers(18, 60)), int(r.integers(40, 88))
            col = tuple(int(v) for v in r.integers(50, 235, 3))
            d.rectangle([x, y - h, x + w, y], fill=col)
            d.rectangle([x + 3, y - h * .7, x + w - 3, y - h * .4], fill=tuple(min(255, v + 40) for v in col))
            x += w + int(r.integers(2, 10))
        d.rectangle([0, y, 1024, y + 14], fill='#6b4a2a')
    im = im.filter(ImageFilter.GaussianBlur(1.2))
    im.save(TEX / 'ShopShelf.jpg', quality=88)


ICONS = ['steer', 'gas', 'brake', 'horn', 'left', 'right', 'mirror', 'camera', 'pause', 'door', 'engine', 'reverse', 'inspect', 'fuel', 'wrench', 'flag', 'walk', 'sorry', 'pay', 'refuse', 'happy', 'calm', 'scared', 'angry', 'go',
         'home', 'garage', 'map', 'fleet', 'career', 'gear', 'back',
         'call', 'clock', 'seat', 'check', 'rain', 'crown', 'turn']


def icons():
    """White icons on transparent, 4 cells of 256 px in a row, row by row from the top. Order matches Icon in Pen.cs."""
    S, K = 128, 8                                        # drawn on a 128 grid, saved twice as large
    sheet = Image.new('RGBA', (S * 8, S * 2 * -(-len(ICONS) // 4)), (255, 255, 255, 0))
    for n, name in enumerate(ICONS):
        im = Image.new('L', (S * K, S * K), 0)
        d = ImageDraw.Draw(im)
        p = lambda *v: [(x * K, y * K) for x, y in zip(v[::2], v[1::2])]
        line = lambda w, *v: (d.line(p(*v), fill=255, width=w * K, joint='curve'), [d.ellipse([(x - w / 2) * K, (y - w / 2) * K, (x + w / 2) * K, (y + w / 2) * K], fill=255) for x, y in zip(v[::2], v[1::2])])
        ring = lambda x, y, r, w: d.ellipse([(x - r) * K, (y - r) * K, (x + r) * K, (y + r) * K], outline=255, width=w * K)
        box = lambda x0, y0, x1, y1, r, w=0: d.rounded_rectangle([x0 * K, y0 * K, x1 * K, y1 * K], r * K, **(dict(outline=255, width=w * K) if w else dict(fill=255)))
        if name == 'steer':
            ring(64, 64, 58, 12)
            d.polygon(p(12, 54, 50, 47, 78, 47, 116, 54, 116, 66, 84, 74, 71, 88, 71, 116, 57, 116, 57, 88, 44, 74, 12, 66), fill=255)
            d.ellipse([49 * K, 47 * K, 79 * K, 77 * K], fill=0), ring(64, 62, 11, 4)
        elif name == 'gas':
            box(36, 6, 92, 122, 13)                      # a tall pedal with rubber ribs
            for y in (26, 42, 58, 74, 90, 104):
                d.rounded_rectangle([47 * K, (y - 3) * K, 81 * K, (y + 3) * K], 3 * K, fill=0)
        elif name == 'brake':
            box(6, 30, 122, 98, 14)                      # a wide pedal with rubber ribs
            for x in (28, 46, 64, 82, 100):
                d.rounded_rectangle([(x - 3.5) * K, 44 * K, (x + 3.5) * K, 84 * K], 3 * K, fill=0)
        elif name == 'horn':
            d.polygon(p(20, 52, 40, 52, 66, 30, 66, 98, 40, 76, 20, 76), fill=255)
            for r in (22, 38):
                d.arc([(70 - r) * K, (64 - r) * K, (70 + r) * K, (64 + r) * K], -48, 48, fill=255, width=8 * K)
        elif name in ('left', 'right'):
            q = [22, 64, 62, 28, 62, 50, 106, 50, 106, 78, 62, 78, 62, 100]
            d.polygon(p(*(q if name == 'left' else [128 - v if i % 2 == 0 else v for i, v in enumerate(q)])), fill=255)
        elif name == 'mirror':
            box(16, 38, 112, 82, 20, 8), line(8, 64, 38, 64, 22), line(6, 40, 66, 58, 52), line(6, 58, 70, 72, 58)
        elif name == 'camera':
            box(16, 40, 78, 90, 10), d.polygon(p(84, 60, 112, 42, 112, 88, 84, 70), fill=255)
        elif name == 'pause':
            box(42, 34, 56, 94, 4), box(72, 34, 86, 94, 4)
        elif name == 'door':
            box(34, 18, 94, 110, 8, 8), line(6, 64, 22, 64, 106), box(52, 58, 57, 74, 2), box(71, 58, 76, 74, 2)
        elif name == 'engine':
            d.arc([26 * K, 30 * K, 102 * K, 106 * K], -55, 235, fill=255, width=9 * K), line(9, 64, 18, 64, 60)
        elif name == 'reverse':
            d.text((64 * K, 64 * K), 'R', fill=255, font=ImageFont.truetype(str(FONTS / 'Manrope-ExtraBold.ttf'), 112 * K), anchor='mm')
        elif name == 'inspect':
            ring(54, 54, 32, 9), line(11, 78, 78, 104, 104)
        elif name == 'fuel':
            box(26, 20, 74, 108, 8, 8), box(38, 34, 62, 54, 3), line(8, 74, 62, 88, 62, 88, 88), d.arc([88 * K, 78 * K, 106 * K, 100 * K], 0, 180, fill=255, width=8 * K), line(8, 102, 88, 102, 46, 90, 32), line(8, 18, 108, 82, 108)
        elif name == 'wrench':
            line(15, 38, 92, 78, 50), ring(86, 42, 21, 13), d.polygon(p(86, 42, 112, 10, 122, 40), fill=0), ring(36, 94, 12, 9)
        elif name == 'flag':
            line(9, 34, 18, 34, 110), d.polygon(p(40, 24, 100, 24, 84, 46, 100, 68, 40, 68), fill=255)
        elif name == 'walk':                             # somebody who gets out and walks
            d.ellipse([58 * K, 8 * K, 82 * K, 32 * K], fill=255)
            line(17, 66, 46, 58, 76), line(11, 58, 78, 76, 92, 78, 116), line(11, 57, 78, 48, 98, 32, 114), line(9, 64, 44, 44, 56, 38, 74), line(9, 68, 46, 82, 62, 98, 64)
        elif name == 'sorry':                            # two palms together
            d.polygon(p(62, 14, 62, 96, 44, 112, 28, 96, 38, 74, 44, 46), fill=255), d.polygon(p(66, 14, 66, 96, 84, 112, 100, 96, 90, 74, 84, 46), fill=255)
            line(7, 18, 40, 28, 50), line(7, 110, 40, 100, 50), line(7, 22, 16, 34, 30), line(7, 106, 16, 94, 30)
        elif name == 'pay':                              # a banknote
            box(8, 34, 120, 94, 8, 8), ring(64, 64, 15, 7), d.ellipse([22 * K, 58 * K, 34 * K, 70 * K], fill=255), d.ellipse([94 * K, 58 * K, 106 * K, 70 * K], fill=255)
        elif name == 'refuse':
            line(15, 34, 34, 94, 94), line(15, 94, 34, 34, 94)
        elif name == 'go':                               # drives on: two chevrons
            line(13, 28, 30, 60, 64, 28, 98), line(13, 66, 30, 98, 64, 66, 98)
        elif name == 'home':
            d.polygon(p(64, 14, 116, 62, 12, 62), fill=255), box(26, 56, 102, 110, 5), d.rectangle([54 * K, 74 * K, 74 * K, 111 * K], fill=0)
        elif name == 'garage':                           # an angkot from the front
            box(20, 26, 108, 100, 16), box(30, 94, 46, 114, 4), box(82, 94, 98, 114, 4), box(46, 12, 82, 24, 4)
            d.rounded_rectangle([30 * K, 36 * K, 98 * K, 62 * K], 7 * K, fill=0)
            for x in (36, 92):
                d.ellipse([(x - 7) * K, 73 * K, (x + 7) * K, 87 * K], fill=0)
        elif name == 'map':
            line(8, 16, 30, 48, 18, 80, 30, 112, 18, 112, 98, 80, 110, 48, 98, 16, 110, 16, 30), line(7, 48, 18, 48, 98), line(7, 80, 30, 80, 110)
        elif name == 'fleet':                            # two of them
            box(8, 44, 76, 100, 11), box(16, 94, 28, 110, 3), box(56, 94, 68, 110, 3), d.rounded_rectangle([17 * K, 53 * K, 67 * K, 72 * K], 5 * K, fill=0)
            d.polygon(p(48, 22, 110, 22, 120, 32, 120, 86, 84, 86, 84, 38, 74, 36, 38, 36), fill=255), box(102, 80, 114, 96, 3)
        elif name == 'career':
            d.polygon(p(*[v for i in range(10) for v in (64 + (56 if i % 2 == 0 else 24) * math.sin(math.pi * i / 5), 68 - (56 if i % 2 == 0 else 24) * math.cos(math.pi * i / 5))]), fill=255)
        elif name == 'gear':
            for i in range(8):
                a = math.pi * i / 4
                line(20, 64 + 30 * math.cos(a), 64 + 30 * math.sin(a), 64 + 46 * math.cos(a), 64 + 46 * math.sin(a))
            d.ellipse([24 * K, 24 * K, 104 * K, 104 * K], fill=255), d.ellipse([46 * K, 46 * K, 82 * K, 82 * K], fill=0)
        elif name == 'back':
            line(14, 80, 24, 40, 64, 80, 104)
        elif name == 'call':                             # words out of the window
            box(12, 20, 116, 86, 20), d.polygon(p(34, 80, 66, 80, 30, 114), fill=255)
            for x in (38, 64, 90):
                d.ellipse([(x - 8) * K, 45 * K, (x + 8) * K, 61 * K], fill=0)
        elif name == 'clock':
            ring(64, 70, 46, 11), line(10, 64, 46, 64, 72, 82, 82), box(52, 8, 76, 18, 4)
        elif name == 'seat':
            box(34, 14, 66, 78, 13), box(34, 62, 104, 90, 12), line(10, 44, 90, 44, 114), line(10, 94, 90, 94, 114)
        elif name == 'check':
            line(19, 22, 68, 52, 98, 106, 32)
        elif name == 'rain':
            d.ellipse([12 * K, 38 * K, 60 * K, 86 * K], fill=255), d.ellipse([34 * K, 14 * K, 92 * K, 72 * K], fill=255), d.ellipse([72 * K, 38 * K, 118 * K, 84 * K], fill=255), box(34, 56, 98, 85, 8)
            line(8, 42, 98, 34, 118), line(8, 68, 98, 60, 118), line(8, 94, 98, 86, 118)
        elif name == 'crown':
            d.polygon(p(10, 36, 38, 60, 64, 18, 90, 60, 118, 36, 106, 92, 22, 92), fill=255), box(22, 98, 106, 112, 4)
        elif name == 'turn':                             # a phone lying down, and the way to turn it
            box(35, 47, 93, 81, 8, 7), box(80, 59, 84, 69, 2)
            for a in (0, 180):
                d.arc([12 * K, 12 * K, 116 * K, 116 * K], a - 82, a - 22, fill=255, width=9 * K)
                t, r = math.radians(a - 18), 47.5
                tip = lambda da, dr: (64 + (r + dr) * math.cos(t + da), 64 + (r + dr) * math.sin(t + da))
                d.polygon(p(*tip(-0.12, -13), *tip(-0.12, 13), *tip(0.36, 0)), fill=255)
        elif name in ('happy', 'calm', 'scared', 'angry'):
            d.ellipse([10 * K, 10 * K, 118 * K, 118 * K], fill=255)
            dark = lambda x, y, rx, ry: d.ellipse([(x - rx) * K, (y - ry) * K, (x + rx) * K, (y + ry) * K], fill=0)
            cut = lambda w, *v: (d.line(p(*v), fill=0, width=w * K, joint='curve'), [d.ellipse([(x - w / 2) * K, (y - w / 2) * K, (x + w / 2) * K, (y + w / 2) * K], fill=0) for x, y in zip(v[::2], v[1::2])])
            tall = 11 if name == 'scared' else 7
            dark(44, 54, 7, tall), dark(84, 54, 7, tall)
            if name == 'happy':
                d.chord([36 * K, 52 * K, 92 * K, 102 * K], 0, 180, fill=0)
            elif name == 'calm':
                cut(8, 44, 86, 84, 86)
            elif name == 'scared':
                dark(64, 90, 11, 14), cut(6, 32, 36, 48, 30), cut(6, 96, 36, 80, 30)
            else:
                d.arc([42 * K, 78 * K, 86 * K, 118 * K], 200, 340, fill=0, width=8 * K), cut(8, 32, 34, 54, 44), cut(8, 96, 34, 74, 44)
        im = im.resize((S * 2, S * 2), Image.LANCZOS)
        cell = Image.new('RGBA', (S * 2, S * 2), (255, 255, 255, 0))
        cell.putalpha(im)
        sheet.paste(cell, (n % 4 * S * 2, n // 4 * S * 2))
    out = ROOT / 'godot/art/ui'
    out.mkdir(parents=True, exist_ok=True)
    sheet.save(out / 'Icons.png')


def table():
    M = []

    def add(name, color=(1, 1, 1), smooth=.3, metal=0.0, tex=None, normal=None, **k):
        M.append(dict(name=name, color=list(color), smoothness=smooth, metallic=metal, **({'albedo': tex + '.jpg', 'roughness': tex + '_R.png', 'normal': tex + '_N.jpg'} if tex else {}), **({'normal': normal} if normal else {}), **k))
    # ground
    add('Asphalt', (1, 1, 1), 1, tex='Asphalt', wet=True, shader='road')
    add('Zebra', (.60, .59, .54), .35, wet=True, shader='road')
    add('Road paint', (.62, .60, .54), .35, wet=True, shader='road')
    add('Zone green', (.10, .34, .15), .35, shader='road')
    add('Zone cyan', (.05, .27, .36), .35, shader='road')
    add('Zone yellow', (.62, .42, .05), .3)
    add('Zone red', (.48, .05, .035), .35, shader='road')
    add('Pavers', (1, 1, 1), 1, tex='Pavers', wet=True, shader='grime', dust=0.75, moss=0.25)
    add('Plaza', (1, 1, 1), 1, tex='Plaza', wet=True, shader='grime', dust=0.55, moss=0.15)
    add('Concrete', (.62, .62, .60), 1, tex='Plaster_Grey', shader='grime', dust=0.8, moss=0.5)
    add('Kerb black', (.03, .03, .03), .3, shader='grime', dust=0.8, moss=0.2)
    add('Kerb white', (.66, .66, .62), .3, shader='grime', dust=0.95, moss=0.35)
    add('Grass', (.62, .82, .52), .12, albedo='Grass.png', normal='Grass_N.jpg')
    add('Hedge', (.40, .54, .31), .15, albedo='Hedge.jpg', normal='Grass_N.jpg')
    add('Bark', (1, 1, 1), .15, albedo='Bark.jpg', normal='Bark_N.jpg')
    add('Leaves', (2.1, 2.2, 1.7), .30, albedo='Leaves.png', cutout=True, shader='leaves')
    # buildings
    for n, c, t in (('Wall cream', (1, .93, .76), 'Plaster_White'), ('Wall white', (.92, .94, .92), 'Plaster_White'), ('Wall mint', (.55, .80, .66), 'Plaster_White'), ('Wall blue', (.42, .60, .74), 'Plaster_White'),
                    ('Wall yellow', (1, 1, 1), 'Plaster_Yellow'), ('Wall worn', (1, .95, .88), 'Plaster_Worn'), ('Wall mossy', (1, 1, .95), 'Plaster_Mossy'), ('Wall terracotta', (.78, .36, .22), 'Plaster_White')):
        add(n, c, 1, tex=t, shader='grime', dust=.75, moss=.2 if n == 'Wall mossy' else .5)
    add('Shutter', (.62, .70, .74), 1, tex='Shutter', shader='grime', dust=0.6, moss=0.1)
    add('Shutter green', (.30, .52, .40), 1, tex='Shutter', shader='grime', dust=0.6, moss=0.1)
    add('Shutter worn', (1, 1, 1), 1, tex='Shutter_Worn', shader='grime', dust=0.5, moss=0.1)
    add('Roof tile', (1, 1, 1), 1, tex='Roof', shader='grime', dust=0.5, moss=0.6)
    add('Roof tile old', (.9, .82, .76), 1, tex='Roof_Old', shader='grime', dust=0.6, moss=0.8)
    add('Corrugated', (1, 1, 1), 1, tex='Corrugated', shader='grime', dust=0.7, moss=0.3)
    add('Awning red', (.46, .04, .03), .3, normal='Fabric_N.jpg')
    add('Awning blue', (.03, .13, .36), .3, normal='Fabric_N.jpg')
    add('Awning green', (.03, .22, .10), .3, normal='Fabric_N.jpg')
    add('Window dark', (.02, .028, .035), .95, .1)
    add('Window lit', (1, .62, .28), .8, emission=.25, night=2.6)
    add('Window cool', (.72, .86, 1), .8, emission=.2, night=1.7)
    add('Shop shelf', (1, .92, .78), .5, albedo='ShopShelf.jpg', emission=.55, night=1.7)
    add('Frame', (.10, .055, .03), .4)
    add('Frame white', (.72, .72, .69), .4)
    add('Trim stone', (.72, .66, .54), .3)
    add('Signs', (1, 1, 1), .45, albedo='Signs.png', emission=.10, night=.75)
    add('Signs route', (1, 1, 1), .45, albedo='SignsRoute.png', emission=.10, night=.75)
    add('Signs route 07', (1, 1, 1), .45, albedo='SignsRoute_07.png', emission=.10, night=.75)
    add('River', (.085, .075, .040), .90)
    add('Obelisk', (.045, .048, .05), .70)
    add('Lawang red', (.40, .03, .02), .55)
    add('Gold', (.62, .40, .08), .72, .6)
    add('Fence yellow', (.70, .46, .03), .45)
    add('Glass blue', (.05, .13, .17), .97, .35)
    # metal, lamps, general
    add('Letters', (1, .98, .90), .5, emission=.35, night=2.2)
    add('Steel', (.48, .50, .52), .62, .9)
    add('Dark steel', (.06, .065, .07), .5, .6)
    add('Pole green', (.02, .10, .06), .5, .2)
    add('Rust', (.24, .11, .05), .2)
    add('Lamp lens', (1, .74, .42), .8, emission=1.2, night=14)
    add('Neon white', (.85, .95, 1), .8, emission=1.5, night=7)
    add('Signal red', (1, .03, .02), .6, emission=6)
    add('Signal yellow', (1, .55, .02), .6, emission=6)
    add('Signal green', (.05, 1, .25), .6, emission=5)
    add('Signal off', (.02, .025, .022), .6)
    add('Pump red', (.52, .03, .02), .7)
    add('Pump white', (.80, .80, .78), .7)
    add('Wood', (.30, .15, .07), .3)
    add('Clock face', (.85, .82, .72), .5, emission=.3, night=1.2)
    # angkot
    add('Angkot green', (.050, .255, .034), .70, .05, shader='paint', rust=.80, dust=.60)
    add('Angkot green inside', (.075, .30, .045), .50)
    add('Angkot blue', (.018, .150, .400), .70, .05, shader='paint', rust=.95, dust=.75)      # skirt of route 03
    add('Angkot white', (.80, .80, .76), .70, .05, shader='paint', rust=.95, dust=.85)     # skirt of route 07
    add('Angkot orange', (.62, .15, .02), .74, .05, shader='paint', rust=.95, dust=.75)    # skirt of route 02
    add('Road detail', (1, 1, 1), .35, albedo='Decals.png', alpha=1.0)
    add('Road dirt', (.10, .075, .05), .1, albedo='Dirt.png', alpha=.80)
    add('Angkot cream', (.74, .70, .56), .85)
    add('Headliner', (.40, .38, .33), .1, normal='Fabric_N.jpg')
    add('Dash', (.052, .058, .062), .38, normal='Leather_N.jpg')
    add('Dash light', (.14, .15, .15), .34, normal='Leather_N.jpg')
    add('Vinyl', (.060, .105, .115), .46, normal='Leather_N.jpg')
    add('Vinyl accent', (.20, .32, .10), .46, normal='Leather_N.jpg')
    add('Floor mat', (.022, .022, .024), .25, normal='Fabric_N.jpg')
    add('Wheel rim leather', (.045, .047, .050), .5, normal='Leather_N.jpg')
    add('Grip band', (.62, .50, .10), .5, normal='Leather_N.jpg')
    add('Clear glass', (.10, .14, .13), .96, alpha=.10)
    add('Mirror', (.80, .84, .86), .985, 1)
    add('Dial speed', (1, 1, 1), .5, albedo='Dial_Speed.png', emission=.35, night=1.1)
    add('Dial fuel', (1, 1, 1), .5, albedo='Dial_Fuel.png', emission=.35, night=1.1)
    add('Needle', (1, .16, .10), .5, emission=1.0, night=2.6)
    add('Tell green', (.10, 1, .25), .5, emission=5)
    add('Tell off', (.02, .05, .03), .5)
    add('Radio glow', (.25, .85, 1), .5, emission=.9, night=1.6)
    add('Cabin lamp', (1, .86, .62), .6, emission=.2, night=3.0)
    add('Indicator lamp', (1, .36, .02), .85)
    add('Indicator on', (1, .36, .02), .85, emission=9)
    add('Head lamp', (.85, .88, .90), .97, .4)
    add('Head lamp on', (1, .93, .78), .97, emission=16)
    add('Tail lamp', (.42, .008, .01), .92)
    add('Tail glow', (1, .012, .006), .8, emission=1.3)
    add('Brake lamp on', (1, .012, .006), .8, emission=5)
    add('Reverse lamp on', (1, .97, .9), .8, emission=7)
    add('Scratch', (.75, .75, .75), .4, .3, albedo='Scratch.png', alpha=.95)
    add('Contact shadow', (0, 0, 0), 0, albedo='Glow.png', alpha=.62, unlit=True)
    add('Lamp pool', (1, .66, .34), 0, albedo='Glow.png', alpha=.30, unlit=True, additive=True, nightOnly=True)
    add('Brake glow', (1, .05, .02), 0, albedo='Glow.png', alpha=.75, unlit=True, additive=True)
    add('Rain', (.75, .82, .90), 0, alpha=.32, unlit=True)
    add('Marker', (.542, .830, .109), 0, alpha=.55, unlit=True)
    # vehicles and people taken from the earlier, self-made models
    old = [('Black plastic', (.02, .02, .022), .4, 0), ('Paint Silver', (.52, .54, .56), .93, .35), ('Paint White', (.8, .8, .79), .93, .05), ('Paint Taxi', (.1, .42, .66), .93, .05), ('Paint Red', (.38, .02, .02), .93, .05), ('Paint Yellow', (.78, .36, .02), .9, .05),
           ('Paint Black', (.012, .013, .016), .93, .05), ('Paint Navy', (.02, .05, .14), .93, .35), ('Paint Grey', (.13, .14, .15), .93, .35), ('Paint Beige', (.52, .45, .34), .93, .05), ('Paint Maroon', (.16, .012, .02), .93, .2),
           ('Car glass', (.015, .02, .022), .97, .1), ('Trim', (.018, .018, .02), .45, 0), ('Rubber', (.018, .018, .018), .18, 0), ('Alloy', (.62, .63, .65), .8, 1), ('Chrome', (.75, .75, .76), .95, 1), ('Lamp glass', (.9, .9, .85), .8, 0),
           ('Plate', (.85, .85, .83), .4, 0), ('Plate black', (.02, .02, .02), .4, 0), ('Seat', (.025, .024, .024), .4, 0), ('Interior', (.06, .055, .05), .3, 0), ('Sign white', (.9, .9, .9), .4, 0), ('Skin 0', (.40, .25, .165), .42, 0), ('Skin 1', (.52, .345, .24), .42, 0),
           ('Skin 2', (.30, .18, .115), .42, 0), ('Lips', (.30, .125, .10), .5, 0), ('Hair', (.012, .01, .009), .45, 0), ('Teeth', (.62, .58, .50), .6, 0), ('Eyes', (.7, .7, .68), .8, 0), ('Helmet Black', (.015, .015, .017), .88, 0), ('Helmet White', (.78, .78, .77), .88, 0), ('Helmet Green', (.02, .24, .08), .88, 0), ('Visor', (.02, .02, .025), .97, .3)]
    for n, c, s, m in old:
        # private cars are washed now and then
        add(n, c, s, m, **(dict(shader='paint', rust=.10, dust=.55) if n.startswith('Paint') else {}))
    for n, c in (('Green', (.03, .22, .07)), ('Black', (.022, .022, .025)), ('Denim', (.055, .085, .16)), ('Khaki', (.30, .25, .17)), ('Olive', (.19, .155, .085)), ('White', (.72, .72, .70)), ('Maroon', (.22, .025, .03)), ('Orange', (.62, .17, .03)), ('Blue', (.04, .12, .34)),
                 ('Grey', (.17, .17, .18)), ('Batik', (.28, .12, .04)), ('Teal', (.02, .20, .20)), ('Pink', (.55, .16, .20)), ('School', (.36, .38, .40))):
        add('Cloth ' + n, c, .18, normal='Fabric_N.jpg')
    json.dump(dict(materials=M), open(ART / 'materials.json', 'w'), indent=1)
    print(len(M), 'materials')


if __name__ == '__main__':
    fonts()
    surface('Asphalt', 'clean_asphalt', 2048, gain=(.80, .81, .84), puddle=.62)
    surface('Pavers', 'square_pavers', 2048, gain=(.85, .85, .85), puddle=.4)
    surface('Plaza', 'patterned_paving_02', gain=(.9, .9, .9))
    surface('Plaster_White', 'white_plaster_02', 512)
    surface('Plaster_Yellow', 'yellow_plaster', 512)
    surface('Plaster_Worn', 'worn_plaster_wall', 1024)
    surface('Plaster_Mossy', 'worn_mossy_plasterwall', 1024)
    surface('Plaster_Grey', 'plastered_wall_04', 512)
    surface('Shutter', 'painted_metal_shutter')
    surface('Shutter_Worn', 'worn_shutter')
    surface('Roof', 'roof_tiles_14')
    surface('Roof_Old', 'clay_roof_tiles_02')
    surface('Corrugated', 'worn_corrugated_iron', 512)
    Image.open(SRC / 'tex/fabric_leather_02_nor_gl.jpg').resize((512, 512)).save(TEX / 'Leather_N.jpg', quality=90)
    for route in ('03', '07'):
        signs(route), route_signs(route)
    leaves()
    decals()
    icons()
    small_maps()
    table()
