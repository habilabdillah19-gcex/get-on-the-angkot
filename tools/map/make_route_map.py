"""Writes route_map.json, the one map used by gameplay, the 3D scene, the minimap and the tests.

Input is the local block of the v0.2.1 handover (scene_map.json, Blender XY). Its length axis is
stretched so there is room to drive; the order of the places and the road width stay as they were.
Coordinates are metres in Unity XZ: +Z is the direction of travel, +X is right. Not GPS, not a survey."""
import json, math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OLD = json.loads((ROOT / 'docs/handover/v0.2.1/data/scene_map.json').read_text())
OUT = ROOT / 'Assets/Angkot3D/Resources/Angkot3D/Data/route_map.json'

# handover Y -> metres Z, straight lines in between
STRETCH = [(-26.5, -120), (-17, -76), (-5.8, -26), (8.8, 40), (16.6, 74), (21.8, 104), (24.95, 150), (31, 156), (41, 166), (47, 178)]


def z(y):
    for (a, p), (b, q) in zip(STRETCH, STRETCH[1:]):
        if y <= b:
            return round(p + (y - a) * (q - p) / (b - a), 2)
    return round(q + y - b, 2)


ROAD = 5.4          # half width of Kapten Muslihat, as in the handover
S, N = z(31), z(41)  # south and north edge of the cross street
END = 90
LEFT, RIGHT = 4.0, 1.4            # lane centres from the middle of the road
stop = {s['id']: s['xy'] for s in OLD['stops']}


def arc(cx, cz, r, a0, a1, n=12):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cz + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def pts(p):
    return [dict(x=round(a, 3), z=round(b, 3)) for a, b in p]


eastL, eastR, westL, westR = N - 1.35, N - 3.7, S + 1.35, S + 3.7
NB, SB = z(-26.5), z(-26.5)
turn_r = eastR - (S - 1)                    # radius of the right turn into the far half of the cross street
paths = [
    ('north_left', 'main', (-LEFT, z(24.95)), [(-LEFT, NB), (-LEFT, S - .5)] + arc(-LEFT - (westL - S + .5), S - .5, westL - S + .5, 0, 90)[1:] + [(-END, westL)]),
    ('north_right', 'main', (-RIGHT, z(24.95)), [(-RIGHT, NB), (-RIGHT, S - 1)] + arc(-RIGHT + turn_r, S - 1, turn_r, 180, 90)[1:] + [(END, eastR)]),
    ('west_through', 'cross', (ROAD + 3, westR), [(END, westR), (-END, westR)]),
    ('west_to_south', 'cross', (ROAD + 3, westL), [(END, westL), (LEFT + 3, westL)] + arc(LEFT + 3, westL - 3, 3, 90, 180)[1:] + [(LEFT, SB)]),
    ('east_through', 'cross', (-ROAD - 3, eastL), [(-END, eastL), (END, eastL)]),
    ('west_to_south_right', 'cross', (ROAD + 3, westR), [(END, westR), (RIGHT + 4.5, westR)] + arc(RIGHT + 4.5, westR - 4.5, 4.5, 90, 180)[1:] + [(RIGHT, SB)]),
]

A, B, C = z(stop['A'][1]), z(stop['B'][1]), z(stop['C'][1])
bay = -4.25
BENGKEL, ENDX = 8, 70
route = [('START', -LEFT, z(OLD['start'][1])), ('A', bay, A), ('BENGKEL', bay, BENGKEL), ('B', bay, B), ('C_IN', -LEFT, C - 12), ('C_OUT', -LEFT, C + 14),
         ('STOPLINE', -RIGHT, z(24.95))] + [(f'TURN{i}', x, y) for i, (x, y) in enumerate(arc(-RIGHT + turn_r, S - 1, turn_r, 180, 90, 6))] + [('END', ENDX, eastL), ('EDGE', END, eastL)]
nodes = [dict(id=i, x=round(x, 3), z=round(y, 3)) for i, x, y in route] + [dict(id='C', x=-10.4, z=C)]
edges = [dict(**{'from': a[0], 'to': b[0]}) for a, b in zip(route, route[1:])] + [{'from': 'C_IN', 'to': 'C'}, {'from': 'C', 'to': 'C_OUT'}]

rect = lambda id, x0, z0, x1, z1: dict(id=id, minX=round(min(x0, x1), 2), minZ=round(min(z0, z1), 2), maxX=round(max(x0, x1), 2), maxZ=round(max(z0, z1), 2))
F0, F1 = C - 14, C + 14                     # forecourt of the fuel station
walk = 2.55                                 # pavement width from the handover
walls = [
    rect('west_kerb_south', -ROAD - .6, NB, -ROAD, F0), rect('west_kerb_north', -ROAD - .6, F1, -ROAD, S), rect('east_kerb', ROAD, NB, ROAD + .6, S),
    rect('fuel_back', -17.6, F0, -17, F1), rect('fuel_south', -17, F0 - .6, -ROAD - .6, F0), rect('fuel_north', -17, F1, -ROAD - .6, F1 + .6),
    rect('fuel_island', -12.9, C - 3, -11.7, C + 3), rect('fuel_verge', -ROAD - .6, C - 4, -ROAD, C + 4),
    rect('north_kerb', -END, N, END, N + .6), rect('south_kerb_west', -END, S - .6, -ROAD, S), rect('south_kerb_east', ROAD, S - .6, END, S),
    rect('edge_south', -ROAD, NB - .6, ROAD, NB), rect('edge_west', -END - .6, S, -END, N), rect('edge_east', END, S, END + .6, N),
]
zone = lambda id, label, kind, x, y, hx, hz, wx, wz, dirx, dirz: dict(id=id, label=label, kind=kind, x=x, z=y, halfX=hx, halfZ=hz, waitX=wx, waitZ=wz, queueX=dirx, queueZ=dirz)
stops = [
    zone('A', 'Halte Latihan A', 'Halte', bay, A, 1.15, 5.5, -6.7, A, 0, -1),
    zone('BENGKEL', 'Bengkel', 'Workshop', bay, BENGKEL, 1.15, 5.5, -6.7, BENGKEL, 0, -1),
    zone('B', 'Halte Latihan B', 'Halte', bay, B, 1.15, 5.5, -6.7, B, 0, -1),
    zone('LARANGAN', 'Dilarang ngetem', 'Restricted', bay, z(OLD['restricted']['xy'][1]), 1.4, 7, -6.7, z(OLD['restricted']['xy'][1]), 0, -1),
    zone('C', 'SPBU Veteran', 'Fuel', -10.4, C, 1.6, 4, -16, C, 0, 1),
    zone('END', 'Ujung segmen, arah Baranangsiang', 'End', ENDX, N - 1.2, 6, 1.2, ENDX, N + 1.3, -1, 0),
]
shops = [rect(f'shop_w{i}', -16.2, y, -8.6, y + 6.9) for i, y in enumerate(range(-120, 84, 7))] + [rect('shop_wn', -16.2, 121, -8.6, 127.9), rect('shop_wm', -16.2, 128, -8.6, 134.9), rect('shop_wo', -16.2, 135, -8.6, 141.9), rect('shop_wp', -16.2, 142, -8.6, 148.9)]
shops += [rect(f'shop_e{i}', 8.6, y, 16.2, y + 6.9) for i, y in enumerate(range(-120, 34, 7))]
st = OLD['station']
data = dict(
    version='0.3.0', routeId='03', name='Bubulak - Baranangsiang', direction='Bubulak ke Baranangsiang',
    provenance='Identitas trayek dari handover v0.2.1. Geometri ilustratif, bukan survei, bukan koordinat GPS.',
    stretch=[dict(source=a, z=b) for a, b in STRETCH],
    roads=[rect('kapten_muslihat', -ROAD, NB, ROAD, S), rect('cross_street', -END, S, END, N)],
    sidewalks=[rect('walk_w', -ROAD - walk, NB, -ROAD, F0), rect('walk_wn', -ROAD - walk, F1, -ROAD, S), rect('walk_e', ROAD, NB, ROAD + walk, S), rect('walk_n', -END, N, END, N + 3), rect('walk_sw', -END, S - walk, -ROAD, S), rect('walk_se', ROAD, S - walk, END, S)],
    buildings=shops + [rect('stasiun', st[0][0] - 4, N + 3.2, st[1][0] + 4, N + 13)],
    parks=[rect('alun_alun', ROAD + walk, z(8.5), 62, S - walk)],
    forecourts=[rect('spbu_veteran', -17, F0, -ROAD, F1)],
    walls=walls, stops=stops, nodes=nodes, edges=edges,
    routeOrder=['START', 'A', 'BENGKEL', 'B', 'C_IN', 'C_OUT', 'STOPLINE'] + [f'TURN{i}' for i in range(7)] + ['END'],
    signals=[dict(id='main', x=0, z=z(24.95), crossingZ=z(26), crossingHalf=1.4), dict(id='cross', x=0, z=(S + N) / 2, crossingZ=0, crossingHalf=0)],
    traffic=[dict(id=i, signal=g, stopX=s[0], stopZ=round(s[1], 3), points=pts(p)) for i, g, s, p in paths],
    junction=rect('junction', -ROAD - 1, z(24.95) + .6, ROAD + 3, N),
    laneCentres=[LEFT, RIGHT], roadHalfWidth=ROAD,
    start=dict(id='START', x=-LEFT, z=z(OLD['start'][1])))
OUT.write_text(json.dumps(data, indent=1))
print('stops', {s['id']: (s['x'], s['z']) for s in stops}, 'junction', S, N, 'turn radius', turn_r)
