"""Writes route_map.json, the one map used by gameplay, the 3D scene, the minimap and the tests.

It holds the whole route of angkot 03 from Terminal Baranangsiang to Terminal Bubulak. The road is drawn straight:
z is the distance in metres driven since the start of the route, x is metres to the right of the middle of the road.
Every street, junction, zebra crossing, traffic light, bridge and building lies at its true distance, as measured in
OpenStreetMap data by extract_route.py (route_03.json). The real bends are kept in `shape`, for the map page.
The road is equally wide everywhere; lane positions, some stops, the workshop and the no-waiting zone are made for the game."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
REAL = json.loads(Path(__file__).with_name('route_03.json').read_text())
OUT = ROOT / 'Assets/Angkot3D/Resources/Angkot3D/Data/route_map.json'

ROAD, WALK, START, END, FIRST, LAST = 5.4, 2.55, 100, 8847, -160, 9160
KM = 2520                                                    # z of Kapten Muslihat scenery: z = KM - its own z
BAY = -4.25
MEDIAN = .35

# own lanes from the left kerb, lanes of the other direction, how fast people drive there
SECTIONS = [
    ('pajajaran', 'Jl. Raya Pajajaran', FIRST, 417, 'Dual', [-4.15, -1.55], [1.55, 4.15], 1.05),
    ('otista', 'Jl. Otto Iskandardinata', 417, 1379, 'OneWay', [-3.5, 0, 3.5], [], .8),
    ('juanda', 'Jl. Ir. H. Juanda', 1379, 2331, 'OneWay', [-4.1, -1.4, 1.4, 4.1], [], .95),
    ('kapten_muslihat', 'Jl. Kapten Muslihat', 2331, 2956, 'Dual', [-4.15, -1.55], [1.55, 4.15], .85),
    ('veteran', 'Jl. Veteran', 2956, 3643, 'Dual', [-4.15, -1.55], [1.55, 4.15], .95),
    ('veteran_barat', 'Jl. Veteran', 3643, 4072, 'TwoWay', [-2.45], [2.45], .95),
    ('ishak_djuarsa', 'Jl. Mayjen Ishak Djuarsa', 4072, 5632, 'TwoWay', [-2.45], [2.45], .9),
    ('ibrahim_adjie', 'Jl. Letjen Ibrahim Adjie', 5632, 8326, 'TwoWay', [-2.45], [2.45], 1.1),
    ('abdullah_bin_nuh', 'Jl. KH. R. Abdullah bin Nuh', 8326, LAST, 'Dual', [-4.15, -1.55], [1.55, 4.15], 1.2),
]
rect = lambda id, x0, z0, x1, z1: dict(id=id, minX=round(min(x0, x1), 2), minZ=round(min(z0, z1), 2), maxX=round(max(x0, x1), 2), maxZ=round(max(z0, z1), 2))
pts = lambda p: [dict(x=round(a, 3), z=round(b, 3)) for a, b in p]


def section(z):
    return next(q for q in SECTIONS if q[2] <= z < q[3])


# ------------------------------------------------------------ side streets
WIDTH = dict(trunk=11, primary=10, secondary=9, tertiary=8, residential=6, living_street=4.5, unclassified=6)
OPEN = {(417, 'R'), (2331, 'R'), (4040, 'L')}                # junctions with traffic of their own
streets = [dict(id='pajajaran_utara', s=417, side='R', name='Jl. Raya Pajajaran', w=28), dict(id='juanda_utara', s=2331, side='R', name='Jl. Ir. H. Juanda', w=16),
           dict(id='suryakencana', s=1160, side='L', name='Jl. Suryakencana', w=11), dict(id='mayor_oking', s=2820, side='R', name='Jl. Mayor Oking', w=9),
           dict(id='dewi_sartika', s=2589, side='R', name='Jl. Dewi Sartika', w=10), dict(id='aria_surialaga', s=4040, side='L', name='Jl. Aria Surialaga', w=10),
           dict(id='perintis', s=3025, side='R', name='Jl. Perintis Kemerdekaan', w=9), dict(id='cifor', s=8967, side='L', name='Jl. Raya Cifor', w=10), dict(id='cifor_r', s=8967, side='R', name='Jl. Raya Cifor', w=10)]
SKIP = (0, 42, 52, 63, 2304, 2359, 2956, 4034, 4072)         # the same junction in several pieces
for q in REAL['side_streets']:
    if q['s'] in SKIP or q['s'] > LAST - 40 or q['s'] == 2798 and q['side'] == 'R':
        continue
    w = WIDTH[q['cls']]
    if all(o['side'] != q['side'] or abs(o['s'] - q['s']) > (o['w'] + w) / 2 + 9 for o in streets):
        name = q['name'].replace('Jalan ', 'Jl. ').replace('Gang ', 'Gg. ')
        streets.append(dict(id=f"side_{q['s']}{q['side']}", s=q['s'], side=q['side'], name=name, w=w))
streets.sort(key=lambda q: q['s'])
mouths = {k: [(q['s'] - q['w'] / 2, q['s'] + q['w'] / 2) for q in streets if q['side'] == k] for k in 'LR'}


def between(a, b, gaps):
    """The parts of a..b that are not in a gap."""
    r = []
    for g0, g1 in sorted(gaps):
        if g0 > a:
            r.append((a, g0))
        a = max(a, g1)
    return r + [(a, b)]


# ------------------------------------------------------------ stops
SPBU = 5902                                                  # the forecourt of SPBU 34-16103, on the left as in the data
F0, F1 = SPBU - 14, SPBU + 14
HALTE = [                                                    # name, wanted place. "OSM" marks stops that are in the data
    ('TUGU_KUJANG', 'Tugu Kujang', 372), ('OTISTA', 'Otista, Masjid Al Ikhlas', 830), ('PASAR_BOGOR', 'Pasar Bogor', 1100), ('BTM', 'Museum Zoologi, Juanda', 1545),
    ('BALAI_KOTA', 'Balai Kota', 2075), ('KATEDRAL', 'Katedral', 2501), ('TAMAN_TOPI', 'Taman Topi, Stasiun Bogor', 2677), ('JEMBATAN_MERAH', 'Jembatan Merah', 2838),
    ('PANARAGAN', 'Panaragan', 3225), ('VETERAN', 'Veteran', 3790), ('GUNUNG_BATU', 'Pasar Gunung Batu', 4318), ('SD_GUNUNG_BATU', 'SD Gunung Batu', 5120),
    ('LOJI', 'Sindang Barang Loji', 5790), ('PESAT', 'Sekolah Pesat', 6705), ('SINDANG_BARANG', 'Sindang Barang', 7360), ('LALADON', 'Terminal Laladon', 7965)]
ZEBRA = [593, 1164, 1528, 2163, 2257, 2434, 2647]            # zebra crossings over the whole road in the data
FREE = [1118, 3205, 4336, 5146, 5812, 6690, 7382, 7985, 8700]     # markets, schools and terminals where people cross anywhere
SIGNALS = [('juanda', 1959, None), ('gunung_batu', 4040, 'L')]


def place_at(z, half, taken):
    """Nearest spot at the left kerb with no side street, crossing or signal in it."""
    for d in range(0, 60):
        for q in (z - d, z + d):
            if all(q + half + 1 < a or q - half - 1 > b for a, b in mouths['L'] + taken):
                return q
    raise ValueError(z)


taken = [(c - 3, c + 3) for c in ZEBRA + FREE] + [(z - 14, z + 9) for _, z, _ in SIGNALS] + [(F0 - 14, F1 + 16)]
zone = lambda id, label, kind, z, hz, x=BAY, hx=1.15, wx=-6.7, dz=-1: dict(id=id, label=label, kind=kind, x=x, z=z, halfX=hx, halfZ=hz, waitX=wx, waitZ=z, queueX=0, queueZ=dz)
stops = [zone(i, n, 'Halte', place_at(z, 5.5, taken), 5.5) for i, n, z in HALTE]
stops += [zone('LARANGAN', 'Alun-alun, dilarang ngetem', 'Restricted', 2612, 12), zone('BENGKEL', 'Bengkel', 'Workshop', place_at(4955, 5.5, taken), 5.5),
          zone('SPBU', 'SPBU Sindang Barang Loji', 'Fuel', SPBU, 4, -10.4, 1.6, -16, 1), zone('END', 'Terminal Bubulak', 'End', END, 7)]
stops.sort(key=lambda q: q['z'])
for a, b in zip(stops, stops[1:]):
    assert a['z'] + a['halfZ'] < b['z'] - b['halfZ'], (a['id'], b['id'])

signals = [dict(id=i, x=0, z=z - 7.5, farZ=z + 7.5, crossingZ=z - 5.6 + .1, crossingHalf=1.4, offset=17.0 * k, cross=side is not None) for k, (i, z, side) in enumerate(SIGNALS)]
for q in signals:
    q['crossingZ'] = round(q['z'] + 2.4, 2)
crossings = [dict(z=q['crossingZ'], half=1.4, signal=q['id'], rate=1) for q in signals] + [dict(z=z, half=1.4, signal='', rate=1.0) for z in ZEBRA] + [dict(z=z, half=5, signal='', rate=.8) for z in FREE]
crossings.sort(key=lambda q: q['z'])


# ------------------------------------------------------------ lanes for the traffic
def lane(index, back=False):
    """x of a lane along the whole route, with 50 m to move over where the number of lanes changes."""
    out = []
    for _, _, a, b, _, own, other, _ in SECTIONS:
        l = other if back else own
        if not l:
            continue
        x = l[min(index, len(l) - 1)]
        out += [(x, a + (25 if out else 0)), (x, b - 25)]
    out[-1] = (out[-1][0], LAST)
    return out


part = lambda p, a, b: [q for q in p if a <= q[1] <= b]
NJ, SJ = 2331, 417                                           # Juanda goes on to the north, Pajajaran comes from the north
n3 = [(3.5, 438), (3.5, 1354), (1.4, 1404), (1.4, NJ - 9)]
n4 = [(3.5, 438), (3.5, 1354), (4.1, 1404), (4.1, NJ - 9)]
AWAY = 62                                                    # where a side street leaves the scene behind houses


def turn(x, z0, x1, z1, steps=8):
    """Quarter of an oval from heading along z to heading along x."""
    import math
    return [(x + (x1 - x) * (1 - math.cos(math.pi / 2 * i / steps)), z0 + (z1 - z0) * math.sin(math.pi / 2 * i / steps)) for i in range(1, steps + 1)]


far = lambda z, dz: AWAY + (NJ + 4.5 - z if dz > 0 else z - SJ + 6.5)      # the lanes stay beside each other round the corner
leave = lambda p, z, dz: p + turn(p[-1][0], p[-1][1], 14, z) + [(far(z, dz) - 8, z)] + turn2(far(z, dz) - 8, z, dz)
turn2 = lambda x, z, dz: [(x + 8 * s, z + dz * c) for s, c in ((.5, .13), (.87, .5), (1, 1))] + [(x + 8, z + (10 if dz > 0 else 8) * dz)]
enter = lambda z, dz, p: list(reversed(leave(list(reversed(p)), z, dz)))
west = lambda i: [q for q in lane(i, True) if q[1] > NJ + 30]
back = lambda i: [(x, z) for x, z in reversed(west(i))] + [(west(i)[0][0], NJ + 9)]
SX = -AWAY
GB = SIGNALS[1][1]
side_in = [(SX, GB - 36)] + [(SX, GB - 12), (SX + 1.1, GB - 7), (SX + 4, GB - 3.6), (SX + 9, GB - 2.4), (-6, GB - 2.4)]
side_in += [(-1, GB - 2.7), (1.6, GB - 4.4), (2.45, GB - 8)] + [(x, z) for x, z in back(0) if z < GB - 9]
paths = [
    ('north_left', 1, 'main', lane(0)), ('north_right', 1, 'main', lane(1)),
    ('north_3', 1, 'main', leave(enter(SJ + 6.5, -8, n3), NJ - 1.5, 8)), ('north_4', 1, 'main', leave(enter(SJ + 3.5, -8, n4), NJ - 4.5, 8)),
    ('back_left', -1, 'main', leave(back(1), NJ + 4.5, 8)), ('back_right', -1, 'main', leave(back(0), NJ + 1.8, 8)),
    ('back_east_left', -1, 'main', enter(SJ - 6.5, -8, [(4.15, SJ - 18), (4.15, FIRST)])), ('back_east_right', -1, 'main', enter(SJ - 3.5, -8, [(1.55, SJ - 18), (1.55, FIRST)])),
    ('side_gunung_batu', -1, 'cross:gunung_batu', leave(side_in, NJ + 1.8, 8)),
]


def halts(id, way, group):
    """Stop lines on a path: where it is, and which light it obeys."""
    if group.startswith('cross:'):
        g = group[6:]
        return [dict(signal=g, cross=True, x=-ROAD - 3, z=GB - 2.4)] + ([dict(signal='', cross=False, x=0, z=0)] if 0 else [])
    r = []
    for q in signals:
        z = q['z'] if way > 0 else q['farZ']
        if id in ('north_3', 'north_4') and not 460 < z < NJ or id.startswith('back') and (not NJ < z or 'east' in id) and way < 0:
            continue
        r.append(dict(signal=q['id'], cross=False, x=0, z=z))
    return r


def x_on(p, z, way):
    for (x0, z0), (x1, z1) in zip(p, p[1:]):
        if min(z0, z1) <= z <= max(z0, z1) and z0 != z1 and abs(x0) < 6 and abs(x1) < 6:
            return x0 + (x1 - x0) * (z - z0) / (z1 - z0)
    raise ValueError(z)


traffic = []
for id, way, group, p in paths:
    h = halts(id, way, group)
    for q in h:
        if not q['cross']:
            q['x'] = x_on(p, q['z'], way)
        q['x'], q['z'] = round(q['x'], 3), round(q['z'], 3)
    traffic.append(dict(id=id, way=way, halts=h, points=pts(p)))

# ------------------------------------------------------------ ground, walls, buildings
bridges = [(620, 636, 'otista_1'), (770, 786, 'otista_2'), (2893, 2915, 'jembatan_merah'), (3535, 3561, 'cisadane'), (7764, 7778, 'sindang_barang'), (8411, 8429, 'laladon')]
north = between(FIRST, LAST, mouths['R'])
south = between(FIRST, LAST, mouths['L'] + [(F0, F1)])
walls = [rect(f'kerb_l{i}', -ROAD - .6, a, -ROAD, b) for i, (a, b) in enumerate([(FIRST, F0), (F1, LAST)])] + [rect('kerb_r', ROAD, FIRST, ROAD + .6, LAST)]
walls += [rect(f'median_{s[0]}', -MEDIAN, s[2] + (14 if s[2] > FIRST else 0), MEDIAN, s[3] - (14 if s[3] < LAST and s[4] == 'Dual' and s[0] not in ('kapten_muslihat',) else 0)) for s in SECTIONS if s[4] == 'Dual']
walls += [rect('fuel_back', -17.6, F0, -17, F1), rect('fuel_south', -17, F0 - .6, -ROAD - .6, F0), rect('fuel_north', -17, F1, -ROAD - .6, F1 + .6),
          rect('fuel_island', -12.9, SPBU - 3, -11.7, SPBU + 3), rect('fuel_verge', -ROAD - .6, SPBU - 4, -ROAD, SPBU + 4), rect('edge_south', -ROAD, FIRST - .6, ROAD, FIRST), rect('edge_north', -ROAD, LAST, ROAD, LAST + .6)]

# the front row of real buildings; where the data shows a gap the street has a gap
houses = []
KEEP = 8.7
for side in 'LR':
    sgn = -1 if side == 'L' else 1
    clear = [(a - .5, b + .5) for a, b in mouths[side]] + [(a - 1, b + 1) for a, b, _ in bridges]
    clear += [(2331, 2870)] if side == 'L' else [(2331, 2870)]        # Kapten Muslihat has its own scenery
    if side == 'L':
        clear += [(F0 - 1, F1 + 1), (END - 24, END + 26)]
    row = []
    for q in sorted((q for q in REAL['buildings'] if q['side'] == side and q['near'] < 34 and FIRST < q['a'] and q['b'] < LAST), key=lambda q: q['near']):
        a, b = q['a'], q['b']
        for c, d in clear + [(r[0], r[1]) for r in row]:              # cut away what is taken by a nearer building or a street
            if c <= a and b <= d:
                a = b
            elif a < c < b and a < d < b:
                a, b = (a, c) if c - a > b - d else (d, b)
            elif c <= a < d:
                a = d
            elif c < b <= d:
                b = c
        if b - a < 3.4:
            continue
        near = max(KEEP, min(24, q['near'] + (2.8 if section((a + b) / 2)[4] == 'Dual' and side == 'L' else 0)))
        row.append((a, b, near, near + max(6, min(24, q['far'] - q['near'])), q['names']))
    for a, b, n, f, names in sorted(row):
        houses.append(dict(rect(f'{side}{round(a)}', sgn * n, a + .05, sgn * f, b - .05), name='; '.join(names[:2])))
# houses that hide the ends of the side streets with traffic
hide = [rect('hide_pajajaran', 10, SJ - 78, AWAY - 6, SJ - 12), rect('hide_juanda', 10, NJ + 14, AWAY - 6, NJ + 62), rect('hide_gunung_batu', -AWAY + 5, GB - 40, -10, GB - 8)]
hide += [rect('end_pajajaran', AWAY + 18, SJ - 78, AWAY + 28, SJ + 20), rect('end_juanda', AWAY + 18, NJ - 16, AWAY + 28, NJ + 92), rect('end_gunung_batu', -AWAY - 16, GB - 44, -AWAY - 6, GB + 10)]
houses = [h for h in houses if not any(h['minX'] < q['maxX'] and h['maxX'] > q['minX'] and h['minZ'] < q['maxZ'] and h['maxZ'] > q['minZ'] for q in hide)]
houses += [dict(q, name='') for q in hide]
for b in json.loads((ROOT / 'blender/kapten_muslihat_scene.json').read_text())['buildings']:   # the street with its own scenery
    if b['id'] != 'hedge_istana' and KM - b['minZ'] < 2879:
        houses.append(dict(rect('km_' + b['id'], -b['maxX'], KM - b['maxZ'], -b['minX'], KM - b['minZ']), name=''))
houses = [h for h in houses if h['id'] != 'L2870']

# passing over the broken middle line: two-way street, away from crossings, junctions with lights and bridges
gaps = [(q['z'] - 25, q['z'] + 12) for q in crossings] + [(q['z'] - 55, q['farZ'] + 25) for q in signals] + [(a - 12, b + 12) for a, b, _ in bridges]
overtake = [rect(f'overtake_{i}', 0, a, ROAD, b) for q in SECTIONS if q[4] == 'TwoWay' for i, (a, b) in enumerate(between(q[2], q[3], [g for g in gaps if q[2] < g[1] and g[0] < q[3]])) if b - a > 40]

ends = [dict(name=q[1], id=q[0], minZ=q[2], maxZ=q[3], kind=q[4], own=q[5], back=q[6], flow=q[7]) for q in SECTIONS]
marks = [('terminal_baranangsiang', 'Terminal Baranangsiang', 34, 129), ('tugu_kujang', 'Tugu Kujang', 14, 440), ('kebun_raya', 'Kebun Raya Bogor', 34, 1010), ('pasar_bogor', 'Pasar Bogor', -34, 1158), ('museum_zoologi', 'Museum Zoologi', 34, 1387),
         ('kantor_pos', 'Kantor Pos', 34, 1957), ('balai_kota', 'Balai Kota', 34, 2030), ('istana', 'Istana Bogor', 34, 2190), ('katedral', 'Katedral', -34, 2394), ('polresta', 'Polresta', -34, 2595), ('alun_alun', 'Alun-alun', 34, 2633),
         ('stasiun', 'Stasiun Bogor', 34, 2747), ('jembatan_merah', 'Jembatan Merah', 34, 2904), ('panaragan', 'Panaragan', -34, 3150), ('gunung_batu', 'Pasar Gunung Batu', 34, 4316), ('loji', 'Loji', -34, 5700), ('sindang_barang', 'Sindang Barang', 34, 6760),
         ('laladon', 'Terminal Laladon', -34, 7943), ('bubulak', 'Terminal Bubulak', -34, END)]
# the food carts and parked motorcycles that blender/build_route.py found room for; run this script again after it moved them
PROPS = OUT.with_name('props.json')
stalls = [dict(x=p['x'], z=p['z']) for p in json.loads(PROPS.read_text())['props'] if p['model'] == 'FoodCart' or p['model'].startswith('Moto_')] if PROPS.exists() else []
data = dict(
    version='0.5.0', routeId='03', name='Baranangsiang - Bubulak', direction='Baranangsiang ke Bubulak',
    provenance='Trayek 03 penuh. Nama jalan, jarak, simpang, zebra cross, lampu lalu lintas, jembatan dan gedung mengikuti data OpenStreetMap (ODbL), 1 meter di game = 1 meter di lapangan. Jalan digambar lurus; tikungan aslinya ada di peta. Lebar lajur, sebagian halte, bengkel dan zona larangan disusun untuk permainan.',
    sections=ends, shape=[dict(s=s, x=x, z=y) for s, x, y in REAL['shape'] if s <= LAST],
    roads=[rect('main', -ROAD, FIRST, ROAD, LAST)] + [rect(q['id'], -80 if q['side'] == 'L' else ROAD, q['s'] - q['w'] / 2, -ROAD if q['side'] == 'L' else 80, q['s'] + q['w'] / 2) for q in streets]
    + [rect('bend_pajajaran', AWAY - 6, SJ - 78, AWAY + 17, SJ + 8), rect('bend_juanda', AWAY - 6, NJ - 6, AWAY + 17, NJ + 92), rect('bend_gunung_batu', -AWAY - 5, GB - 44, -AWAY + 9, GB)],
    streets=[dict(id=q['id'], label=q['name'], z=q['s'], width=q['w'], side=-1 if q['side'] == 'L' else 1) for q in streets],
    sidewalks=[rect(f'walk_l{i}', -ROAD - WALK, a, -ROAD, b) for i, (a, b) in enumerate(south)] + [rect(f'walk_r{i}', ROAD, a, ROAD + WALK, b) for i, (a, b) in enumerate(north)],
    buildings=houses, parks=[rect('alun_alun', ROAD + WALK, 2596, 62, 2669), rect('stasiun_plaza', ROAD + WALK, 2720, 30, 2773)],
    forecourts=[rect('spbu', -17, F0, -ROAD, F1)], landmarks=[dict(id=i, label=n, x=x, z=z) for i, n, x, z in marks],
    bridges=[rect(n, -ROAD - WALK, a, ROAD + WALK, b) for a, b, n in bridges],
    overtake=overtake, rail=rect('rel', -60, 2701.6, 60, 2704.8), footbridgeZ=2710,
    walls=walls, stops=stops, crossings=crossings, signals=signals, traffic=traffic,
    stalls=stalls, limit=50, slow=[dict(minZ=stop['z'] - 70, maxZ=stop['z'] + 70, limit=30) for stop in stops if stop['id'] in ('SD_GUNUNG_BATU', 'PESAT')],     # city street; slower beside the two schools
    roadHalfWidth=ROAD, startX=-4.15, startZ=START, endZ=END)
OUT.write_text(json.dumps(data, ensure_ascii=False, separators=(',', ':')).replace('},{', '},\n{'))
print(len(streets), 'streets', len(houses), 'buildings', [(s['id'], s['z']) for s in stops], OUT.stat().st_size // 1024, 'KB')
