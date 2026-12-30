"""Measures a route in OpenStreetMap data: 03 from Terminal Baranangsiang to Terminal Bubulak, 07 from Terminal Merdeka to Ciparigi.

Reads four Overture Maps downloads (segment, building, place, infrastructure; bbox 106.745 -6.612 106.812 -6.560,
for 07 106.775 -6.600 106.835 -6.525) from the folder given as argument, then the route number, and writes route_03.json or route_07.json: the streets in driving order, the true shape of the
route for the map page, side streets, crossings, traffic lights, bus stops, bridges and the buildings along it.
Everything is given as metres along the route (s) and metres to the right (+) or left (-) of the centre line."""
import heapq, json, math, sys
from collections import defaultdict
from pathlib import Path
from shapely import wkt
from shapely.geometry import LineString, Point

SRC = Path(sys.argv[1])
ROUTE = sys.argv[2] if len(sys.argv) > 2 else '03'
OUT = Path(__file__).with_name(f'route_{ROUTE}.json')
LA0, LO0 = -6.5962, 106.7912
KX, KY = 111320 * math.cos(math.radians(LA0)), 110574
xy = lambda p: ((p[0] - LO0) * KX, (p[1] - LA0) * KY)
read = lambda n: json.loads((SRC / f'full_{n}.json').read_text())


def coords(q):
    g = wkt.loads(q['wkt'])
    g = g.geoms[0] if g.geom_type.startswith('Multi') else g
    return [xy(p) for p in (g.exterior if g.geom_type == 'Polygon' else g).coords]


CLASSES = dict(primary=1, trunk=1, secondary=1.05, tertiary=1.15, residential=2.5, unclassified=2, living_street=4, service=4)
roads = [q for q in read('segment') if q['subtype'] == 'road' and q['class'] in CLASSES]

# street network with one-way streets
graph, place = defaultdict(list), {}
for q in roads:
    c = coords(q)
    line = LineString(c)
    way = 0
    for a in q.get('access_restrictions') or []:
        w = a.get('when') or {}
        if a.get('access_type') == 'denied' and w.get('heading') and not w.get('mode') and not w.get('during'):
            way = 1 if w['heading'] == 'backward' else -1
    ends = sorted((k['at'], k['connector_id']) for k in q['connectors'])
    at = [line.project(Point(p)) for p in c]
    for (t0, a), (t1, b) in zip(ends, ends[1:]):
        p = [line.interpolate(t0, True).coords[0]] + [c[i] for i in range(len(c)) if t0 * line.length + .05 < at[i] < t1 * line.length - .05] + [line.interpolate(t1, True).coords[0]]
        place[a], place[b] = p[0], p[-1]
        cost = (t1 - t0) * line.length * CLASSES[q['class']]
        if way != -1:
            graph[a].append((b, cost, q, p, way))
        if way != 1:
            graph[b].append((a, cost, q, p[::-1], way))


def near(la, lo, name=None):
    ks = place if name is None else {k for a in graph for k, _, q, _, _ in graph[a] if name in (q['name'] or '')}
    return min(ks, key=lambda k: math.dist(place[k], xy((lo, la))))


def path(a, b):
    best, back, todo = {a: 0}, {}, [(0, a)]
    while todo:
        d, u = heapq.heappop(todo)
        if u == b:
            break
        for v, w, q, p, way in graph[u]:
            if d + w < best.get(v, 1e18):
                best[v], back[v] = d + w, (u, q, p, way)
                heapq.heappush(todo, (d + w, v))
    out, u = [], b
    while u != a:
        out.append(back[u][1:])
        u = back[u][0]
    return out[::-1]


VIA = {'03': lambda: [near(-6.6040, 106.8068, 'Pajajaran'), near(-6.6035, 106.8010, 'Otto'), near(-6.59605, 106.7905, 'Kapten Muslihat'), near(-6.592, 106.772, 'Ishak'),
       near(-6.583, 106.765, 'Ibrahim Adjie'), near(-6.57, 106.753, 'Ibrahim Adjie'), near(-6.56892, 106.7584)],
       '07': lambda: [near(-6.5940, 106.7864, 'Perintis'), near(-6.5898, 106.7869, 'Mawar'), near(-6.5860, 106.7877, 'Merdeka'), near(-6.5822, 106.7945, 'RE. Martadinata'),
                      near(-6.5760, 106.7975, 'Pemuda'), near(-6.5680, 106.8030, 'Dadali'), near(-6.5530, 106.8100, 'Kedung Halang'), near(-6.5453, 106.8058, 'Kedung Halang'), near(-6.5408, 106.8056)]}
via = VIA[ROUTE]()
legs = [q for a, b in zip(via, via[1:]) for q in path(a, b)]
shape, streets, s = [], [], 0
for q, p, way in legs:
    if q['name'] and (not streets or streets[-1]['name'] != q['name']):
        streets.append(dict(name=q['name'], s=round(s), oneway=way != 0))
    s += LineString(p).length
    shape += p if not shape else p[1:]
line = LineString(shape)


def sd(p):
    a = line.project(Point(p))
    q, u, v = line.interpolate(a), line.interpolate(max(0, a - 2)), line.interpolate(min(line.length, a + 2))
    dx, dy = v.x - u.x, v.y - u.y
    return a, ((p[0] - q.x) * dy - (p[1] - q.y) * dx) / (math.hypot(dx, dy) or 1)


sides, seen = [], set()
for q in roads:
    c = coords(q)
    g = LineString(c)
    if q['class'] == 'service' or g.distance(line) > .5:
        continue
    for end, far in ((c[0], g.interpolate(min(25, g.length))), (c[-1], g.interpolate(max(0, g.length - 25)))):
        if Point(end).distance(line) < .5 and far.distance(line) > 9:
            a, k = round(sd(end)[0]), 'R' if sd((far.x, far.y))[1] > 0 else 'L'
            if (a, k) not in seen:
                seen.add((a, k))
                sides.append(dict(s=a, side=k, name=q['name'] or '', cls=q['class']))
points = []
for q in read('infra'):
    g = Point(LineString(coords(q)).centroid) if not q['wkt'].startswith('POINT') else Point(xy(wkt.loads(q['wkt']).coords[0]))
    if q['class'] in ('traffic_signals', 'crossing', 'bus_stop', 'platform', 'bus_station', 'bridge') and g.distance(line) < 15:
        a, d = sd((g.x, g.y))
        points.append(dict(kind=q['class'], s=round(a), d=round(d), name=q['name'] or ''))
names = []
for q in read('place'):
    if q['name']:
        p = xy(wkt.loads(q['wkt']).coords[0])
        if Point(p).distance(line) < 60:
            names.append((*sd(p), q['name']))
houses = []
for q in read('building'):
    c = coords(q)
    if LineString(c).distance(line) > 60:
        continue
    k = [sd(p) for p in c]
    a, d = [p[0] for p in k], [p[1] for p in k]
    if min(d) < 0 < max(d) or max(a) - min(a) < 3 or max(a) - min(a) > 220:
        continue
    r = sum(d) > 0
    inside = [n for x, y, n in names if min(a) - 2 < x < max(a) + 2 and min(d) - 4 < y < max(d) + 4]
    houses.append(dict(side='R' if r else 'L', a=round(min(a), 1), b=round(max(a), 1), near=round(min(map(abs, d)), 1), far=round(max(map(abs, d)), 1), names=([q['name']] if q['name'] else []) + inside[:3]))
data = dict(
    source='Overture Maps 2026-12-16, data from OpenStreetMap contributors (ODbL)', origin=[LA0, LO0], length=round(line.length, 1), streets=streets,
    shape=[[round(line.project(Point(p)), 1), round(p[0], 1), round(p[1], 1)] for p in line.simplify(1.5).coords],
    side_streets=sorted(sides, key=lambda q: q['s']), points=sorted(points, key=lambda q: q['s']), buildings=sorted(houses, key=lambda q: q['a']))
OUT.write_text(json.dumps(data, ensure_ascii=False, separators=(',', ':')).replace('},{', '},\n{'))
print([(q['s'], q['name']) for q in streets], len(sides), len(points), len(houses), len(data['shape']))
