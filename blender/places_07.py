"""Public places along route 07, from Terminal Merdeka to Ciparigi. Used by build_route.py with ROUTE=07.

Position, width and depth come from the map data; the look is modelled freely, without any brand."""
import math, random
import build_street as B
from build_street import arch_window, floor, KERB
from common import *


def mosque(*a):
    return K.mosque(*a)


K = None                                                 # build_route.py, set by places()
# building id: board, look, wall, roof, floors
PLACES = {
    'R286': ('al_fadhl', mosque), 'R754': ('puskesmas', 'plain', 'Wall white', 'tile', 2), 'R775': ('al_furqan', mosque), 'R836': ('korem', 'colonial', 'Wall white', 'tile', 2), 'R1114': ('dinsos', 'columns', 'Wall white', 'tile', 2),
    'L1379': ('as_sofia', mosque), 'L1481': ('kel_ciwaringin', 'columns', 'Wall cream', 'tile', 1), 'R1507': ('bank_kota', 'glass', 'Wall white', 'flat', 3), 'L2378': ('kantor', 'columns', 'Wall white', 'tile', 2), 'L2755': ('al_hijri', mosque), 'L2818': ('koni', 'fins', 'Wall white', 'flat', 3),
    'L3302': ('pabrik_ban', 'plain', 'Wall white', 'flat', 3), 'L3537': ('al_ikhlas', mosque), 'R3279': ('perpus_or', 'fins', 'Wall white', 'flat', 2), 'L3701': ('dprd', 'columns', 'Wall white', 'joglo', 3), 'R3684': ('bpjs', 'glass', 'Wall white', 'flat', 4),
    'L3869': ('balai_uji', 'plain', 'Wall cream', 'tile', 2), 'L3912': ('bapenda', 'fins', 'Wall white', 'flat', 3), 'L3959': ('rs', 'glass', 'Wall white', 'flat', 4), 'R3880': ('al_munawwar', mosque), 'R4015': ('smpn12', 'colonial', 'Wall white', 'tile', 2),
    'R4304': ('smpn5', 'colonial', 'Wall white', 'tile', 2), 'R4340': ('smpn5', 'colonial', 'Wall cream', 'tile', 2), 'R4388': ('hotel', 'columns', 'Wall white', 'tile', 3), 'R4584': ('rumah_dinas', 'colonial', 'Wall white', 'tile', 1), 'L4690': ('bpjs', 'fins', 'Wall white', 'flat', 5),
    'R5185': ('hotel', 'fins', 'Wall cream', 'flat', 6), 'R5448': ('jambu_dua', 'mall', 'Wall white', 'flat', 4), 'L5616': ('bank', 'glass', 'Wall white', 'flat', 3), 'L5686': ('bank', 'glass', 'Wall white', 'flat', 3), 'L5906': ('bank', 'glass', 'Wall white', 'flat', 2),
    'L6132': ('apartemen', 'fins', 'Wall white', 'flat', 9), 'R5788': ('mall', 'mall', 'Wall white', 'flat', 3), 'L6567': ('gudang', 'plain', 'Wall worn', 'tile', 1), 'R6652': ('arrohmah', 'colonial', 'Wall mint', 'tile', 2), 'L6753': ('at_taqwa', mosque),
    'L6845': ('sd_kh', 'colonial', 'Wall yellow', 'tile', 2), 'R7438': ('kel_kh', 'columns', 'Wall white', 'tile', 1), 'R7564': ('gudang', 'plain', 'Wall white', 'flat', 2), 'L8652': ('nurul_yaqin', mosque), 'R8832': ('kel_kh', 'columns', 'Wall cream', 'tile', 2)}
SPECIAL = {'R1265', 'R3324', 'L4976', 'L4988', 'R5841'}


def campus(b, rnd):
    """The campus in Jalan Merdeka: two long blocks behind a gate, on a plot of almost two hundred metres."""
    from landmarks import building
    m = Mesh()
    for z, w, floors in ((b['minZ'] + 38, 62, 4), (b['maxZ'] - 40, 66, 3)):
        q, (tx, ty, tz, _) = building(w, 16, '', 'Wall white', 'flat', 'fins', floors, rnd)
        L = 14
        h = L / SIGNS['pl_kampus'][4]
        q.box((tx, ty + .08, tz), (L + .2, .16, h + .16), 'Dark steel')
        q.sign([(tx - L / 2, ty - .02, tz - h / 2), (tx + L / 2, ty - .02, tz - h / 2), (tx + L / 2, ty - .02, tz + h / 2), (tx - L / 2, ty - .02, tz + h / 2)], 'pl_kampus')
        m.add(q, Matrix.Translation((22, z + w / 2, 0)) @ Matrix.Rotation(-math.pi / 2, 4, 'Z'))
        for y in (z - 18, z + 18):
            K.garden(m, 18, y, 'cool')
    floor(m, 9.2, b['minZ'], 22, b['maxZ'], KERB + .01, 'Plaza', 10)
    m.object('Place_Kampus')
    K.gate('Kampus_Gate', (b['minZ'] + b['maxZ']) / 2, 1, 'pl_kampus', 9.0, 10)
    for i in range(9):
        z = b['minZ'] + 8 + i * (b['maxZ'] - b['minZ'] - 16) / 8
        if abs(z - (b['minZ'] + b['maxZ']) / 2) > 8:
            K.prop('Tree', 11.5, z, rnd.uniform(0, 360), rnd.uniform(.45, .6))


def stadium(b):
    """The stand of the stadium seen from the street: ribs, a leaning roof on trusses and four light masts."""
    m, a, c, x = Mesh(), b['minZ'] + 1, b['maxZ'] - 1, 21
    L = c - a
    m.box((x + 6, (a + c) / 2, 3.2), (12, L, 6.4), 'Wall white')
    m.face([(x - .8, a, 8.6), (x - .8, c, 8.6), (x + 1.5, c, 6.4), (x + 1.5, a, 6.4)][::-1], 'Wall white')
    n = round(L / 5)
    for i in range(n + 1):
        y = a + L * i / n
        m.box((x - .5, y, 4.3), (1.0, .5, 8.6), 'Trim stone')
        m.tube([(x + 10, y, 6.4), (x + 10, y, 13.6)], .14, 'Steel', 8)
        m.tube([(x + 10, y, 13.4), (x - 3.4, y, 11.2)], .12, 'Steel', 8)
        if i < n:
            m.box((x - .05, y + 2.5, 1.9), (.12, 3.4, 3.0), 'Window dark')
            m.box((x - .05, y + 2.5, 5.2), (.12, 3.4, 1.2), 'Window lit' if i % 3 == 0 else 'Window cool')
    for z, mat in ((0, 'Corrugated'), (-.05, 'Corrugated')):
        q = [(x - 3.8, a - 1, 11.4 + z), (x - 3.8, c + 1, 11.4 + z), (x + 12, c + 1, 14.0 + z), (x + 12, a - 1, 14.0 + z)]
        m.face(q if z else q[::-1], mat)
    for x0, y in ((x + 4, a - 5), (x + 4, c + 4)):
        m.lathe((x0, y, 0), (0, 0, 1), [(0, .42), (24, .24), (24, 0)], 'Steel', 10)
        m.box((x0 - .3, y, 25.0), (.4, 4.6, 2.6), 'Dark steel')
        for i in range(4):
            for k in range(2):
                m.box((x0 - .53, y - 1.65 + 1.1 * i, 24.4 + 1.2 * k), (.06, .8, .8), 'Neon white')
    floor(m, 9, a, x, c, KERB + .01, 'Plaza', 10)
    w = 13
    h = w / SIGNS['pl_gor'][4]
    y = (a + c) / 2
    m.box((x - 1.1, y, 7.6), (.2, w + .4, h + .3), 'Dark steel')
    m.sign([(x - 1.22, y + w / 2, 7.6 - h / 2), (x - 1.22, y - w / 2, 7.6 - h / 2), (x - 1.22, y - w / 2, 7.6 + h / 2), (x - 1.22, y + w / 2, 7.6 + h / 2)], 'pl_gor')
    for s in (-20, 0, 20):
        K.garden(m, 14, y + s, 'cool')
    m.object('Place_GOR')


def fountain(x, y):
    """Air Mancur: the round fountain at the corner of Jalan Jenderal Sudirman."""
    m = Mesh()
    m.lathe((x, y, 0), (0, 0, 1), [(0, 6.2), (.55, 6.2), (.60, 6.0), (.60, 5.6), (.34, 5.6)], 'Trim stone', 40)
    m.lathe((x, y, .40), (0, 0, 1), [(0, 5.6), (.01, 0)], 'Glass blue', 40)
    for z, r in ((.4, 1.5), (1.5, 1.0), (2.6, .6)):
        m.lathe((x, y, z), (0, 0, 1), [(0, .35), (.7, .30), (.85, r), (1.02, r + .12), (1.02, 0)], 'Pump white', 24)
    for i in range(14):                                  # jets towards the middle
        a = 2 * math.pi * i / 14
        p = [(x + math.cos(a) * r, y + math.sin(a) * r, z) for r, z in ((5.0, .45), (4.3, 1.7), (3.4, 2.4), (2.5, 2.2), (1.7, 1.3))]
        m.tube(p, [.035, .05, .06, .07, .10], 'Window cool', 5)
    m.tube([(x, y, 3.6), (x, y, 6.2)], [.10, .03], 'Window cool', 6)
    m.object('Place_Air_Mancur')
    B.post_sign(m2 := Mesh(), 7.2, y - 4, 'pl_air_mancur', 2.6, 2.5)
    m2.object('Place_Air_Mancur_Sign')
    K.FLOODS.append(dict(x=x, z=y, y=1.6, cool=True))


def toll_road(q):
    """The outer ring toll road on its columns, across the junction with Jalan Sholeh Iskandar."""
    m, a, b, z = Mesh(), q['minZ'], q['maxZ'], 7.6
    for y0, y1 in ((a, (a + b) / 2 - .35), ((a + b) / 2 + .35, b)):
        y, w = (y0 + y1) / 2, y1 - y0
        m.box((0, y, z), (260, w, .5), 'Concrete')
        m.box((0, y, z - .8), (260, w * .55, 1.2), 'Concrete')
        for e in (y0 + .2, y1 - .2):
            m.box((0, e, z + .75), (260, .3, 1.0), 'Concrete')
        for x in (-104, -78, -52, -26, -9.6, 9.6, 26, 52, 78, 104):
            m.lathe((x, y, -.1), (0, 0, 1), [(0, .85), (z - 2.6, .85), (z - 1.3, 2.1), (z - 1.3, 0)], 'Concrete', 16)
    for x in range(-120, 121, 24):
        m.lathe((x, (a + b) / 2, z + .2), (0, 0, 1), [(0, .12), (8.6, .07), (8.6, 0)], 'Steel', 8)
        for s in (-1, 1):
            m.tube([(x, (a + b) / 2, z + 8.6), (x, (a + b) / 2 + s * 2.6, z + 8.9)], .05, 'Steel', 6)
            m.box((x, (a + b) / 2 + s * 2.7, z + 8.86), (.3, .8, .10), 'Lamp lens')
    m.object('Place_Tol')


def places(k):
    """Builds them all and returns the stretches that are taken, on the right (1) and on the left (-1)."""
    global K
    K = k
    rnd = random.Random(23)
    at = K.named_places(rnd)
    campus(at['R1265'], rnd)
    stadium(at['R3324'])
    fountain(17.5, 2846)
    toll_road(K.MAP['overpass'])
    start, end = K.MAP['startZ'], K.MAP['endZ']
    K.terminal('Terminal_Merdeka', start - 4, start + 58, 1, 'pl_term_merdeka', line='pl_jalur_ciparigi')
    K.terminal('Pangkalan_Ciparigi', end - 23, end + 25, -1, 'pl_ciparigi', 12, 26, line='pl_jalur_merdeka')
    K.filling_station('Spbu_Dadali', -1, 4976, 5008)
    K.filling_station('Spbu_KS_Tubun', 1, 5841, 5868)
    before = set(bpy.data.objects)
    old, SIGNS['jpo'] = SIGNS['jpo'], SIGNS['pl_jpo']
    B.footbridge(K.JPO, -1)
    SIGNS['jpo'] = old
    for o in set(bpy.data.objects) - before:
        o.name = 'Place_Footbridge'
    K.fuel_and_workshop('pl_spbu_kh')
    return {1: [(start - 4, start + 58), (1265, 1458), (3324, 3388), (2836, 2856), (5841, 5868)], -1: [(end - 23, end + 25), (4976, 5008)]}
