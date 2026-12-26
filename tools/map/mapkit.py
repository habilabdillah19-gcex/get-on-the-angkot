"""What the maps of all routes have in common: side streets, stops, lanes, buildings, and writing the file for the game.

The road is drawn straight: z is the distance in metres driven since the start of the route, x is metres to the right of
the middle of the road. The scripts make_route_map.py (03) and make_route_map_07.py say what each route has where."""
import json, math
from pathlib import Path

HERE, ROOT = Path(__file__).resolve().parent, Path(__file__).resolve().parents[2]
ROAD, WALK, BAY, MEDIAN = 5.4, 2.55, -4.25, .35
AWAY = 62                                                    # where a side street leaves the scene behind houses
KEEP = 8.7                                                   # nearest front of a house
WIDTH = dict(trunk=11, primary=10, secondary=9, tertiary=8, residential=6, living_street=4.5, unclassified=6)

rect = lambda id, x0, z0, x1, z1: dict(id=id, minX=round(min(x0, x1), 2), minZ=round(min(z0, z1), 2), maxX=round(max(x0, x1), 2), maxZ=round(max(z0, z1), 2))
pts = lambda p: [dict(x=round(a, 3), z=round(b, 3)) for a, b in p]
zone = lambda id, label, kind, z, hz, x=BAY, hx=1.15, wx=-6.7, dz=-1: dict(id=id, label=label, kind=kind, x=x, z=z, halfX=hx, halfZ=hz, waitX=wx, waitZ=z, queueX=0, queueZ=dz)


def between(a, b, gaps):
    """The parts of a..b that are not in a gap."""
    r = []
    for g0, g1 in sorted(gaps):
        if g0 > a:
            r.append((a, g0))
        a = max(a, g1)
    return r + [(a, b)]


def turn(x, z0, x1, z1, steps=8):
    """Quarter of an oval from heading along z to heading along x."""
    return [(x + (x1 - x) * (1 - math.cos(math.pi / 2 * i / steps)), z0 + (z1 - z0) * math.sin(math.pi / 2 * i / steps)) for i in range(1, steps + 1)]


def bend(x, z, dz):
    return [(x + 8 * s, z + dz * c) for s, c in ((.5, .13), (.87, .5), (1, 1))] + [(x + 8, z + (10 if dz > 0 else 8) * dz)]


def leave(p, z, dz, far):
    """A path that turns right into a side street at z and goes away behind the houses there, `far` metres from the middle."""
    return p + turn(p[-1][0], p[-1][1], 14, z) + [(far - 8, z)] + bend(far - 8, z, dz)


def enter(z, dz, p, far):
    return list(reversed(leave(list(reversed(p)), z, dz, far)))


def from_left(z):
    """Out of a side street on the left that has a light, across the lanes of the route and to the right."""
    return [(-AWAY, z - 36), (-AWAY, z - 12), (-AWAY + 1.1, z - 7), (-AWAY + 4, z - 3.6), (-AWAY + 9, z - 2.4), (-6, z - 2.4), (-1, z - 2.7), (1.6, z - 4.4), (2.45, z - 8)]


def x_on(p, z):
    for (x0, z0), (x1, z1) in zip(p, p[1:]):
        if min(z0, z1) <= z <= max(z0, z1) and z0 != z1 and abs(x0) < 6 and abs(x1) < 6:
            return x0 + (x1 - x0) * (z - z0) / (z1 - z0)
    raise ValueError(z)


class Route:
    def __init__(self, number, sections, first, last):
        self.real = json.loads((HERE / f'route_{number}.json').read_text())
        self.sections, self.first, self.last = sections, first, last

    def section(self, z):
        return next(q for q in self.sections if q[2] <= z < q[3])

    def side_streets(self, named, skip):
        """The named side streets, and every other one in the data that has room between them."""
        self.streets = streets = list(named)
        for q in self.real['side_streets']:
            if skip(q) or q['s'] > self.last - 40:
                continue
            w = WIDTH[q['cls']]
            if all(o['side'] != q['side'] or abs(o['s'] - q['s']) > (o['w'] + w) / 2 + 9 for o in streets):
                name = q['name'].replace('Jalan ', 'Jl. ').replace('Gang ', 'Gg. ')
                streets.append(dict(id=f"side_{q['s']}{q['side']}", s=q['s'], side=q['side'], name=name, w=w))
        streets.sort(key=lambda q: q['s'])
        self.mouths = {k: [(q['s'] - q['w'] / 2, q['s'] + q['w'] / 2) for q in streets if q['side'] == k] for k in 'LR'}

    def place_at(self, z, half, taken):
        """Nearest spot at the left kerb with no side street, crossing or signal in it."""
        for d in range(0, 60):
            for q in (z - d, z + d):
                if all(q + half + 1 < a or q - half - 1 > b for a, b in self.mouths['L'] + taken):
                    return q
        raise ValueError(z)

    def lights(self, lights, zebra, anywhere):
        """Traffic lights, zebra crossings, and places where people cross anywhere."""
        self.signals = [dict(id=i, x=0, z=z - 7.5, farZ=z + 7.5, crossingZ=round(z - 7.5 + 2.4, 2), crossingHalf=1.4, offset=17.0 * k, cross=side is not None) for k, (i, z, side) in enumerate(lights)]
        self.crossings = [dict(z=q['crossingZ'], half=1.4, signal=q['id'], rate=1) for q in self.signals] + [dict(z=z, half=1.4, signal='', rate=1.0) for z in zebra] + [dict(z=z, half=5, signal='', rate=.8) for z in anywhere]
        self.crossings.sort(key=lambda q: q['z'])

    def set_stops(self, stops):
        self.stops = sorted(stops, key=lambda q: q['z'])
        for a, b in zip(self.stops, self.stops[1:]):
            assert a['z'] + a['halfZ'] < b['z'] - b['halfZ'], (a['id'], b['id'])

    def lane(self, index, back=False):
        """x of a lane along the whole route, with 50 m to move over where the number of lanes changes."""
        out = []
        for _, _, a, b, _, own, other, _ in self.sections:
            l = other if back else own
            if not l:
                continue
            x = l[min(index, len(l) - 1)]
            out += [(x, a + (25 if out else 0)), (x, b - 25)]
        out[-1] = (out[-1][0], self.last)
        return out

    def paths(self, paths, obeys):
        """Paths of the traffic with their stop lines. `obeys` says whether a path passes a light."""
        out = []
        for id, way, group, p, *more in paths:
            if group.startswith('cross:'):
                h = [dict(signal=group[6:], cross=True, x=-ROAD - 3, z=round(next(q['z'] for q in self.signals if q['id'] == group[6:]) + 7.5 - 2.4, 3))]
            else:
                h = [dict(signal=q['id'], cross=False, x=round(x_on(p, z), 3), z=round(z, 3)) for q in self.signals for z in [q['z'] if way > 0 else q['farZ']] if obeys(id, way, z)]
            out.append(dict(dict(id=id, way=way, halts=h, points=pts(p)), **(more[0] if more else {})))
        self.traffic = out

    def road_edges(self, forecourt, island, open_medians=(), openings=()):
        """Kerbs, medians and the walls of the forecourt where the angkot can take fuel."""
        a, b, first, last = *forecourt, self.first, self.last
        walls = [rect(f'kerb_l{i}', -ROAD - .6, c, -ROAD, d) for i, (c, d) in enumerate([(first, a), (b, last)])] + [rect('kerb_r', ROAD, first, ROAD + .6, last)]
        for s in self.sections:
            if s[4] == 'Dual':
                c, d = s[2] + (14 if s[2] > first else 0), s[3] - (14 if s[3] < last and s[0] not in open_medians else 0)
                walls += [rect(f'median_{s[0]}' + (f'_{i}' if i else ''), -MEDIAN, e, MEDIAN, f) for i, (e, f) in enumerate(between(c, d, [g for g in openings if c < g[0] < d]))]
        return walls + [rect('fuel_back', -17.6, a, -17, b), rect('fuel_south', -17, a - .6, -ROAD - .6, a), rect('fuel_north', -17, b, -ROAD - .6, b + .6),
                        rect('fuel_island', -12.9, island - 3, -11.7, island + 3), rect('fuel_verge', -ROAD - .6, island - 4, -ROAD, island + 4), rect('edge_south', -ROAD, first - .6, ROAD, first), rect('edge_north', -ROAD, last, ROAD, last + .6)]

    def front_row(self, bridges, clear, hide):
        """The front row of real buildings; where the data shows a gap the street has a gap."""
        houses = []
        for side in 'LR':
            sgn = -1 if side == 'L' else 1
            free = [(a - .5, b + .5) for a, b in self.mouths[side]] + [(a - 1, b + 1) for a, b, _ in bridges] + clear[side]
            row = []
            for q in sorted((q for q in self.real['buildings'] if q['side'] == side and q['near'] < 34 and self.first < q['a'] and q['b'] < self.last), key=lambda q: q['near']):
                a, b = q['a'], q['b']
                for c, d in free + [(r[0], r[1]) for r in row]:       # cut away what is taken by a nearer building or a street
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
                near = max(KEEP, min(24, q['near'] + (2.8 if self.section((a + b) / 2)[4] == 'Dual' and side == 'L' else 0)))
                row.append((a, b, near, near + max(6, min(24, q['far'] - q['near'])), q['names']))
            for a, b, n, f, names in sorted(row):
                houses.append(dict(rect(f'{side}{round(a)}', sgn * n, a + .05, sgn * f, b - .05), name='; '.join(names[:2])))
        # houses that hide the ends of the side streets with traffic
        houses = [h for h in houses if not any(h['minX'] < q['maxX'] and h['maxX'] > q['minX'] and h['minZ'] < q['maxZ'] and h['maxZ'] > q['minZ'] for q in hide)]
        return houses + [dict(q, name='') for q in hide]

    def passing(self, bridges):
        """Passing over the broken middle line: two-way street, away from crossings, junctions with lights and bridges."""
        gaps = [(q['z'] - 25, q['z'] + 12) for q in self.crossings] + [(q['z'] - 55, q['farZ'] + 25) for q in self.signals] + [(a - 12, b + 12) for a, b, _ in bridges]
        return [rect(f'overtake_{i}', 0, a, ROAD, b) for q in self.sections if q[4] == 'TwoWay' for i, (a, b) in enumerate(between(q[2], q[3], [g for g in gaps if q[2] < g[1] and g[0] < q[3]])) if b - a > 40]

    def write(self, out, props, bridges, forecourt, bends, marks, slow, houses, flyovers=(), **own):
        """Writes the map. props is the file in which the Blender script put the carts and parked motorcycles people walk round."""
        stalls = [dict(x=p['x'], z=p['z']) for p in json.loads(props.read_text())['props'] if p['model'] == 'FoodCart' or p['model'].startswith('Moto_')] if props.exists() else []
        first, last, streets = self.first, self.last, self.streets
        bare = [(a, b) for a, b, _ in flyovers]              # nobody walks on a flyover
        north, south = between(first, last, self.mouths['R'] + bare), between(first, last, self.mouths['L'] + bare + [forecourt])
        data = dict(
            sections=[dict(name=q[1], id=q[0], minZ=q[2], maxZ=q[3], kind=q[4], own=q[5], back=q[6], flow=q[7]) for q in self.sections],
            shape=[dict(s=s, x=x, z=y) for s, x, y in self.real['shape'] if s <= last],
            roads=[rect('main', -ROAD, first, ROAD, last)] + [rect(q['id'], -80 if q['side'] == 'L' else ROAD, q['s'] - q['w'] / 2, -ROAD if q['side'] == 'L' else 80, q['s'] + q['w'] / 2) for q in streets] + bends,
            streets=[dict(id=q['id'], label=q['name'], z=q['s'], width=q['w'], side=-1 if q['side'] == 'L' else 1) for q in streets],
            sidewalks=[rect(f'walk_l{i}', -ROAD - WALK, a, -ROAD, b) for i, (a, b) in enumerate(south)] + [rect(f'walk_r{i}', ROAD, a, ROAD + WALK, b) for i, (a, b) in enumerate(north)],
            buildings=houses, forecourts=[rect('spbu', -17, forecourt[0], -ROAD, forecourt[1])], landmarks=[dict(id=i, label=n, x=x, z=z) for i, n, x, z in marks],
            bridges=[rect(n, -ROAD - WALK, a, ROAD + WALK, b) for a, b, n in bridges], overtake=self.passing([*bridges, *flyovers]),
            stops=self.stops, crossings=self.crossings, signals=self.signals, traffic=self.traffic, stalls=stalls, limit=50, slow=slow, roadHalfWidth=ROAD, startX=-4.15)
        if flyovers:
            data['flyovers'] = [rect(n, -ROAD - .6, a, ROAD + .6, b) for a, b, n in flyovers]
        data.update(own)
        out.write_text(json.dumps(data, ensure_ascii=False, separators=(',', ':')).replace('},{', '},\n{'))
        print(len(streets), 'streets', len(houses), 'buildings', [(s['id'], s['z']) for s in self.stops], out.stat().st_size // 1024, 'KB')
