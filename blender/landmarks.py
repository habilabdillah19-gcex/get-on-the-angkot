"""The real buildings along Jalan Kapten Muslihat, east of the station: offices, hospital, police, school,
cathedral and library behind fences, lawns and big trees. Position, width, distance from the street and number of
floors come from tools/map/kapten_muslihat.json; the look is modelled freely (banks and shops carry no brand)."""
import random
from common import *
from build_street import MAP, KERB, MOUTHS, RAIL, floor, win, ac, arch_window, hip, shop, slope_uv

FENCE = 8.7                                              # metres from the middle of the street
LOOK = {                                                 # name on the building, wall, roof, style, floors, fence
    'lapas': ('LEMBAGA PEMASYARAKATAN', 'Wall white', 'tile', 'plain', 2, 'wall'),
    'pln': ('KANTOR LISTRIK', 'Wall white', 'flat', 'fins', 2, 'iron'),
    'aula': ('', 'Wall cream', 'tile', 'plain', 2, 'iron'),
    'taman_topi': ('TAMAN TOPI SQUARE', 'Wall cream', 'flat', 'mall', 2, None),
    'toserba': ('PUSAT BELANJA', 'Wall white', 'flat', 'mall', 3, None),
    'rs_bhayangkara': ('RUMAH SAKIT BHAYANGKARA', 'Wall white', 'flat', 'fins', 2, 'iron'),
    'polresta': ('POLRESTA BOGOR KOTA', 'Wall cream', 'tile', 'columns', 2, 'iron'),
    'polresta_annex': ('', 'Wall cream', 'tile', 'plain', 1, 'iron'),
    'klinik': ('KLINIK MELANIA', 'Wall white', 'tile', 'colonial', 2, 'hedge'),
    'budi_mulia': ('SEKOLAH BUDI MULIA', 'Wall white', 'tile', 'colonial', 2, 'iron'),
    'bank_1': ('BANK', 'Wall white', 'flat', 'glass', 2, 'hedge'),
    'bank_2': ('BANK', 'Wall white', 'flat', 'glass', 3, 'hedge'),
    'bank_3': ('BANK', 'Wall cream', 'tile', 'columns', 1, 'hedge'),
    'bank_4': ('BANK', 'Wall cream', 'flat', 'glass', 3, 'hedge'),
    'bank_5': ('BANK', 'Wall white', 'tile', 'columns', 1, 'hedge'),
    'kantor': ('', 'Wall cream', 'tile', 'plain', 2, 'iron'),
    'kemuning_gading': ('GEDUNG KEMUNING GADING', 'Wall cream', 'joglo', 'columns', 1, 'iron'),
    'perpustakaan': ('PERPUSTAKAAN DAN GALERI KOTA BOGOR', 'Wall white', 'flat', 'library', 3, None),
    'bank_6': ('BANK', 'Wall white', 'flat', 'glass', 1, 'hedge'),
}
FLOOR = 3.7


def flat_roof(m, w, d, H, wall):
    m.face([(0, 0, H), (w, 0, H), (w, d, H), (0, d, H)], 'Concrete')
    for x, y, a, b in ((w / 2, .1, w, .2), (w / 2, d - .1, w, .2), (.1, d / 2, .2, d), (w - .1, d / 2, .2, d)):
        m.box((x, y, H + .45), (a, b, .9), wall)
    m.box((w / 2, .06, H + .93), (w + .1, .34, .10), 'Trim stone')
    m.box((w * .7, d * .5, H + .9), (3, 2.4, 1.8), wall)


def building(w, d, name, wall, roof, style, floors, rnd):
    """Front on y = 0 looking to -y, x from 0 to w."""
    m = Mesh()
    H = FLOOR * floors + .5
    for q in (((0, 0), (w, 0)), ((w, 0), (w, d)), ((w, d), (0, d)), ((0, d), (0, 0))):
        (a, b), (c, e) = q
        m.face([(a, b, 0), (c, e, 0), (c, e, H), (a, b, H)], wall)
    m.box((w / 2, d / 2, .3), (w + .2, d + .2, .6), 'Trim stone')
    if roof == 'flat':
        flat_roof(m, w, d, H, wall)
    elif roof == 'joglo':                                # wide low skirt and a steep crown
        hip(m, 0, w, 0, d, H, 2.0, 'Roof tile', 2.0, 6.0)
        hip(m, w * .25, w * .75, d * .25, d * .75, H + 1.6, 3.6, 'Roof tile', .6, d * .2)
    else:
        hip(m, 0, w, 0, d, H, min(4.6, d * .24), 'Roof tile old' if style == 'colonial' else 'Roof tile', 1.1)
    # side windows, seen while driving past
    for f in range(floors):
        for i in range(int(d // 4)):
            for x, s in ((0, -1), (w, 1)):
                y, z = 2 + 4 * i, 1.2 + FLOOR * f
                g = rnd.choice(['Window dark', 'Window lit', 'Window dark', 'Window cool'])
                m.box((x + s * .02, y, z + .8), (.08, 1.7, 1.7), 'Frame white')
                m.box((x + s * .05, y, z + .8), (.06, 1.5, 1.5), g)
                m.box((x + s * .20, y, z + 1.75), (.5, 2.0, .07), 'Trim stone')
    pitch = 3.0
    n = max(3, int(w // pitch))
    pitch = w / n
    mid = n // 2
    for f in range(floors):
        z = .6 + FLOOR * f
        if f:
            m.box((w / 2, -.06, z - .05), (w + .1, .2, .28), 'Trim stone')
        for i in range(n):
            x = pitch * (i + .5)
            lit = rnd.choices([0, 1, 2], [4, 5, 2])[0]
            glass = ('Window dark', 'Window lit', 'Window cool')[lit]
            door = f == 0 and abs(i - mid) < (2 if n > 7 else 1)
            if style in ('glass', 'mall', 'library') and (f == 0 or style != 'mall'):
                h = FLOOR - .55
                m.box((x, -.02, z + h / 2), (pitch - .10, .08, h), glass if f or i % 3 else 'Window lit')
                if style == 'mall':                      # goods behind the glass
                    a, b = x - pitch / 2 + .05, x + pitch / 2 - .05
                    m.face([(a, -.07, z), (b, -.07, z), (b, -.07, z + h), (a, -.07, z + h)], 'Shop shelf', [(0, 0), (pitch / 3.4, 0), (pitch / 3.4, 1), (0, 1)])
                for k in range(4):
                    m.box((x - pitch / 2 + pitch * k / 3, -.09, z + h / 2), (.07, .10, h), 'Frame')
                m.box((x, -.09, z + h * .72), (pitch, .10, .07), 'Frame')
            elif door:
                m.box((x, -.03, z + 1.35), (pitch * .82, .1, 2.7), 'Frame')
                m.box((x, -.07, z + 1.32), (pitch * .74, .08, 2.5), 'Window lit')
                m.box((x, -.12, z + 1.3), (.07, .06, 2.5), 'Frame')
            elif style == 'colonial':
                arch_window(m, x, 0, z + .55, 1.25, 2.3, glass)
                for s in (-1, 1):                        # louvred shutters, open
                    m.box((x + s * 1.02, -.05, z + 1.35), (.52, .06, 1.6), 'Shutter green')
            else:
                win(m, x, z + .75, min(1.9, pitch - .9), 1.6, 0, lit, 2 if style == 'fins' else 3)
                if f and rnd.random() < .3:
                    ac(m, x + .2, z + .1)
    if style == 'fins':
        for i in range(n + 1):
            m.box((min(max(pitch * i, .15), w - .15), -.35, H / 2 + .3), (.28, .8, H - .6), 'Wall white')
        m.box((w / 2, -.4, H + .35), (w + .4, 1.1, .7), 'Awning blue')
    if style == 'library':                               # screen of slim fins over the upper floors
        for i in range(int(w / .55)):
            if abs(.3 + .55 * i - w / 2) > 9.5:
                m.box((.3 + .55 * i, -.62, FLOOR * 2 + .5), (.10, .34, FLOOR * 2 - .5), 'Wood')
        for z in (FLOOR + .8, H - .1):
            m.box((w / 2, -.5, z), (w, .7, .22), 'Wall white')
    if style == 'mall':
        m.box((w / 2, -1.6, FLOOR + .1), (w, 3.4, .35), 'Trim stone')
        m.box((w / 2, -3.32, FLOOR + .1), (w, .06, .5), 'Neon white')
        for i in range(n // 2 + 1):
            m.lathe((min(max(2 * pitch * i, .4), w - .4), -3.0, 0), (0, 0, 1), [(0, .24), (FLOOR, .22)], 'Wall white', 14)
        m.box((w / 2, -.25, FLOOR * 1.9), (w * .7, .4, 1.9), 'Awning red')
    if style in ('columns', 'colonial', 'fins'):         # porch over the doors
        c, a = pitch * (mid + .5), min(w * .3, 5.2)
        for s in (-1, -.34, .34, 1):
            m.lathe((c + s * a, -3.2, 0), (0, 0, 1), [(0, .34), (.5, .34), (.52, .22), (FLOOR - .4, .19), (FLOOR - .2, .30), (FLOOR, .30)], 'Wall white', 16)
        m.box((c, -1.75, FLOOR + .12), (2 * a + 1.2, 3.7, .3), 'Trim stone')
        m.box((c, -1.75, .15), (2 * a + 1.2, 3.6, .3), 'Concrete')
        if roof != 'flat':                               # gable over the porch
            x0, x1, y, z = c - a - .8, c + a + .8, -3.7, FLOOR + .27
            m.face([(x0, y, z), (x1, y, z), (c, y, z + 1.7)], wall)
            for p, q in (((x0, y, z), (c, y, z + 1.7)), ((c, y, z + 1.7), (x1, y, z))):
                r = [p, q, (q[0], .1, q[2]), (p[0], .1, p[2])]
                m.face(r, 'Roof tile', slope_uv(r, 'Roof tile'))
                m.tube([p, q], .09, 'Frame white', 6)
        for i in range(3):
            m.box((c + (i - 1) * a * .7, -1.7, FLOOR - .05), (.8, .12, .05), 'Neon white')
    # height, depth and size of the letters of the name
    size = min(1.25, w * .86 / max(1, len(name)) / .66)
    at = {'fins': (H + .35, -1.02, min(size, .62)), 'mall': (FLOOR * 1.9, -.50, size), 'glass': (H + .35, -.30, min(size, 1.5)), 'library': (H + .75, -.2, 1.15),
          'columns': (FLOOR + .62, -3.76, min(size, .46)), 'colonial': (FLOOR + .62, -3.76, min(size, .46)), 'plain': (H - .75, -.12, min(size, .7))}[style]
    x = pitch * (mid + .5) if style in ('columns', 'colonial') else w / 2
    return m, (x, at[1], at[0], at[2])


def fence(m, trees, side, a, b, kind, rnd):
    """Between pavement and yard from a to b, with a gate in the middle."""
    c = (a + b) / 2
    for y0, y1 in ((a, c - 3.2), (c + 3.2, b)):
        L, y = y1 - y0, (y0 + y1) / 2
        if L < 1:
            continue
        x = side * FENCE
        if kind == 'wall':
            m.box((x, y, 1.9), (.35, L, 3.8), 'Wall white')
            m.box((x, y, 3.85), (.5, L, .14), 'Trim stone')
        else:
            m.box((x, y, KERB + .3), (.3, L, .6), 'Wall white' if kind == 'hedge' else 'Trim stone')
        if kind == 'hedge':
            for i in range(int(L / 1.1)):
                m.ellipsoid((x + side * .5, y0 + 1.1 * (i + .5), KERB + .75), (.5, .75, .62), 'Hedge', 9, 6)
        if kind == 'iron':
            for i in range(int(L / .2)):
                m.box((x, y0 + .2 * i, KERB + 1.2), (.025, .025, 1.25), 'Dark steel')
            for z in (.8, 1.75):
                m.box((x, y, KERB + z), (.05, L, .05), 'Dark steel')
            for i in range(int(L / 4) + 1):
                m.box((x, y0 + L * i / max(1, int(L / 4)), KERB + 1.0), (.42, .42, 2.0), 'Wall white')
                m.box((x, y0 + L * i / max(1, int(L / 4)), KERB + 2.05), (.54, .54, .12), 'Trim stone')
    for y in (c - 3.2, c + 3.2):
        m.box((side * FENCE, y, KERB + 1.25), (.6, .6, 2.5), 'Wall white')
        m.ellipsoid((side * FENCE, y, KERB + 2.72), (.2, .2, .2), 'Lamp lens', 12, 8)


def yard(m, trees, side, a, b, front, rnd):
    """Drive in the middle, lawns left and right of it, big old trees."""
    c, f = (a + b) / 2, abs(front)
    for y0, y1 in ((a, c - 3.2), (c + 3.2, b)):
        if y1 - y0 < 2 or f - FENCE < 4:
            continue
        x0, x1 = sorted((side * (FENCE + .3), side * (f - 3.6)))
        if x1 - x0 < 1.5:
            continue
        floor(m, x0, y0 + .4, x1, y1 - .4, KERB + .06, 'Grass', 5)
        outer = y0 + 1.5 if y0 == a else y1 - 1.5        # trees stand at the edge of the lot, so the front stays in sight
        inner = outer + (11 if y0 == a else -11)
        trees.append((side * (FENCE + rnd.uniform(2.6, 4)), outer, rnd.uniform(0, 360), rnd.uniform(.60, .78)))
        if y1 - y0 > 17:
            trees.append((side * (FENCE + rnd.uniform(3, 5)), inner, rnd.uniform(0, 360), rnd.uniform(.42, .5)))
        for i in range(int((y1 - y0) / 2.6)):
            m.ellipsoid((side * (f - 3.2), y0 + 2.6 * (i + .5), KERB + .3), (.5, .8, .45), rnd.choice(['Hedge', 'Hedge', 'Cloth Pink']), 8, 5)


def garden_lamp(m, floods, x, y, tint='warm'):
    """Lamp post in a yard; the game and the previews put a light on it."""
    m.lathe((x, y, KERB), (0, 0, 1), [(0, .12), (.3, .11), (.34, .05), (3.1, .04), (3.1, 0)], 'Dark steel', 10)
    m.ellipsoid((x, y, KERB + 3.3), (.22, .22, .22), 'Lamp lens', 14, 10)
    floods.append(dict(x=round(x, 2), z=round(y, 2), y=3.6, cool=tint == 'cool'))


def flagpole(m, x, y):
    m.lathe((x, y, KERB), (0, 0, 1), [(0, .5), (.3, .5), (.32, .06), (9, .04), (9.05, 0)], 'Steel', 12)
    for z, mat in ((8.1, 'Pump red'), (7.5, 'Pump white')):
        m.grid([[(x, y - .02 - .3 * k, z + .1 * math.sin(k * 1.1) - .05 * k + d) for k in range(7)] for d in (0, .6)], mat)
        m.grid([[(x + .01, y - .02 - .3 * k, z + .1 * math.sin(k * 1.1) - .05 * k + d) for k in range(7)] for d in (0, .6)], mat, flip=True)


def cathedral(b, rnd):
    """Gereja Katedral: the nave runs along the street, the front with the bell tower looks west, at whoever comes from the station."""
    m = Mesh()
    x0, x1, y0, y1 = b['minX'] + 2.5, b['minX'] + 18.5, b['minZ'] + 6, b['maxZ'] - 7
    cx, H, R, wall = (x0 + x1) / 2, 10.5, 9.0, 'Wall white'
    for x, s in ((x0, -1), (x1, 1)):
        q = [(x, y0, 0), (x, y1, 0), (x, y1, H), (x, y0, H)]
        m.face(q[::-1] if s < 0 else q, wall)
        A, B, C, D = (x + s * .7, y0, H - .5), (x + s * .7, y1, H - .5), (cx, y1, H + R), (cx, y0, H + R)
        r = [A, B, C, D] if s > 0 else [B, A, D, C]
        m.face(r, 'Roof tile old', slope_uv(r, 'Roof tile old'))
        m.box((x + s * .1, (y0 + y1) / 2, H - .45), (.5, y1 - y0, .3), 'Trim stone')
        m.box((x + s * .1, (y0 + y1) / 2, .5), (.4, y1 - y0, 1.0), 'Trim stone')
        n = 9
        for i in range(n + 1):                           # buttresses, stepped
            y = y0 + (y1 - y0) * i / n
            m.box((x + s * .75, y, 3.4), (1.5, .8, 6.8), wall)
            m.box((x + s * .45, y, 7.9), (.9, .8, 2.4), wall)
            for z, t in ((6.85, 1.6), (9.15, 1.0)):
                m.box((x + s * t / 2, y, z), (t, .95, .16), 'Trim stone')
            if i < n:                                    # pointed windows, lit from inside
                pointed(m, (x + s * .02, y + (y1 - y0) / n / 2), 2.4, 1.7, 6.4, 'Window lit', side=s)
    # gable of the front and of the back
    for y, f in ((y0, 1), (y1, -1)):
        q = [(x0, y, 0), (x1, y, 0), (x1, y, H), (cx, y, H + R - .2), (x0, y, H)]
        m.face(q if f > 0 else q[::-1], wall)
    for s in (-1, 1):
        a = cx + s * 5.4
        pointed(m, (a, y0 - .02), 1.0, 1.7, 4.0, 'Window lit', front=True)
        pointed(m, (a, y0 - .02), 6.4, 1.2, 3.6, 'Window lit', front=True)
        m.box((cx + s * 8, y0 - .3, 6.4), (1.3, 1.3, 12.8), wall)
        spire(m, cx + s * 8, y0 - .3, 12.8, .8, 3.2)
        p = [(cx + s * 8.2, y0 - .15, H), (cx, y0 - .15, H + R + .3)]
        m.tube(p, .24, 'Trim stone', 6)
    # round end of the choir
    m.lathe((cx, y1, 0), (0, 0, 1), [(0, 6.2), (9.4, 6.2), (9.4, 6.7), (9.7, 6.7), (15, 0)], wall, 10, smooth=False)
    # bell tower in the middle of the front
    T, t, ty = 21.0, 3.1, y0 - 2.6
    m.box((cx, ty, T / 2), (2 * t, 2 * t, T), wall)
    for z in (1.0, 7.6, 13.2, T - .2):
        m.box((cx, ty, z), (2 * t + .5, 2 * t + .5, .32), 'Trim stone')
    for a in (-1, 1):
        for c in (-1, 1):
            m.box((cx + a * t, ty + c * t, 7.4), (1.0, 1.0, 14.8), wall)
            m.box((cx + a * t, ty + c * t, 14.9), (1.2, 1.2, .2), 'Trim stone')
            spire(m, cx + a * (t - .1), ty + c * (t - .1), T, .55, 3.0)
    f = ty - t - .02
    pointed(m, (cx, f), .5, 2.7, 5.2, 'Wood', front=True)
    pointed(m, (cx, f), 8.4, 1.9, 4.2, 'Window lit', front=True)
    for d in (-1, 1):
        pointed(m, (cx + d * 1.25, f), 14.4, 1.3, 4.6, 'Window dark', front=True)
        pointed(m, (cx - t - .02, ty + d * 1.25), 14.4, 1.3, 4.6, 'Window dark', side=-1)
        pointed(m, (cx + t + .02, ty + d * 1.25), 14.4, 1.3, 4.6, 'Window dark', side=1)
    # Mary with the child in a niche over the door
    m.box((cx, f - .28, 6.25), (.9, .6, .16), 'Trim stone')
    m.lathe((cx, f - .3, 6.33), (0, 0, 1), [(0, .24), (.5, .20), (.85, .17), (1.0, .07), (1.05, .10), (1.2, .11), (1.32, 0)], 'Pump white', 14)
    m.ellipsoid((cx + .15, f - .42, 7.0), (.09, .09, .16), 'Pump white', 8, 6)
    spire(m, cx, ty, T, t * .92, 12.5)
    z = T + 12.5
    m.box((cx, ty, z + .7), (.09, .09, 1.7), 'Dark steel')       # the weathercock
    m.box((cx, ty, z + .9), (.9, .07, .08), 'Dark steel')
    m.ellipsoid((cx, ty, z + 1.8), (.42, .07, .26), 'Dark steel', 10, 6)
    m.ellipsoid((cx + .4, ty, z + 2.1), (.12, .06, .2), 'Dark steel', 8, 5)
    for i in range(4):
        m.box((cx, f - .5 - .4 * i, .22 - .05 * i), (7 + i, .8, .5 - .1 * i), 'Concrete')
    return m


def spire(m, x, y, z, r, h):
    q = [(x + r * 1.15 * math.cos(math.pi * (k + .5) / 4), y + r * 1.15 * math.sin(math.pi * (k + .5) / 4), z) for k in range(8)]
    for k in range(8):
        m.face([q[k], q[(k + 1) % 8], (x, y, z + h)], 'Shutter')


def pointed(m, at, z, w, h, mat, front=False, side=0):
    """Gothic window: two arcs meeting in a point. front looks to -y, side -1/1 looks to -x/+x."""
    n = 8
    spring = h - w * .87
    def ring(k):
        r = w * k
        L = [(-r / 2, 0)] + [(r / 2 - r * math.cos(math.radians(60) * i / n), spring + r * math.sin(math.radians(60) * i / n)) for i in range(n + 1)]
        return L + [(-a, b) for a, b in reversed(L[:-1])]
    def put(u, v, d):
        return (at[0] + u, at[1] - d, z + v) if front else (at[0] + side * d, at[1] + u * side, z + v)
    out, inn = ring(1.25), ring(1.0)
    m.grid([[put(u, v, d) for u, v in L] for L, d in ((out, 0), (out, .16), (inn, .16), (inn, .02))], 'Trim stone', smooth=False, flip=True)
    m.face([put(u, v, .04) for u, v in inn][::-1], mat)
    for u in (0,) if w < 2 else (-w / 6, w / 6):
        k = [put(u - .05, 0, .08), put(u + .05, 0, .08), put(u + .05, h * .93, .08), put(u - .05, h * .93, .08)]
        m.face(k, 'Frame white')
    for v in (.3, .55):
        k = [put(-w / 2, h * v - .03, .09), put(w / 2, h * v - .03, .09), put(w / 2, h * v + .03, .09), put(-w / 2, h * v + .03, .09)]
        m.face(k, 'Frame white')


def landmarks():
    """Builds every lot; returns the trees of the yards as (x, z, turn, scale) and the lamps in front of the buildings."""
    rnd, trees, floods = random.Random(11), [], []
    lots = [b for b in MAP['buildings'] if b['id'].startswith('lot_')]
    ground = Mesh()
    for side, spans in ((1, [(-357, -283), (-273, RAIL['minZ']), (RAIL['maxZ'], -117.5), (-108.5, 152)]), (-1, [(-63, 0), (14, 89), (119, 152)])):
        for a, b in spans:
            floor(ground, min(side * 7.95, side * 62), a, max(side * 7.95, side * 62), b, KERB - .004, 'Plaza', 12)
    floor(ground, -62, 89, -17.6, 119, KERB - .004, 'Plaza', 12)     # behind the filling station
    ground.object('Lots_Ground')
    for b in lots:
        id = b['id'][4:]
        side = 1 if b['minX'] > 0 else -1
        front = b['minX'] if side > 0 else b['maxX']
        w, d = b['maxZ'] - b['minZ'], b['maxX'] - b['minX']
        n = Mesh()
        if id == 'katedral':
            n = cathedral(b, rnd)
            fence(n, trees, side, b['minZ'] - 38, b['maxZ'] - 1, 'iron', rnd)
            yard(n, [], side, b['minZ'] - 38, b['minZ'] - 6, 26, rnd)
            text('GEREJA KATEDRAL BOGOR', (FENCE - .25, b['minZ'] - 6, KERB + 1.15), .62, 'Pump white', (math.pi / 2, 0, -math.pi / 2), name='Lots_Name_katedral', depth=.03)
            n.box((FENCE - .02, b['minZ'] - 6, KERB + 1.1), (.4, 10, 1.2), 'Dark steel')
            for x, y in ((21, b['minZ'] - 6), (34, b['minZ'] - 6), (12.5, b['minZ'] + 14), (12.5, b['minZ'] + 32), (12.5, b['minZ'] + 48)):
                garden_lamp(n, floods, x, y)
            n.object('Lots_katedral')
            continue
        name, wall, roof, style, floors, kind = LOOK[id]
        m, (tx, ty, tz, size) = building(w, d, name, wall, roof, style, floors, rnd)
        # local -y looks at the street
        M = Matrix.Translation((front, b['maxZ'], KERB)) @ Matrix.Rotation(-math.pi / 2, 4, 'Z') if side > 0 else Matrix.Translation((front, b['minZ'], KERB)) @ Matrix.Rotation(math.pi / 2, 4, 'Z')
        n.add(m, M)
        if kind:
            fence(n, trees, side, b['minZ'] - .5, b['maxZ'] + .5, kind, rnd)
        if id not in ('perpustakaan', 'lapas'):
            yard(n, trees, side, b['minZ'], b['maxZ'], front, rnd)
        if id in ('polresta', 'rs_bhayangkara', 'budi_mulia', 'pln', 'kemuning_gading'):
            flagpole(n, side * (FENCE + 2.6), (b['minZ'] + b['maxZ']) / 2 + 4.4)
        if w > 14 and id != 'lapas':
            for q in (.2, .8):
                garden_lamp(n, floods, front - side * 4.6, b['minZ'] + w * q, 'cool' if style in ('glass', 'fins', 'library') else 'warm')
        n.object('Lots_' + id)
        if name:
            p = M @ Vector((tx, ty, tz))
            text(name, p, size, 'Letters' if style != 'mall' else 'Pump white', (math.pi / 2, 0, -math.pi / 2 if side > 0 else math.pi / 2), name='Lots_Name_' + id, depth=.05)
            if style != 'mall' and kind and w > 14:      # and once more on the fence, where a driver reads it
                y = (b['minZ'] + b['maxZ']) / 2 - 7
                L = len(name) * .27 + .6
                q = Mesh()
                q.box((side * FENCE, y, KERB + 1.05), (.5, L, .9), 'Dark steel')
                q.object('Lots_Plate_' + id)
                text(name, (side * (FENCE - .27), y, KERB + 1.05), .40, 'Pump white', (math.pi / 2, 0, -math.pi / 2 if side > 0 else math.pi / 2), name='Lots_Board_' + id, depth=.02)
    return trees, floods
