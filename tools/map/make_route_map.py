"""Writes route_map.json, the one map used by gameplay, the 3D scene, the minimap and the tests.

Jalan Kapten Muslihat lies in it at its true length: kapten_muslihat.json holds where the side streets, the
station, the footbridge, the railway and Alun-alun Kota Bogor are along the road, measured in OpenStreetMap
data. The street itself is straight there too. Metres in Unity XZ: +Z is east along the street, the direction
of travel, +X is south. Lane widths, stops, the workshop and the fuel station are made for the game."""
import json, math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
REAL = json.loads(Path(__file__).with_name('kapten_muslihat.json').read_text())
OUT = ROOT / 'Assets/Angkot3D/Resources/Angkot3D/Data/route_map.json'
ALONG = {q['id']: q for q in REAL['roads'] + REAL['places']}

ROAD, LEFT, RIGHT = 5.4, 4.0, 1.4  # half width, lane centres from the middle of the road
S, N = 156, 166                    # Jalan Juanda, one way to the south (+X)
W0, W1 = -440, -430                # Jalan Merdeka at the west end
SIDE, BEND = 75, 150               # how far the cross streets go before they leave the scene behind houses


def z(id, end=None):
    q = ALONG[id]
    return round((S + N) / 2 - ALONG['juanda']['along'] + q[end or 'along'], 2)


def arc(cx, cz, r, a0, a1, n=12):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cz + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def oval(cx, cz, rx, rz, a0, a1, n=12):
    return [(cx + (x - cx) * rx, cz + (y - cz) * rz) for x, y in arc(cx, cz, 1, a0, a1, n)]


def pts(p):
    return [dict(x=round(a, 3), z=round(b, 3)) for a, b in p]


LINE = 150                                                   # stop line
j1, j2, j3, j4 = N - 1.35, N - 3.7, S + 3.7, S + 1.35         # lanes of Juanda from the left kerb
turn_r = j2 - (S - 1)
cx = -RIGHT + turn_r                                         # both lanes turn right round one point
kx = BEND - 11.65                                            # where Juanda bends out of sight at both ends
into = lambda lane, y: [(-BEND + 8.65 - (N - 1.35 - y), 224)] + arc(-kx, N + 1.65, N + 1.65 - y, 180, 270)
out = lambda y: arc(kx, N + 1.65, N + 1.65 - y, 270, 360) + [(kx + N + 1.65 - y, 224)]
west_in = lambda x, y: [(-SIDE + 1, y)] + arc(-7, y + (x + 7), x + 7, 270, 360)
west_out = lambda x, y: arc(-7, y + x + 7, x + 7, 360, 270) + [(-SIDE + 1, y)]
paths = [
    ('north_left', 'main', (-LEFT, LINE), west_in(-LEFT, W1 - 1.35) + [(-LEFT, S - 1)] + oval(cx, S - 1, cx + LEFT, j1 - S + 1, 180, 90)[1:] + out(j1)),
    ('north_right', 'main', (-RIGHT, LINE), west_in(-RIGHT, W1 - 3.7) + [(-RIGHT, S - 1)] + arc(cx, S - 1, turn_r, 180, 90)[1:] + out(j2)),
    ('juanda_left', 'cross', (-ROAD - 3, j1), into(1, j1) + out(j1)),
    ('juanda_right', 'cross', (-ROAD - 3, j2), into(2, j2) + out(j2)),
    ('back_left', 'cross', (-ROAD - 3, j3), into(3, j3) + arc(LEFT - 4.5, j3 - 4.5, 4.5, 90, 0) + west_out(LEFT, W0 + 1.35)),
    ('back_right', 'cross', (-ROAD - 3, j4), into(4, j4) + arc(RIGHT - 4, j4 - 4, 4, 90, 0) + west_out(RIGHT, W0 + 3.7)),
]

A, NO, B, BENGKEL, C = -222, z('alun_alun', 'from') + 37, -42, 8, 104
START, ENDX, bay = z('paledang') + 8, 70, -4.25
route = [('START', -LEFT, START), ('A', bay, A), ('B', bay, B), ('BENGKEL', bay, BENGKEL), ('C_IN', -LEFT, C - 12), ('C_OUT', -LEFT, C + 14),
         ('STOPLINE', -RIGHT, LINE)] + [(f'TURN{i}', x, y) for i, (x, y) in enumerate(arc(cx, S - 1, turn_r, 180, 90, 6))] + [('END', ENDX, j1), ('EDGE', BEND - 12, j1)]
nodes = [dict(id=i, x=round(x, 3), z=round(y, 3)) for i, x, y in route] + [dict(id='C', x=-10.4, z=C)]
edges = [dict(**{'from': a[0], 'to': b[0]}) for a, b in zip(route, route[1:])] + [{'from': 'C_IN', 'to': 'C'}, {'from': 'C', 'to': 'C_OUT'}]

rect = lambda id, x0, z0, x1, z1: dict(id=id, minX=round(min(x0, x1), 2), minZ=round(min(z0, z1), 2), maxX=round(max(x0, x1), 2), maxZ=round(max(z0, z1), 2))
F0, F1 = C - 14, C + 14                                      # forecourt of the fuel station
walk = 2.55
street = lambda id, half: (z(id) - half, z(id) + half)       # mouth of a side street
OKING, SARTIKA, PALEDANG, POLISI = street('mayor_oking', 4.5), street('dewi_sartika', 5), street('paledang', 4.5), street('polisi_1', 3.5)
RAIL = z('rel')
P0, P1 = z('alun_alun', 'from'), z('alun_alun', 'to')


def between(a, b, gaps):
    """The parts of a..b that are not in a gap."""
    r = []
    for g0, g1 in sorted(gaps):
        r.append((a, g0))
        a = g1
    return r + [(a, b)]


north = between(W1, S, [OKING, SARTIKA, (F0, F1)])
south = between(W1, S, [PALEDANG, POLISI])
walls = [rect(f'west_kerb_{i}', -ROAD - .6, a, -ROAD, b) for i, (a, b) in enumerate(between(W1, S, [(F0, F1)]))] + [
    rect('east_kerb', ROAD, W0, ROAD + .6, S),
    rect('fuel_back', -17.6, F0, -17, F1), rect('fuel_south', -17, F0 - .6, -ROAD - .6, F0), rect('fuel_north', -17, F1, -ROAD - .6, F1 + .6),
    rect('fuel_island', -12.9, C - 3, -11.7, C + 3), rect('fuel_verge', -ROAD - .6, C - 4, -ROAD, C + 4),
    rect('north_kerb', -BEND, N, BEND, N + .6), rect('south_kerb_west', -BEND, S - .6, -ROAD, S), rect('south_kerb_east', ROAD, S - .6, BEND, S),
    rect('edge_south', -ROAD, W1 - .6, ROAD, W1), rect('edge_west', -BEND - .6, S, -BEND, N), rect('edge_east', BEND, S, BEND + .6, N),
]
zone = lambda id, label, kind, x, y, hx, hz, wx, wz, dirx, dirz: dict(id=id, label=label, kind=kind, x=x, z=y, halfX=hx, halfZ=hz, waitX=wx, waitZ=wz, queueX=dirx, queueZ=dirz)
stops = [
    zone('A', 'Stasiun Bogor', 'Halte', bay, A, 1.15, 5.5, -6.7, A, 0, -1),
    zone('LARANGAN', 'Alun-alun, dilarang ngetem', 'Restricted', bay, NO, 1.15, 12, -6.7, NO, 0, -1),
    zone('B', 'Dewi Sartika', 'Halte', bay, B, 1.15, 5.5, -6.7, B, 0, -1),
    zone('BENGKEL', 'Bengkel', 'Workshop', bay, BENGKEL, 1.15, 5.5, -6.7, BENGKEL, 0, -1),
    zone('C', 'SPBU Veteran', 'Fuel', -10.4, C, 1.6, 4, -16, C, 0, 1),
    zone('END', 'Jalan Juanda, arah Baranangsiang', 'End', ENDX, N - 1.2, 6, 1.2, ENDX, N + 1.3, -1, 0),
]


def row(prefix, a, b, side, step=7):
    """Houses along the street from a to b, as many as fit."""
    n = int((b - a + .1) // step)
    return [rect(f'{prefix}{side}{round(a + i * step)}', *((-16.2, a + i * step, -8.6, a + (i + 1) * step - .1) if side == 'w' else (8.6, a + i * step, 16.2, a + (i + 1) * step - .1))) for i in range(n)]


def z_of(along):
    return round((S + N) / 2 - ALONG['juanda']['along'] + along)


def lot(b):
    """A real building of kapten_muslihat.json: its place along the street is kept, its distance is measured from our narrower road."""
    near = b['front'] + 1 if b['side'] == 'north' else b['front'] - 6.6
    far = near + min(b['depth'], 24)
    x = (-far, -near) if b['side'] == 'north' else (near, far)
    return rect('lot_' + b['id'], x[0], z_of(b['from']), x[1], z_of(b['to']))


# shops stand where shops really are (by the station) and round the workshop; the rest are the real buildings in their yards
buildings = row('far_', W1 + 3, OKING[0] - 1, 'w', 14) + row('shop_', OKING[1] + 1, -253, 'w') + row('shop_', 0, 14, 'w')
buildings += row('far_', W1 + 3, -357, 'e', 14)
buildings += [lot(b) for b in REAL['buildings']]
buildings += [rect('stasiun', -42, -250, -30, -204), rect('hedge_istana', -BEND + 10.5, N + 5, BEND - 10.5, N + 6.4)]
buildings += [rect(f'side_{i}', *q) for i, q in enumerate([(-SIDE, W1 + 2, -18, W1 + 12), (-SIDE, OKING[1] + 1, -18, OKING[1] + 9)])]
data = dict(
    version='0.3.0', routeId='03', name='Bubulak - Baranangsiang', direction='Bubulak ke Baranangsiang',
    provenance='Letak Jalan Kapten Muslihat, simpang, rel, JPO stasiun, Alun-alun Kota Bogor dan gedung di kedua sisi mengikuti data OpenStreetMap (ODbL) dengan jarak sebenarnya. Lebar lajur, halte, bengkel dan SPBU disusun untuk permainan.',
    roads=[rect('kapten_muslihat', -ROAD, W1, ROAD, S), rect('cross_street', -BEND, S, BEND, N), rect('juanda_north', -BEND, N, -BEND + 10, 226), rect('juanda_south', BEND - 10, N, BEND, 226), rect('merdeka', -SIDE, W0, ROAD, W1),
           rect('mayor_oking', -60, OKING[0], -ROAD, OKING[1]), rect('dewi_sartika', -60, SARTIKA[0], -ROAD, SARTIKA[1]), rect('paledang', ROAD, PALEDANG[0], 60, PALEDANG[1]), rect('polisi_1', ROAD, POLISI[0], 60, POLISI[1])],
    sidewalks=[rect(f'walk_n{i}', -ROAD - walk, a, -ROAD, b) for i, (a, b) in enumerate(north)] + [rect(f'walk_s{i}', ROAD, a, ROAD + walk, b) for i, (a, b) in enumerate(south)]
    + [rect('walk_n', -BEND + 10, N, BEND - 10, N + 3), rect('walk_sw', -BEND, S - walk, -ROAD - walk, S), rect('walk_se', ROAD + walk, S - walk, BEND, S)],
    buildings=buildings,
    parks=[rect('alun_alun', -62, P0, -ROAD - walk, P1), rect('stasiun_plaza', -30, -253, -ROAD - walk, -200)],
    forecourts=[rect('spbu_veteran', -17, F0, -ROAD, F1)],
    landmarks=[dict(id=i, label=n, x=x, z=y) for i, n, x, y in (
        ('stasiun', 'Stasiun Bogor', -34, -227), ('jpo', 'JPO Stasiun', 7, z('jpo')), ('alun_alun', 'Alun-alun', -34, (P0 + P1) / 2), ('mayor_oking', 'Jl. Mayor Oking', -34, z('mayor_oking')), ('dewi_sartika', 'Jl. Dewi Sartika', -34, z('dewi_sartika')),
        ('paledang', 'Jl. Paledang', 34, z('paledang')), ('polisi_1', 'Jl. Polisi 1', 34, z('polisi_1') - 20), ('polresta', 'Polresta', 34, -88), ('katedral', 'Katedral', 34, 126), ('juanda', 'Jl. Ir. H. Juanda', 40, N + 14))],
    rail=rect('rel', -60, RAIL - 1.6, 60, RAIL + 1.6), footbridgeZ=z('jpo'),
    overtake=rect('overtake', 0, SARTIKA[1] + 2, ROAD, F0 - 4),
    walls=walls, stops=stops, nodes=nodes, edges=edges,
    routeOrder=['START', 'A', 'B', 'BENGKEL', 'C_IN', 'C_OUT', 'STOPLINE'] + [f'TURN{i}' for i in range(7)] + ['END'],
    signals=[dict(id='main', x=0, z=LINE, crossingZ=151.04, crossingHalf=1.4), dict(id='cross', x=0, z=(S + N) / 2, crossingZ=0, crossingHalf=0)],
    traffic=[dict(id=i, signal=g, stopX=s[0], stopZ=round(s[1], 3), points=pts(p)) for i, g, s, p in paths],
    junction=rect('junction', -ROAD - 1, LINE + .6, ROAD + 3, N),
    laneCentres=[LEFT, RIGHT], roadHalfWidth=ROAD,
    start=dict(id='START', x=-LEFT, z=START))
OUT.write_text(json.dumps(data, indent=1))
print({q['id']: z(q['id']) for q in REAL['roads']}, 'park', P0, P1, 'rail', RAIL, 'jpo', z('jpo'), 'start', START, len(buildings), 'buildings')
