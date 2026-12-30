"""The scenery of a whole route: 03 from Terminal Baranangsiang to Terminal Bubulak, and with ROUTE=07 in the environment
07 from Terminal Merdeka to Ciparigi (places_07.py; run 03 first, it makes the building kit and the motorcycles).

Everything is placed from route_map.json, so the picture, the colliders and the minimap agree: z is the distance
driven, x is metres to the right of the middle line. The route is far too long for one mesh, so it is cut up:
  Route_Ground     road, markings, kerbs, pavements, medians, bridges and fences, one object for every 100 m
  Route_Places     public places and landmarks, one object each
  Kapten_Muslihat  station, square, cathedral and offices of that street
  Kit_*            shop houses, houses and larger blocks; props.json stretches one over every real building outline
Files of route 07 end in _07. The game and the previews read props.json. The look of the buildings is modelled freely; position, width,
depth and distance from the street come from the map data."""
import bisect, random, sys
import build_street as B
from build_street import decal, flat, floor, shop, workshop, prop, props, plate, street_name, gantry, post_sign, arch_window, hip, soft, H1, KERB
from common import *

TAG = '' if ROUTE == '03' else '_' + ROUTE
MAP = json.loads((ROOT / f'godot/data/route_map{TAG}.json').read_text())
STOP = {s['id']: s for s in MAP['stops']}
E, WALK = MAP['roadHalfWidth'], 2.55
EDGE = E + WALK
FIRST, LAST = int(MAP['roads'][0]['minZ']), int(MAP['roads'][0]['maxZ'])
NOWHERE = -9999
KM0, KM1, KM = (2331, 2870, 2520) if ROUTE == '03' else (NOWHERE, NOWHERE, 0)     # this stretch of Kapten Muslihat has its own scenery
STEP = 100
SECTIONS = MAP['sections']
STREETS = MAP['streets']
MOUTH = {s: sorted((q['z'] - q['width'] / 2, q['z'] + q['width'] / 2) for q in STREETS if q['side'] == s) for s in (-1, 1)}
F = MAP['forecourts'][0]
RAIL = MAP.get('rail', dict(minZ=NOWHERE, maxZ=NOWHERE))
FLY = [(q['minZ'], q['maxZ']) for q in MAP.get('flyovers', [])]
LOW, RAMP = 5.5, 95                                      # how far the ground lies below a flyover, and how long its ramps are
JPO = MAP['footbridgeZ']


def low(y):
    """How far the ground beside the road lies below it: beside a flyover the road is up on its deck."""
    return max([min(1, (y - a) / RAMP, (b - y) / RAMP) * LOW for a, b in FLY if a < y < b] or [0])


# what stands where, for each route: arrows that turn, direction boards, slow down signs, parks along the right side, places without a wall or a cable
ARROWS = {'03': [((376, 392), (-4.15, -1.55), 0), ((2285, 2305), (4.1, 1.4), 1), ((2285, 2305), (-4.1, -1.4), 0)], '07': [((612, 632), (3.5,), 1), ((612, 632), (-3.5, 0), 0), ((5545, 5585), (3.5,), 1), ((5545, 5585), (-3.5, 0), 0)]}[ROUTE]
BOARDS = {'03': ((352, 'arah_kujang'), (1128, 'arah_surken'), (2276, 'arah_muslihat'), (2562, 'arah_anyar'), (2985, 'arah_veteran'), (4000, 'arah_gb'), (7800, 'arah_laladon'), (8290, 'arah_bubulak')),
          '07': ((336, 'arah_mawar'), (598, 'arah_merdeka'), (1318, 'arah_martadinata'), (2766, 'arah_pemuda'), (4040, 'arah_dadali'), (5540, 'arah_tubun'), (6010, 'arah_sholeh'), (6556, 'arah_ciparigi'))}[ROUTE]
SLOW = {'03': (560, 1700, 3300, 4600, 5400, 6500, 7600, 8600), '07': (215, 1000, 1700, 3100, 3860, 4560, 5900, 6700, 7300, 8250)}[ROUTE]
GREEN = {'03': [(466, 1168), (1182, 1218), (1520, 1905), (2012, 2150), (2192, 2318)], '07': []}[ROUTE]
OPEN = {'03': [(404, 470)], '07': []}[ROUTE]
OVER = [(q['minZ'], q['maxZ']) for q in [MAP.get('overpass')] if q]


class Chunks:
    """One mesh for every stretch of road."""

    def __init__(self, name):
        self.name, self.part = name, {}

    def __getitem__(self, z):
        k = int(z // STEP)
        if k not in self.part:
            self.part[k] = Mesh()
        return self.part[k]

    def objects(self):
        return [m.object(f'{self.name}_{k * STEP:05d}', weld=True) for k, m in sorted(self.part.items()) if m.f]


def cuts(a, b, step=STEP):
    """a..b in pieces that end where the chunks end."""
    while a < b - 1e-6:
        c = min(b, (math.floor(a / step + 1e-9) + 1) * step)
        yield a, c
        a = c


def section(z):
    return next(q for q in SECTIONS if z < q['maxZ'] or q is SECTIONS[-1])


def free(side, a, b, margin=0):
    """True when no side street, forecourt, railway or bridge cuts the verge between a and b."""
    if side < 0 and a < F['maxZ'] + margin and b > F['minZ'] - margin or a < RAIL['maxZ'] + 1 + margin and b > RAIL['minZ'] - 1 - margin:
        return False
    return not any(a < q1 + margin and b > q0 - margin for q0, q1 in MOUTH[side] + FLY) and not any(a < r['maxZ'] + margin and b > r['minZ'] - margin for r in MAP['bridges'])


def gaps(a, b, taken):
    out = []
    for c, d in sorted(taken):
        if d <= a or c >= b:
            continue
        if c > a:
            out.append((a, c))
        a = max(a, d)
    if a < b:
        out.append((a, b))
    return out


# ---------------------------------------------------------------- road
def ground():
    road, paint = Chunks('Road'), 'Road paint'
    z = .012
    bridges = [(r['minZ'], r['maxZ']) for r in MAP['bridges']]
    for a, b in cuts(FIRST, LAST):
        floor(road[a], -E, a, E, b, 0, 'Asphalt', 10)
    for q in STREETS:
        s, a, b = q['side'], q['z'] - q['width'] / 2, q['z'] + q['width'] / 2
        floor(road[q['z']], *sorted((s * E, s * 80))[:1], a, sorted((s * E, s * 80))[1], b, -.002, 'Asphalt', 10)
    for r in MAP['roads']:
        if r['id'].startswith('bend_'):
            floor(road[r['minZ']], r['minX'], r['minZ'], r['maxX'], r['maxZ'], -.004, 'Asphalt', 10)
    floor(road[F['minZ']], F['minX'], F['minZ'], F['maxX'], F['maxZ'], .004, 'Concrete', 4)

    def dashes(x, a, b, on=3, every=7, mat=paint):
        y = math.ceil(a / every) * every
        while y + on < b:
            if all(y + on < c['z'] - c['half'] - 1 or y > c['z'] + c['half'] + 1 for c in MAP['crossings'] if c['half'] < 2):
                flat(road[y], x - .06, y, x + .06, y + on, z, mat)
            y += every

    def line(x, a, b, w=.10, mat=paint):
        for c, d in cuts(a, b):
            floor(road[c], x - w / 2, c, x + w / 2, d, z, mat, 50)
    boxes = [(c['z'] - c['half'] - .4, c['z'] + c['half'] + .4) for c in MAP['crossings'] if c['half'] < 2] + [(s['z'] - .5, s['farZ'] + .5) for s in MAP['signals']]
    for q in SECTIONS:
        a, b = q['minZ'], q['maxZ']
        for lanes in (q['own'], q['back']):
            for u, v in zip(lanes, lanes[1:]):
                dashes((u + v) / 2, a, b)
        if q['kind'] == 'TwoWay':
            over = [(o['minZ'], o['maxZ']) for o in MAP['overtake'] if o['minZ'] < b and o['maxZ'] > a]
            for c, d in over:
                dashes(0, c, d, 3, 6)
            for c, d in gaps(a, b, over + boxes):
                line(-.10, c, d), line(.10, c, d)
        for s in (-1, 1):                                # edge line
            for c, d in gaps(a, b, boxes + MOUTH[s] + ([(F['minZ'], F['maxZ'])] if s < 0 else [])):
                line(s * (E - .32), c, d, .09)
    for c in MAP['crossings']:
        if c['half'] > 2:
            continue
        k = -5.1
        while k < 5:
            flat(road[c['z']], k, c['z'] - c['half'], k + .48, c['z'] + c['half'], z, 'Zebra')
            k += .96
    for s in MAP['signals']:
        flat(road[s['z']], -E + .2, s['z'] - .05, -.2 if section(s['z'])['back'] else E - .2, s['z'] + .35, z, paint)
        if section(s['z'])['back']:
            flat(road[s['farZ']], .2, s['farZ'] - .35, E - .2, s['farZ'] + .05, z, paint)

    def arrow(x, y, turn=0):
        m = road[y]
        flat(m, x - .07, y, x + .07, y + 1.6, z, paint)
        if turn:
            flat(m, min(x, x + turn * .55), y + 1.5, max(x, x + turn * .55), y + 1.64, z, paint)
            t = [(x + turn * .55, y + 1.25, z), (x + turn * .95, y + 1.57, z), (x + turn * .55, y + 1.89, z)]
            m.face(t if turn > 0 else t[::-1], paint)
        else:
            m.face([(x - .3, y + 1.6, z), (x + .3, y + 1.6, z), (x, y + 2.5, z)], paint)
    for q in SECTIONS:
        if len(q['own']) > 1:
            for y in range(int(q['minZ']) + 60, int(q['maxZ']) - 20, 190):
                for x in q['own']:
                    arrow(x, y)
    for at, lanes, turn in ARROWS:
        for y in at:
            for x in lanes:
                arrow(x, y, turn)
    # stop boxes: the same rectangles the rules use
    look = dict(Halte='Zone green', End='Zone green', Workshop='Zone cyan', Restricted='Zone red', Fuel='Zone cyan')
    for s in MAP['stops']:
        x0, x1, y0, y1, w, m, mat = max(-17, s['x'] - s['halfX']), s['x'] + s['halfX'], s['z'] - s['halfZ'], s['z'] + s['halfZ'], .12, road[s['z']], look[s['kind']]
        if s['kind'] != 'Fuel':
            x0 = max(x0, -E + .02)
        for q in ((x0, y0, x1, y0 + w), (x0, y1 - w, x1, y1), (x0, y0, x0 + w, y1), (x1 - w, y0, x1, y1)):
            flat(m, *q, z + .002, mat)
        if s['kind'] == 'Restricted':
            for i in range(14):
                a, b = y0 + (y1 - y0) * i / 14, y0 + (y1 - y0) * (i + 1) / 14
                p, q = (x0, x1) if i % 2 else (x1, x0)
                m.face([(p - .07, a, z + .003), (p + .07, a, z + .003), (q + .07, b, z + .003), (q - .07, b, z + .003)], mat)
    for r in (F,):
        for y in (F['minZ'] + 3, F['maxZ'] - 3):
            flat(road[y], -11, y - 1.2, -10.8, y + .6, .016, paint)
            road[y].face([(-11.25, y + .6, .016), (-10.55, y + .6, .016), (-10.9, y + 1.5, .016)], paint)
    # rails in the road
    c, m = (RAIL['minZ'] + RAIL['maxZ']) / 2, road[RAIL['minZ']]
    # pavements with painted kerbs and the ground behind them
    for w in MAP['sidewalks']:
        s = -1 if w['maxX'] < 0 else 1
        for a, b in cuts(w['minZ'], w['maxZ']):
            m = road[a]
            floor(m, w['minX'], a, w['maxX'], b, KERB, 'Pavers', 10)
            mid = s * 6.1
            flat(m, mid - .15, a, mid + .15, b, KERB + .004, 'Zone yellow')
            n = max(1, round(b - a))
            for i in range(n):
                p, q = a + (b - a) * i / n, a + (b - a) * (i + 1) / n
                pts = [(s * (E + .17), KERB + .005), (s * E, KERB - .01), (s * E, 0)]
                m.grid([[(x, y, h) for x, h in pts] for y in (p, q)], 'Kerb black' if i % 2 else 'Kerb white', smooth=False, flip=s < 0)
        for yy, fl in ((w['minZ'], 0), (w['maxZ'], 1)):
            q = [(w['minX'], yy, 0), (w['maxX'], yy, 0), (w['maxX'], yy, KERB), (w['minX'], yy, KERB)]
            road[min(yy, w['maxZ'] - .1)].face(q if not fl else q[::-1], 'Concrete')
    for s in (-1, 1):
        holes = MOUTH[s] + bridges + ([(F['minZ'], F['maxZ'])] if s < 0 else [])
        for a, b in gaps(FIRST, LAST, holes + FLY + [(KM0 + 2, KM1)]):
            for c, d in cuts(a, b):
                x0, x1 = sorted((s * EDGE, s * 13))
                floor(road[c], x0, c, x1, d, KERB - .006, 'Concrete' if (c // 300) % 2 else 'Plaza', 10)
        for a, b in gaps(FIRST, LAST, bridges + FLY):
            for c, d in cuts(a, b):
                x0, x1 = sorted((s * (13 if not (KM0 + 2 < c < KM1) else EDGE), s * 130))
                floor(road[c], x0, c, x1, d, -.03, 'Grass', 60)
    # medians: painted kerbs and a planted strip, as on Jalan Kapten Muslihat
    rnd = random.Random(4)
    for w in MAP['walls']:
        if not w['id'].startswith('median_'):
            continue
        x = w['maxX']
        for a, b in gaps(w['minZ'], w['maxZ'], [(c['z'] - c['half'], c['z'] + c['half']) for c in MAP['crossings'] if c['half'] < 2] + [(RAIL['minZ'] - 1, RAIL['maxZ'] + 1)]):
            for c, d in cuts(a, b):
                m = road[c]
                n = max(1, round(d - c))
                for i in range(n):
                    p, q = c + (d - c) * i / n, c + (d - c) * (i + 1) / n
                    mat = 'Kerb black' if i % 2 else 'Kerb white'
                    for s in (-1, 1):
                        pts = [(s * (x - .12), .20), (s * x, .18), (s * x, 0)]
                        m.grid([[(u, y, h) for u, h in pts] for y in (p, q)], mat, smooth=False, flip=s > 0)
                floor(m, -x + .12, c, x - .12, d, .19, 'Grass', 20)
                y = c + .8
                while y < d - .8:
                    h = rnd.uniform(.24, .38)
                    m.ellipsoid((rnd.uniform(-.03, .03), y, .16 + h * .7), (.24, .75, h), 'Hedge', 7, 5)
                    if rnd.random() < .3:                # flowers in the hedge
                        for _ in range(5):
                            m.ellipsoid((rnd.uniform(-.17, .17), y + rnd.uniform(-.4, .4), .18 + h * 1.62), (.05, .05, .04), rnd.choice(['Cloth Pink', 'Cloth Orange', 'Pump white']), 5, 3)
                    y += rnd.uniform(.95, 1.25)
            for y in (a, b):
                road[min(y, b - .1)].box((0, y, .1), (2 * x, .12, .2), 'Kerb white')
    for y in range(FIRST + 6, LAST, 14):                 # drain grates
        for s in (-1, 1):
            if free(s, y, y + 1):
                flat(road[y], s * (E - .2) - .2, y, s * (E - .2) + .2, y + .6, .014, 'Dark steel')
    for r in MAP['bridges']:
        bridge(road[(r['minZ'] + r['maxZ']) / 2], r)
    for a, b in FLY:
        flyover(road, a, b)
    return road


def flyover(road, a, b):
    """The road on its deck: concrete barriers with lamps, and on both sides the lower ground with the railway in the middle."""
    rail = (a + b) / 2 - 31.5                            # 2065, where the line Jakarta - Bogor passes under it
    for c, d in cuts(a, b):
        m, n = road[c], max(1, round((d - c) / 10))
        for i in range(n):
            p, q = c + (d - c) * i / n, c + (d - c) * (i + 1) / n
            u, v = low(p), low(q)
            for s in (-1, 1):
                rows = [[(s * x, y, -h) for x in (E + .55, 9, 16, 30, 60, 130)] for y, h in ((p, u + .03), (q, v + .03))]
                m.grid(rows, 'Concrete' if abs((p + q) / 2 - rail) < 9 else 'Grass', smooth=False, flip=s < 0)
                m.grid([[(s * (E + .55), y, z) for z in (-h - .1, 0)] for y, h in ((p, u), (q, v))], 'Wall worn', smooth=False, flip=s < 0)
                m.box((s * (E + .33), (p + q) / 2, .45), (.42, q - p, .90), 'Concrete')
                m.box((s * (E + .33), (p + q) / 2, .94), (.52, q - p, .08), 'Trim stone')
                m.tube([(s * (E + .33), p, 1.25), (s * (E + .33), q, 1.25)], .035, 'Steel', 6)
                m.box((s * (E + .33), p, 1.1), (.06, .06, .3), 'Steel')
    m = road[rail]
    for s in (-1, 1):                                    # two tracks with their overhead line, and a train that waits
        for t in (-2.6, 2.6):
            y = rail + t
            m.box((s * 68, y, -LOW + .05), (124, 3.2, .18), 'Trim stone')
            for k in (-.53, .53):
                m.box((s * 68, y + k, -LOW + .22), (124, .07, .14), 'Steel')
            m.tube([(s * (E + .7), y, -LOW + 5.1), (s * 130, y, -LOW + 5.1)], .015, 'Black plastic', 4, False)
        for x in range(14, 130, 28):
            m.box((s * x, rail + 5.6, -LOW + 3.2), (.22, .22, 6.4), 'Steel')
            m.box((s * x, rail + 1.5, -LOW + 6.0), (.12, 8.4, .12), 'Steel')
    for k in range(4):                                   # a commuter train without a name, seen from above
        x = 22 + 20.4 * k
        m.box((x, rail + 2.6, -LOW + 2.25), (20, 2.95, 2.9), 'Paint Silver')
        m.box((x, rail + 2.6, -LOW + 3.82), (19.6, 2.5, .28), 'Paint Grey')
        for q in (-1, 1):
            m.box((x, rail + 2.6 + q * 1.49, -LOW + 2.55), (18.4, .03, .85), 'Car glass')
            m.box((x, rail + 2.6 + q * 1.49, -LOW + 1.35), (20, .03, .30), 'Pump red')
        for u in (-6, 0, 6):
            m.box((x + u, rail + 2.6, -LOW + 4.05), (2.6, 1.7, .3), 'Dark steel')


def bridge(m, r):
    """River below, slopes, and the parapets with the name of the river."""
    a, b, red = r['minZ'], r['maxZ'], r['id'] == 'jembatan_merah'
    for s in (-1, 1):
        x0, x1 = sorted((s * EDGE, s * 130))
        floor(m, x0, a, x1, b, -4.2, 'River', 30)
        for y, d in ((a, 1), (b, -1)):
            q = [(x0, y, 0), (x1, y, 0), (x1, y + d * 3.5, -4.2), (x0, y + d * 3.5, -4.2)]
            m.face(q[::-1] if d > 0 else q, 'Grass')
        x = s * (EDGE - .12)
        m.box((x, (a + b) / 2, -.6), (.3, b - a, 1.6), 'Concrete')
        n = max(2, round((b - a) / 2))
        for i in range(n + 1):
            y = a + (b - a) * i / n
            m.box((x, y, KERB + .55), (.22, .22, 1.1), 'Lawang red' if red else 'Kerb white')
        for h in (.45, .80, 1.08):
            m.tube([(x, a, KERB + h), (x, b, KERB + h)], .04, 'Lawang red' if red else 'Fence yellow', 8)
        for y in (a, b):
            m.box((x, y, KERB + .8), (.5, .5, 1.6), 'Lawang red' if red else 'Wall white')
            m.box((x, y, KERB + 1.65), (.62, .62, .12), 'Trim stone')
    if r['id'] == 'cidepit':
        board(m, -7.0, a - 1.2, 'pl_cidepit', 2.6, 2.5)
    if red or r['id'] in ('otista_1', 'cisadane'):
        id = 'pl_jembatan_merah' if red else 'pl_cisadane' if r['id'] == 'cisadane' else 'pl_ciliwung'
        board(m, -7.0, a - 1.2, id, 2.6, 2.5)


def board(m, x, y, id, w, z):
    """Board on two posts over the pavement, read by drivers going along the route."""
    h = w / SIGNS[id][4]
    for q in (x - w / 2 + .1, x + w / 2 - .1):
        m.tube([(q, y + .05, KERB), (q, y + .05, z + h)], .035, 'Steel', 8)
    m.box((x, y, z + h / 2), (w + .06, .05, h + .06), 'Steel')
    m.sign([(x - w / 2, y - .03, z), (x + w / 2, y - .03, z), (x + w / 2, y - .03, z + h), (x - w / 2, y - .03, z + h)], id)


# ---------------------------------------------------------------- street furniture
def shelter(m, x, y, sign):
    old = B.SIGNS.get('halteA')
    B.shelter(m, x, y, sign)


def furniture(road):
    for s in MAP['stops']:
        if s['kind'] in ('Halte', 'End'):
            shelter(road[s['z']], s['waitX'], s['z'], 'stop_' + s['id'])
    s = STOP['LARANGAN']
    for y in (s['z'] - s['halfZ'], s['z'] - 1, s['z'] + s['halfZ']):
        plate(road[y], -5.85, y, 'larang_berhenti')
    post_sign(road[s['z']], -6.35, s['z'] - s['halfZ'] + 3, 'ngetem', 2.4, 2.3)
    for c in MAP['crossings']:
        y = c['z'] - 16
        while not free(-1, y - .5, y + .5) or any(abs(y - q['z']) < q['halfZ'] + 1.5 for q in MAP['stops']):
            y -= 1
        if c['half'] < 2:
            plate(road[y], -5.85, y, 'zebra')
        else:
            board(road[y], -6.9, y, 'pl_penyeberangan', 2.5, 2.4)
    for y in SLOW:
        plate(road[y], -5.85, y, 'pelan')
    if RAIL['minZ'] > FIRST:                             # as in the street: a yellow board 100 m before the line
        y = RAIL['minZ'] - 100
        board(road[y], -7.0, y - 5, 'pl_rel100', 2.7, 2.6)
        plate(road[y], -5.85, RAIL['minZ'] - 40, 'kereta')
    for q in STREETS:
        id = 'st_' + q['id']
        if id not in SIGNS:
            continue
        s, y = q['side'], q['z'] + q['width'] / 2 + .8
        if free(s, y - .2, y + .4):
            street_name(road[y], s * 5.9, y, id, 2.4)
    for q in SECTIONS:                                   # the name of the street itself, soon after it starts
        y = q['minZ'] + 34 if q['minZ'] > 0 else 112
        while not free(-1, y - 1, y + 1):
            y += 3
        street_name(road[y], -5.9, y, 'st_' + q['id'], 2.6)
    for y, id in BOARDS:
        while not free(-1, y - 1, y + 1):
            y -= 2
        gantry(road[y], y, id)
    rnd = random.Random(8)
    boxes = [(q['z'] - 9, q['z'] + 9) for q in MAP['stops']]
    for y in range(FIRST + 10, LAST - 10, 21):           # planters and bins
        for s in (-1, 1):
            if not free(s, y - 1, y + 2.5, 1) or s < 0 and any(a < y < b for a, b in boxes) or JPO - 4 < y < JPO + 14:
                continue
            m, x = road[y], s * 7.35
            m.lathe((x, y, KERB), (0, 0, 1), [(0, .25), (.05, .30), (.42, .36), (.46, .36), (.46, .30), (.40, .30), (.40, 0)], 'Concrete', 12)
            for k in range(4):
                a = k * 1.6
                m.ellipsoid((x + .14 * math.cos(a), y + .14 * math.sin(a), KERB + .62 + .06 * (k % 3)), (.22, .22, .26), 'Hedge', 7, 5)
            m.lathe((x, y + 1.3, KERB), (0, 0, 1), [(0, .15), (.62, .19), (.66, .20), (.66, 0)], 'Pole green', 10)
    # power poles with sagging cables on the left, not along the square and the palace
    tops = []
    for y in range(FIRST + 14, LAST, 27):
        while not free(-1, y - .5, y + .5, .5) or any(a < y < b for a, b in boxes):
            y += 2
        if KM0 - 5 < y < KM1 or any(a - 20 < y < b + 14 for a, b in OVER):
            continue
        m, x = road[y], -7.7
        m.lathe((x, y, KERB), (0, 0, 1), [(0, .15), (8.8, .09), (8.8, 0)], 'Concrete', 10)
        for h, w in ((8.3, 1.6), (7.5, 1.1)):
            m.box((x, y, h), (w, .09, .10), 'Dark steel')
            for k in (-1, -.35, .35, 1):
                m.lathe((x + k * w * .46, y, h + .05), (0, 0, 1), [(0, .03), (.10, .035), (.12, 0)], 'Pump white', 6)
        if len(tops) % 3 == 0:
            m.lathe((x + .32, y, 6.2), (0, 0, 1), [(0, 0), (0, .26), (.75, .26), (.80, 0)], 'Dark steel', 12)
        tops.append(y)
    for a, b in zip(tops, tops[1:]):
        if b - a < 60 and not any(a < c < b for c, _ in OVER):
            for h, k, sag, r in ((8.42, -.73, .55, .012), (8.42, .73, .60, .012), (7.62, 0, .5, .011), (6.7, .08, .80, .026), (6.35, .12, .95, .020)):
                road[a].tube([(-7.7 + k, a + (b - a) * t, h - sag * 4 * t * (1 - t)) for t in (i / 6 for i in range(7))], r, 'Black plastic', 4, False)


# ---------------------------------------------------------------- what stands between pavement and buildings
def verge(road, taken):
    """Walls, fences, hedges and trees where the data has no building, and yards in front of set back ones."""
    rnd, marks = random.Random(12), random.Random(13)

    def wall(s, a, b, x=8.5, mat='Wall white', h=2.0, cap='Trim stone'):
        for c, d in cuts(a, b):
            road[c].box((s * x, (c + d) / 2, h / 2), (.18, d - c, h), mat)
            road[c].box((s * x, (c + d) / 2, h + .04), (.30, d - c, .08), cap)
            y, u = c + .1, s * (x - .102)
            while y < d - 1.2:                           # rain marks, some bills, and green that hangs over
                k = min(d - y, marks.uniform(1.4, 2.6))
                q = [(u, y, 0), (u, y + k, 0)] if s < 0 else [(u, y + k, 0), (u, y, 0)]
                decal(road[c], 'stain', [(*q[0][:2], h * .2), (*q[1][:2], h * .2), (*q[1][:2], h), (*q[0][:2], h)])
                if marks.random() < .16:
                    decal(road[c], 'posters', [(*q[0][:2], .8), (*q[1][:2], .8), (*q[1][:2], .8 + k * .8), (*q[0][:2], .8 + k * .8)]) if k * .8 < h - .9 else None
                elif marks.random() < .22:
                    for _ in range(3):
                        road[c].ellipsoid((s * (x + marks.uniform(-.12, .25)), y + marks.uniform(0, k), h + marks.uniform(-.25, .15)), (.32, .55, .36), 'Hedge', 7, 5)
                y += k * marks.uniform(1.0, 1.7)

    def fence(s, a, b, x=8.5, iron='Dark steel', post='Wall white', every=3.2, base='Wall white'):
        for c, d in cuts(a, b):
            m, n = road[c], max(1, round((d - c) / every))
            m.box((s * x, (c + d) / 2, .38), (.24, d - c, .5), base)
            for h in (.85, 1.95):
                m.box((s * x, (c + d) / 2, h), (.05, d - c, .05), iron)
            for i in range(n):
                y = c + (d - c) * (i + .5) / n
                m.box((s * x, y, 1.15), (.40, .40, 2.1), post)
                m.box((s * x, y, 2.24), (.50, .50, .10), 'Trim stone')
            y = c + .12
            while y < d:
                m.box((s * x, y, 1.4), (.03, .03, 1.3), iron)
                y += .24

    def trees(s, a, b, every, x0, x1, k0, k1):
        y = a + every * .4
        while y < b - 1:
            prop('Tree', s * rnd.uniform(x0, x1), y, rnd.uniform(0, 360), rnd.uniform(k0, k1))
            y += every * rnd.uniform(.75, 1.25)
    # the botanical garden and the palace park run along the right side for almost two kilometres
    green = GREEN
    for a, b in green:
        parts = gaps(a, b, MOUTH[1] + [(r['minZ'], r['maxZ']) for r in MAP['bridges']] + taken[1])
        for c, d in parts:
            if d - c < 2:
                continue
            yellow = 1300 < c < 1700
            fence(1, c + .1, d - .1, iron='Fence yellow' if yellow else 'Dark steel', every=4.5 if c > 1900 else 3.2)
            trees(1, c, d, 10, 13, 18, .62, .95)
            trees(1, c, d, 14, 24, 34, 1.0, 1.5)
            for e, f in cuts(c, d):
                y = e + 1
                while y < f - .5:
                    road[e].ellipsoid((9.8 + rnd.uniform(-.2, .3), y, .7), (.7, 1.1, .85), 'Hedge', 7, 5)
                    y += 1.9
    for s in (-1, 1):
        for a, b in gaps(FIRST + 1, LAST - 1, MOUTH[s] + [(r['minZ'], r['maxZ']) for r in MAP['bridges']] + taken[s] + (green if s > 0 else [(F['minZ'], F['maxZ'])]) + [(KM0 - 4, KM1), *OPEN, *FLY]):
            if b - a < 1.6:
                continue
            kind = rnd.random()
            if b - a < 4 or kind < .5:
                wall(s, a + .05, b - .05, 8.6, rnd.choice(['Wall white', 'Wall worn', 'Wall mossy', 'Wall cream']), rnd.uniform(1.6, 2.4))
            elif kind < .75:
                fence(s, a + .05, b - .05, 8.6)
            elif b - a > 6:
                for e, f in cuts(a, b):
                    y = e + .8
                    while y < f - .5:
                        road[e].ellipsoid((s * 8.9, y, .6), (.6, 1.0, .75), 'Hedge', 7, 5)
                        y += 1.7
            if b - a > 7:
                trees(s, a, b, 9 if b - a > 25 else 7, 11.5, 15, .42, .68)
            if b - a > 24:
                trees(s, a, b, 15, 20, 30, .7, 1.1)


# ---------------------------------------------------------------- building kit
TRADES = ['kopi', 'sembako', 'bakso', 'fotokopi', 'nasi', 'apotek', 'cukur', 'pulsa', 'bangunan', 'laundry', 'elektronik', 'motor', 'roti', 'sepatu', 'seluler', 'ban', 'kain', 'gigi', 'sotomie', 'salon', 'jahit', 'mebel', 'buah', 'asinan', 'emas', 'buku']
KIT = []                                                 # name, width, depth, sort


def recentre(m, w, dx=0):
    """Front in the middle of the origin, so that a prop can be stretched to both sides."""
    m.v = [(x - w / 2 + dx, y, z) for x, y, z in m.v]
    return m


def house(w, rnd, floors):
    """Home with a tiled roof, a porch and a car port, set back behind a fence."""
    d, wall = 9, rnd.choice(['Wall cream', 'Wall white', 'Wall mint', 'Wall yellow', 'Wall terracotta', 'Wall blue'])
    H = 3.2 * floors + .2
    m = Mesh()
    for q in (((0, 0), (w, 0)), ((w, 0), (w, d)), ((w, d), (0, d)), ((0, d), (0, 0))):
        (a, b), (c, e) = q
        m.face([(a, b, 0), (c, e, 0), (c, e, H), (a, b, H)], wall)
    hip(m, 0, w, 0, d, H, 2.4, rnd.choice(['Roof tile', 'Roof tile old']), .8)
    m.box((w / 2, d / 2, .2), (w + .14, d + .14, .4), 'Trim stone')
    n = max(2, round(w / 3))
    for f in range(floors):
        for i in range(n):
            x, z = w * (i + .5) / n, .35 + 3.2 * f
            if f == 0 and i == n // 2:
                m.box((x, -.03, z + 1.05), (1.1, .1, 2.1), 'Wood')
                m.box((x, -.05, z + 2.35), (1.1, .08, .35), 'Window lit')
            else:
                B.win(m, x, z + .75, min(1.7, w / n - .7), 1.35, 0, rnd.choices([0, 1], [3, 2])[0], rnd.randrange(12))
    x0 = w * (n // 2 + .5) / n
    hip(m, x0 - 1.9, x0 + 1.9, -2.4, .2, 2.75, .9, 'Roof tile', .3)
    for x in (x0 - 1.7, x0 + 1.7):
        m.box((x, -2.2, 1.4), (.24, .24, 2.8), 'Wall white')
    m.box((x0, -1.1, .1), (4.0, 2.4, .2), 'Plaza')
    m.box((x0, -1.0, 2.68), (.5, .1, .05), 'Neon white')
    return m


def kit():
    """The models that props.json puts on the outlines of ordinary buildings."""
    from landmarks import building
    rnd, out = random.Random(21), []

    def add(name, w, d, sort, m):
        KIT.append((name, w, d, sort))
        r = empty(name)
        o = recentre(m, w).object(name + '_Mesh', r)
        soft(o, 30)
        out.append((name, r))
    walls = B.WALLS
    for i, t in enumerate(TRADES):
        w = (4.4, 5.2, 6.0, 7.0, 8.2)[i % 5]
        m = workshop(w, 8, rnd) if False else shop(w, 8, rnd, t, (0, 1, 1, 2, 0, 1, 2)[i % 7], walls[(i * 5 + 1) % len(walls)], rnd.random() < .72)
        add(f'Kit_Shop_{i:02d}', w, 8, 'shop', m)
    for i in range(6):                                   # several shops under one roof
        n, unit = (2, 3, 2, 3, 4, 3)[i], (5.0, 4.6, 6.2, 5.4, 4.6, 6.0)[i]
        m, floors, wall = Mesh(), rnd.choice([1, 2, 2]), walls[i * 3 % len(walls)]
        for k in range(n):
            m.add(shop(unit, 9, rnd, TRADES[(i * 4 + k * 7) % len(TRADES)], floors, wall, rnd.random() < .7), Matrix.Translation((unit * k, 0, 0)))
        add(f'Kit_Row_{i}', unit * n, 9, 'row', m)
    for i in range(7):
        w = (7, 9, 11, 13, 8, 10, 15)[i]
        add(f'Kit_House_{i}', w, 9, 'house', house(w, rnd, (1, 1, 2, 2, 2, 1, 2)[i]))
    for i, (w, style, floors, roof) in enumerate(((20, 'plain', 2, 'tile'), (26, 'glass', 3, 'flat'), (24, 'fins', 3, 'flat'), (32, 'mall', 3, 'flat'), (22, 'columns', 2, 'tile'), (38, 'plain', 3, 'flat'))):
        m, _ = building(w, 15, '', rnd.choice(['Wall white', 'Wall cream']), roof, style, floors, rnd)
        add(f'Kit_Block_{i}', w, 15, 'block', m)
    for name, r in out if ROUTE == '03' else ():
        export(name, [r])
    clear()


def pick(sort, w, rnd, last):
    """The kit model whose width fits best, but not the one that was used just before."""
    c = sorted((abs(math.log(w / q[1])), rnd.random(), q) for q in KIT if q[3] == sort and q[0] not in last)
    c = [q for k, _, q in c if k < .28] or [c[0][2]]
    return rnd.choice(c[:7])


def put(b, w, z, rnd, last, sort):
    side = -1 if b['maxX'] < 0 else 1
    near = min(abs(b['minX']), abs(b['maxX']))
    q = pick(sort, w, rnd, last)
    last.append(q[0])
    del last[:-4]
    prop(q[0], side * near, z, 90 * side, 1.0, stretch=round(w / q[1], 3), deep=round(max(.7, min(1.7, (b['maxX'] - b['minX']) / q[2])), 3), **({'up': -round(low(z), 2)} if low(z) else {}))


def outlines():
    """One or more kit models on every real outline without a model of its own."""
    rnd, last = random.Random(33), []
    taken = {-1: [], 1: []}
    for b in MAP['buildings']:
        side = -1 if b['maxX'] < 0 else 1
        near, a, c = min(abs(b['minX']), abs(b['maxX'])), b['minZ'], b['maxZ']
        if b['id'].startswith('km_'):
            continue
        if near < 14:
            taken[side].append((a, c))
        if b['id'] in PLACES or b['id'].startswith(('hide_', 'end_')):
            continue
        w = c - a
        if near >= 13 and w < 19 and rnd.random() < .6:
            put(b, w, (a + c) / 2, rnd, last, 'house')
        elif w >= 19 and near >= 12:
            put(b, w, (a + c) / 2, rnd, last, 'block') if w < 46 else [put(b, w / 2, a + w * k, rnd, last, 'block') for k in (.25, .75)]
        elif w < 9.6:
            put(b, w, (a + c) / 2, rnd, last, 'shop')
        elif w < 21:
            put(b, w, (a + c) / 2, rnd, last, 'row')
        else:
            n = round(w / 13)
            for k in range(n):
                put(b, w / n, a + w * (k + .5) / n, rnd, last, 'row')
    return taken


# ---------------------------------------------------------------- public places
def face(b, side):
    """Local frame of a building: front on y = 0 looking to -y, x from 0 along the street."""
    near = min(abs(b['minX']), abs(b['maxX']))
    return Matrix.Translation((side * near, b['maxZ'] if side > 0 else b['minZ'], 0)) @ Matrix.Rotation(-side * math.pi / 2, 4, 'Z')


def name_wall(m, side, y, id, w=5.4, x=8.75, z=.35):
    """Low wall at the pavement with the name, turned a little towards the driver on both sides."""
    h = w / SIGNS[id][4]
    m.box((side * x, y, (z + h + .25) / 2), (.42, w + .5, z + h + .25), 'Trim stone')
    a = side * (x - .23)
    q = [(a, y + side * w / 2, z), (a, y - side * w / 2, z), (a, y - side * w / 2, z + h), (a, y + side * w / 2, z + h)]
    m.sign(q, id)
    B.post_sign(m, side * 7.2, y - w / 2 - 1.6, id, 2.5, 2.35)


def mosque(w, d, rnd):
    """Hall with arched windows, a green dome and a minaret; front looks to -y."""
    m, H = Mesh(), 6.0
    for q in (((0, 0), (w, 0)), ((w, 0), (w, d)), ((w, d), (0, d)), ((0, d), (0, 0))):
        (a, b), (c, e) = q
        m.face([(a, b, 0), (c, e, 0), (c, e, H), (a, b, H)], 'Wall white')
    m.face([(0, 0, H), (w, 0, H), (w, d, H), (0, d, H)], 'Concrete')
    for z in (.4, 3.3, H):
        m.box((w / 2, d / 2, z), (w + .3, d + .3, .28), 'Trim stone' if z < H else 'Shutter green')
    n = max(3, int(w / 2.6)) | 1
    for i in range(n):
        x = w * (i + .5) / n
        arch_window(m, x, 0, .5, 1.5, 2.6, 'Window lit', door=abs(i - n // 2) < 2)
        arch_window(m, x, 0, 3.7, .9, 1.7, 'Window cool')
    r = min(w, d) * .27
    c = (w / 2, d / 2, H)
    m.lathe(c, (0, 0, 1), [(0, r * .92), (1.4, r * .92), (1.45, r)], 'Wall white', 24)
    m.lathe(c, (0, 0, 1), [(1.4 + r * 1.35 * math.sin(a), r * (1.02 if a else 1) * math.cos(a) ** .8) for a in (math.pi / 2 * k / 9 for k in range(9))] + [(1.4 + r * 1.38, 0)], 'Shutter green', 28)
    m.lathe((c[0], c[1], H + 1.4 + r * 1.35), (0, 0, 1), [(0, .06), (1.4, .04), (1.4, 0)], 'Gold', 8)
    m.ellipsoid((c[0], c[1], H + 2.3 + r * 1.35), (.22, .22, .22), 'Gold', 10, 8)
    for x, y in ((.6, .6), (w - .6, .6)):
        m.lathe((x, y, H), (0, 0, 1), [(0, .6), (1.2, .6), (1.6, .5), (2.1, .28), (2.4, 0)], 'Shutter green', 16)
    t = (w + 1.6, 1.4)                                   # minaret
    m.lathe((*t, 0), (0, 0, 1), [(0, 1.15), (12, .95), (12.1, 1.5), (12.5, 1.5), (12.5, .85), (15.4, .8), (15.5, 1.05), (17.6, .1), (18.6, .03), (18.6, 0)], 'Wall white', 16)
    m.lathe((*t, 15.5), (0, 0, 1), [(0, 1.1), (.6, 1.0), (1.4, .55), (2.1, .1)], 'Shutter green', 16)
    for k in range(4):
        a = math.pi / 2 * k
        m.box((t[0] + .84 * math.cos(a), t[1] + .84 * math.sin(a), 14), (.5 if k % 2 else .12, .12 if k % 2 else .5, 1.9), 'Window lit')
    return m


def temple(w, d, rnd):
    """Vihara: red columns under a wide tiled roof with raised corners."""
    m, H = Mesh(), 5.0
    m.box((w / 2, d / 2 + 1.5, H / 2), (w, d - 3, H), 'Wall terracotta')
    m.box((w / 2, d / 2, .3), (w + .6, d + .6, .6), 'Trim stone')
    n = max(4, int(w / 3.6))
    for i in range(n + 1):
        x = .5 + (w - 1) * i / n
        m.lathe((x, .4, .6), (0, 0, 1), [(0, .30), (.2, .30), (.22, .20), (H - 1.0, .20), (H - .8, .34), (H - .5, .34)], 'Lawang red', 12)
        if i < n:
            m.ellipsoid((x + (w - 1) / n / 2, .1, H - 1.2), (.26, .26, .32), 'Letters' if i % 2 else 'Pump red', 10, 8)
            m.box((x + (w - 1) / n / 2, 2.98, 2.1), ((w - 1) / n * .62, .1, 2.9), 'Lawang red' if i % 2 else 'Window lit')
    m.box((w / 2, .4, H - .25), (w + .4, .5, .5), 'Gold')
    for x0, x1, y0, y1, z in ((-.2, w + .2, -.6, d, H), (w * .22, w * .78, d * .22, d * .72, H + 2.2)):
        hip(m, x0, x1, y0, y1, z, 2.6, 'Roof tile', .9, 1.6)
        for x, s in ((x0 - .9, -1), (x1 + .9, 1)):
            for y, t in ((y0 - .9, -1), (y1 + .9, 1)):
                m.tube([(x, y, z), (x + s * .35, y + t * .35, z + .35), (x + s * .45, y + t * .45, z + 1.0)], [.12, .09, .03], 'Gold', 6)
    return m


def tugu():
    """Tugu Kujang on its three-cornered island, with the white colonnade of the Botanical Garden behind it."""
    m, c = Mesh(), (17.5, 444)
    pts = [(9.2, 433.5), (30, 435), (14, 459)]
    for z, k, mat in ((KERB, 1.0, 'Kerb white'), (KERB + .22, .94, 'Trim stone'), (KERB + .30, .90, 'Grass')):
        cx, cy = sum(p[0] for p in pts) / 3, sum(p[1] for p in pts) / 3
        q = [(cx + (x - cx) * k, cy + (y - cy) * k, z) for x, y in pts]
        m.face(q, mat)
        for a, b in zip(q, q[1:] + q[:1]):
            m.face([(a[0], a[1], 0), (b[0], b[1], 0), b, a], mat if mat != 'Grass' else 'Trim stone')
    for k, (r, h) in enumerate(((4.6, .5), (3.6, .5), (2.7, .6))):
        z = KERB + .3 + sum(q[1] for q in ((0, 0), (4.6, .5), (3.6, .5))[:k + 1])
        m.lathe((*c, z), (0, 0, 1), [(0, r), (h, r), (h, 0)], 'Trim stone', 6, smooth=False)
    z = KERB + 1.9
    m.lathe((*c, z), (0, 0, 1), [(0, 1.9), (2.6, 1.7), (2.8, 1.95), (3.1, 1.95), (3.1, 1.25), (17.0, .78), (17.2, 1.0), (17.6, 1.0), (17.6, 0)], 'Obelisk', 4, smooth=False)
    for k in range(4):                                   # pale ribs on the edges
        a = math.pi / 2 * k
        m.tube([(c[0] + 1.30 * math.cos(a), c[1] + 1.30 * math.sin(a), z + 3.1), (c[0] + .82 * math.cos(a), c[1] + .82 * math.sin(a), z + 17)], .05, 'Steel', 5)
    # the blade: a curved sickle shape with a notch, a hand thick
    prof = [(0, 0), (.30, .2), (.34, 1.4), (.62, 2.3), (.70, 3.2), (.42, 4.4), (-.10, 5.6), (-.02, 4.4), (-.22, 3.6), (-.10, 2.9), (-.30, 2.2), (-.26, 1.2), (-.30, .2)]
    a, b = [(c[0] + x, c[1] - .07, z + 17.6 + h) for x, h in prof], [(c[0] + x, c[1] + .07, z + 17.6 + h) for x, h in prof]
    for i in range(1, len(prof) - 1):
        m.face([a[0], a[i], a[i + 1]], 'Gold'), m.face([b[0], b[i + 1], b[i]], 'Gold')
    for p, q, r, s in zip(a, a[1:] + a[:1], b[1:] + b[:1], b):
        m.face([p, s, r, q], 'Gold')
    # colonnade: ten white columns on a shallow curve that open the garden
    n, R, cx, cy = 10, 34, 12, 497
    top = []
    for i in range(n):
        t = math.radians(-92 + 52 * i / (n - 1))
        x, y = cx + R * math.cos(t), cy + R * math.sin(t)
        top.append((x, y))
        m.lathe((x, y, 0), (0, 0, 1), [(0, .78), (.8, .78), (.85, .56), (8.0, .48), (8.2, .72), (8.7, .72)], 'Pump white', 16)
    for (x0, y0), (x1, y1) in zip(top, top[1:]):
        L = math.hypot(x1 - x0, y1 - y0)
        rot = Matrix.Rotation(math.atan2(y1 - y0, x1 - x0), 3, 'Z')
        m.box(((x0 + x1) / 2, (y0 + y1) / 2, 9.15), (L + .5, 1.3, .9), 'Pump white', rot)
        m.box(((x0 + x1) / 2, (y0 + y1) / 2, 9.70), (L + .8, 1.7, .2), 'Trim stone', rot)
    m.object('Place_Tugu_Kujang')
    q = Mesh()
    for x, y in ((12, 437), (24, 437), (14.5, 454)):
        garden(q, x, y)
    q.object('Place_Tugu_Lamps')


FLOODS = []
BENGKEL = dict(minX=-18, maxX=-9, minZ=STOP['BENGKEL']['z'] - 4.5, maxZ=STOP['BENGKEL']['z'] + 4.5)


def garden(m, x, y, tint='warm'):
    m.lathe((x, y, 0), (0, 0, 1), [(0, .12), (.4, .11), (.44, .05), (3.2, .04), (3.2, 0)], 'Dark steel', 8)
    m.ellipsoid((x, y, 3.4), (.22, .22, .22), 'Lamp lens', 10, 8)
    FLOODS.append(dict(x=round(x, 2), z=round(y, 2), y=3.7, cool=tint == 'cool'))


def gate(name, z, side, id, x=9.0, w=9.0, red=False):
    """Entrance with two pillars and a beam with the name, parallel to the street."""
    m = Mesh()
    a, mat = side * x, 'Lawang red' if red else 'Wall white'
    for y in (z - w / 2, z + w / 2):
        m.box((a, y, 2.4), (.9, .9, 4.8), mat)
        m.box((a, y, 4.9), (1.2, 1.2, .2), 'Trim stone')
        m.ellipsoid((a, y, 5.3), (.32, .32, .32), 'Lamp lens', 12, 8)
    m.box((a, z, 4.35), (.5, w, .9), mat)
    L = w * .82
    h = L / SIGNS[id][4]
    s = a - side * .27
    m.sign([(s, z + side * L / 2, 4.35 - h / 2), (s, z - side * L / 2, 4.35 - h / 2), (s, z - side * L / 2, 4.35 + h / 2), (s, z + side * L / 2, 4.35 + h / 2)], id)
    for i in range(int(w / .3)):
        y = z - w / 2 + .5 + .3 * i
        if y < z + w / 2 - .4:
            m.box((a, y, 1.3), (.04, .04, 2.5), 'Dark steel')
    for hh in (.3, 2.4):
        m.box((a, z, hh), (.06, w - .8, .06), 'Dark steel')
    B.post_sign(m, side * 7.2, z - w / 2 - 1.8, id, 2.5, 2.35)
    m.object('Place_' + name)


def lawang():
    """The red gate over the mouth of Jalan Suryakencana."""
    m, z, x = Mesh(), 1160, -9.6
    for y in (z - 6.4, z + 6.4):
        m.box((x, y, .5), (1.5, 1.5, 1.0), 'Trim stone')
        m.lathe((x, y, 1.0), (0, 0, 1), [(0, .52), (6.4, .46)], 'Lawang red', 18)
        for h in (1.2, 6.9):
            m.lathe((x, y, h), (0, 0, 1), [(0, .62), (.3, .62), (.3, .5)], 'Gold', 18)
    for h, t in ((6.0, .5), (7.4, .8)):
        m.box((x, z, h), (.6, 15.4, t), 'Lawang red')
        m.box((x, z, h + t / 2 + .06), (.8, 15.8, .12), 'Gold')
    L, id = 9.6, 'pl_suryakencana'
    h, a = L / SIGNS[id][4], x + .36
    m.sign([(a, z - L / 2, 6.72 - h / 2), (a, z + L / 2, 6.72 - h / 2), (a, z + L / 2, 6.72 + h / 2), (a, z - L / 2, 6.72 + h / 2)], id)
    for k, (w, zz) in enumerate(((17.5, 7.9), (8, 9.6))):   # roofs in two tiers
        q = Mesh()
        hip(q, -w / 2, w / 2, -1.0, 1.0, 0, 1.3, 'Roof tile', .8, 1.2)
        m.add(q, Matrix.Translation((x, z, zz)) @ Matrix.Rotation(math.pi / 2, 4, 'Z'))
        if k == 0:
            m.box((x, z, 9.4), (.7, 6.8, .6), 'Lawang red')
        for s in (-1, 1):
            m.tube([(x, z + s * (w / 2 + .7), zz + .1), (x, z + s * (w / 2 + 1.2), zz + .5), (x, z + s * (w / 2 + 1.3), zz + 1.2)], [.14, .1, .03], 'Gold', 6)
    for i in range(6):
        y = z - 5 + 2 * i
        m.ellipsoid((x + .1, y, 5.3), (.24, .24, .3), 'Pump red' if i % 2 else 'Letters', 10, 8)
    m.object('Place_Lawang')


def glass_mall(b):
    """Slanted glass front at the bend of Jalan Juanda, without any brand."""
    m = Mesh()
    x0, x1, z0, z1 = b['minX'], b['maxX'], b['minZ'] - 40, b['maxZ']
    m.box(((x0 + x1) / 2 - 2, (z0 + z1) / 2, 8), (x1 - x0 - 4, z1 - z0, 16), 'Wall white')
    n, r = int((z1 - z0) / 4), 5
    for i in range(n):
        a, c = z0 + (z1 - z0) * i / n, z0 + (z1 - z0) * (i + 1) / n
        for k in range(r):
            h0, h1 = 4.2 + 2.6 * k, 4.2 + 2.6 * (k + 1)
            q = lambda h: x1 - 4 + 5.4 * (h - 4.2) / 13
            m.face([(q(h0), a + .06, h0 + .06), (q(h0), c - .06, h0 + .06), (q(h1), c - .06, h1 - .06), (q(h1), a + .06, h1 - .06)], 'Glass blue' if (i * 7 + k * 3) % 5 else 'Window cool')
        m.tube([(x1 - 4.05, a, 4.2), (x1 + 1.3, a, 17.2)], .07, 'Frame white', 5)
        m.face([(x1 - 3.9, a + .1, .3), (x1 - 3.9, c - .1, .3), (x1 - 3.9, c - .1, 3.6), (x1 - 3.9, a + .1, 3.6)], 'Shop shelf', [(0, 0), (1.2, 0), (1.2, 1), (0, 1)])
    for k in range(r + 1):
        h = 4.2 + 2.6 * k
        x = x1 - 4 + 5.4 * (h - 4.2) / 13 + .03
        m.box((x, (z0 + z1) / 2, h), (.12, z1 - z0, .12), 'Frame white')
    for y in (z0, z1):
        q = [(x1 - 4, y, 0), (x1 - 4, y, 4.2), (x1 + 1.4, y, 17.2), (x1 - 8, y, 17.2), (x1 - 8, y, 0)]
        m.face(q if y == z0 else q[::-1], 'Wall white')
    m.box(((x1 + 1.4 + x0) / 2, (z0 + z1) / 2, 17.4), (x1 - x0 + 2, z1 - z0 + .6, .5), 'Trim stone')
    m.box((x1 - 2.4, (z0 + z1) / 2, 3.9), (4, z1 - z0, .3), 'Trim stone')
    m.box((x1 - .5, (z0 + z1) / 2, 3.72), (.06, z1 - z0, .05), 'Neon white')
    m.object('Place_Mall')
    for i in range(3):
        FLOODS.append(dict(x=x1 + 2, z=round(z0 + (z1 - z0) * (i + .5) / 3, 1), y=5, cool=True))


def bus(paint, stripe, id):
    """A large coach without brand, 11.6 m long, nose to +y, standing on z = 0."""
    m, L = Mesh(), 5.8
    half = [(1.20, .38), (1.25, .60), (1.26, 1.45), (1.24, 2.55), (1.17, 2.95), (.98, 3.18), (.55, 3.26)]
    ring = [(-x, z) for x, z in half] + [(x, z) for x, z in half[::-1]]
    rows = []
    for y, k, lift in ((-L, .955, .06), (-L + .12, 1, 0), (L - .55, 1, 0), (L - .16, .985, .03), (L, .93, .10)):
        rows.append([Vector((x * k, y - (max(0, z - 1.25) * .16 if y > L - .4 else 0), .38 + (z - .38) * (1 - lift * .4) + lift * .2)) for x, z in ring])
    m.grid(rows, paint, close=True)
    m.face(rows[0], paint), m.face(rows[-1][::-1], paint)
    for s in (-1, 1):
        x = s * 1.262
        for z, h, mat in ((1.12, .22, stripe), (.52, .16, 'Trim')):
            m.box((x, 0, z), (.012, 2 * L - .7, h), mat)
        for i in range(7):                               # side windows, some with a light behind them
            y = -L + 1.05 + 1.42 * i
            m.box((s * 1.252, y, 2.02), (.035, 1.34, .98), 'Window cool' if i in (1, 4) else 'Car glass')
        m.box((x, L - 1.02, 1.55), (.03, .86, 2.1), 'Car glass')
        m.tube([(s * 1.1, L - .30, 2.75), (s * 1.42, L + .16, 2.62), (s * 1.44, L + .16, 2.1)], .025, 'Black plastic', 6)
        m.box((s * 1.44, L + .17, 2.12), (.20, .07, .46), 'Black plastic')
        m.box((s * .88, L - .03, .80), (.46, .10, .20), 'Head lamp')
        m.box((s * 1.10, -L - .01, 1.05), (.16, .06, .50), 'Tail lamp')
        for y in (L - 2.55, -L + 2.75):
            w, r = .15, .50
            m.lathe((s * (1.22 - w), y, r), (s, 0, 0), [(-w, r * .6), (-w, r * .95), (w * .8, r), (w, r * .95), (w, r * .62), (w * .5, r * .56), (w * .7, 0)], 'Rubber', 22)
            m.lathe((s * (1.22 - w), y, r), (s, 0, 0), [(w * 1.03, r * .60), (w * .6, r * .5), (w * .9, r * .2), (w * .9, 0)], 'Alloy', 18)
            m.lathe((s * 1.16, y, r + .02), (s, 0, 0), [(.10, r * 1.16), (.108, r * 1.02)], 'Trim', 22)
    front = lambda z: L + .015 - max(0, z - 1.25) * .16
    glass = [[Vector((x, front(z), z)) for x in (-1.06, -.5, .5, 1.06)] for z in (1.28, 1.9, 2.52)]
    m.grid(glass, 'Car glass'), m.grid(glass, 'Car glass', flip=True)
    m.box((0, L + .02, .52), (2.1, .10, .26), 'Dash light')
    m.box((0, -L - .02, 2.2), (1.9, .04, .8), 'Car glass')
    z, h = 2.72, 1.5 / SIGNS[id][4]                      # where it goes, over the windscreen
    q = [(.75, front(z) + .03, z), (-.75, front(z) + .03, z), (-.75, front(z + h) + .03, z + h), (.75, front(z + h) + .03, z + h)]
    m.sign(q, id)
    return m


def fittings(m, side, z0, z1, cx, line):
    """What people use on a platform: benches, bins, timetable boards, kiosks and the board of the line overhead."""
    n = max(2, int((z1 - z0 - 12) / 9))
    for i in range(n):
        y = z0 + 8 + (z1 - z0 - 16) * i / (n - 1)
        for d in (-.42, .42):                            # seats back to back
            m.box((cx + d, y, .80), (.40, 2.2, .05), 'Awning blue')
            m.box((cx + d * .42, y, 1.05), (.05, 2.2, .42), 'Awning blue')
            for t in (-.9, .9):
                m.box((cx + d, y + t, .58), (.34, .05, .42), 'Steel')
        m.lathe((cx, y + 1.9, .37), (0, 0, 1), [(0, .17), (.70, .20), (.72, 0)], 'Pole green', 10)
    for y in (z0 + 5.5, z1 - 5.5):                       # read from both directions
        h = 3.2 / SIGNS[line][4]
        m.box((cx, y, 3.35), (3.3, .10, h + .10), 'Dark steel')
        for d in (-1, 1):
            a, b = (cx - 1.6, cx + 1.6) if d < 0 else (cx + 1.6, cx - 1.6)
            m.sign([(a, y + d * .06, 3.35 - h / 2), (b, y + d * .06, 3.35 - h / 2), (b, y + d * .06, 3.35 + h / 2), (a, y + d * .06, 3.35 + h / 2)], line)
        for x in (cx - 1.3, cx + 1.3):
            m.tube([(x, y, 3.5), (x, y, 4.4)], .02, 'Steel', 6)


def kiosk(m, x, y, side, id, colour):
    """Small stall with a lit counter towards the street."""
    m.box((x, y, 1.45), (2.2, 3.0, 2.5), 'Wall white')
    f = x - side * 1.11
    m.box((f, y, 1.75), (.05, 2.5, 1.1), 'Shop shelf')
    m.box((f - side * .22, y, 1.16), (.5, 2.7, .07), 'Wood')
    m.box((f - side * .45, y, 2.52), (1.1, 3.1, .07), colour)
    h = 2.6 / SIGNS[id][4]
    m.sign([(f - side * .03, y + side * 1.3, 2.75 - h / 2 + .1), (f - side * .03, y - side * 1.3, 2.75 - h / 2 + .1), (f - side * .03, y - side * 1.3, 2.75 + h / 2 + .1), (f - side * .03, y + side * 1.3, 2.75 + h / 2 + .1)], id)


def terminal(name, z0, z1, side, id, x=12.0, deep=26, line=None, coaches=0):
    """Open terminal: long steel roofs over the platforms and a gate at the street. Parked angkots are props."""
    m = Mesh()
    a, b = sorted((side * x, side * (x + deep)))
    floor(m, a - 3, z0, b, z1, KERB - .10, 'Concrete', 8)
    for k in range(2):
        cx = side * (x + 5 + 12 * k)
        for i in range(6):
            y = z0 + 5 + (z1 - z0 - 10) * i / 5
            for d in (-2.6, 2.6):
                m.tube([(cx + d, y, 0), (cx + d, y, 4.0)], .09, 'Pole green', 8)
        L = z1 - z0 - 6
        for s in (-1, 1):
            q = [(cx + s * 3.6, z0 + 3, 3.9), (cx, z0 + 3, 5.2), (cx, z0 + 3 + L, 5.2), (cx + s * 3.6, z0 + 3 + L, 3.9)]
            m.face(q, 'Corrugated'), m.face(q[::-1], 'Corrugated')
        for i in range(4):
            y = z0 + 7 + (L - 8) * i / 3
            m.box((cx, y, 4.1), (.12, 1.5, .06), 'Neon white')
        m.box((cx, (z0 + z1) / 2, .22), (1.6, L - 4, .30), 'Kerb white')
        FLOODS.append(dict(x=round(cx, 1), z=round((z0 + z1) / 2, 1), y=3.7, cool=True))
        if line:
            fittings(m, side, z0, z1, cx, line)
    c = (z0 + z1) / 2
    if line:                                             # the hall of the terminal behind the platforms, and kiosks between
        from landmarks import building
        w, back = min(44, z1 - z0 - 4), x + deep + (17 if coaches else 3)
        floor(m, *sorted((side * (x + deep - .1), side * (back + 12)))[:1], z0, sorted((side * (x + deep - .1), side * (back + 12)))[1], z1, KERB - .10, 'Concrete', 8)
        q, (tx, ty, tz, size) = building(w, 11, '', 'Wall white', 'joglo' if coaches else 'tile', 'columns', 2, random.Random(len(name)))
        L = 12.5
        h = L / SIGNS[id][4]
        q.box((w / 2, -.16, 6.55), (L + .5, .2, h + .4), 'Dark steel')
        q.sign([(w / 2 - L / 2, -.28, 6.55 - h / 2), (w / 2 + L / 2, -.28, 6.55 - h / 2), (w / 2 + L / 2, -.28, 6.55 + h / 2), (w / 2 - L / 2, -.28, 6.55 + h / 2)], id)
        T = Matrix.Translation((side * back, c + side * w / 2, 0)) @ Matrix.Rotation(-side * math.pi / 2, 4, 'Z')
        m.add(q, T)
        for i, (k, colour) in enumerate((('pl_loket', 'Awning blue'), ('pl_kantin', 'Awning red'), ('pl_tunggu', 'Awning green'))):
            kiosk(m, side * (x + deep - 1.6), z0 + 9 + i * (z1 - z0 - 18) / 2, side, k, colour)
        for i in range(coaches):                         # intercity coaches in their bays, noses to the street
            k = i % 3
            y = z0 + 7 + (z1 - z0 - 14) * i / max(1, coaches - 1)
            b = bus(('Paint White', 'Paint Navy', 'Paint Silver')[k], ('Pump red', 'Paint Yellow', 'Angkot blue')[k], ('pl_bus_jakarta', 'pl_bus_bandung')[i % 2])
            m.add(b, Matrix.Translation((side * (x + deep + 8.4), y, KERB - .09)) @ Matrix.Rotation(side * math.pi / 2, 4, 'Z'))
        FLOODS.append(dict(x=round(side * (x + deep + 4), 1), z=round(c, 1), y=7, cool=True))
    g = side * 9.2
    for y in (c - 6, c + 6):
        m.box((g, y, 2.8), (.6, .6, 5.6), 'Dark steel')
    m.box((g, c, 5.3), (.4, 12.6, 1.5), 'Dark steel')
    s, L = g - side * .22, 10.6
    h = L / SIGNS[id][4]
    m.sign([(s, c + side * L / 2, 5.3 - h / 2), (s, c - side * L / 2, 5.3 - h / 2), (s, c - side * L / 2, 5.3 + h / 2), (s, c + side * L / 2, 5.3 + h / 2)], id)
    B.post_sign(m, side * 7.2, z0 + 1, id, 2.6, 2.4)
    m.object('Place_' + name)
    for i in range(4):
        for k in range(2):
            prop(('Car_Angkot', 'Car_Angkot_02')[(i + k) % 2], side * (x + 1.1 + 12 * k), z0 + 9 + (z1 - z0 - 16) * i / 3, (0, 180)[k])


def filling_station(name, side, z0, z1, id='pl_spbu_lain'):
    """A filling station that is only passed by."""
    m = Mesh()
    a, b, c = 9.0, 26, (z0 + z1) / 2
    x0, x1 = sorted((side * a, side * b))
    floor(m, sorted((side * 5.5, side * b))[0], z0, sorted((side * 5.5, side * b))[1], z1, KERB + .004, 'Concrete', 5)
    cx, H = side * 15, 4.9
    m.box((cx, c, H + .28), (11, 14, .5), 'Pump white')
    for y in (c - 7.02, c + 7.02):
        m.box((cx, y, H + .28), (11.1, .06, .56), 'Pump red')
    m.box((cx - side * 5.5, c, H + .28), (.06, 14.1, .56), 'Pump red')
    m.box((cx - side * 5.55, c, H - .02), (.05, 14, .06), 'Neon white')
    for x in (-2.6, 2.6):
        m.box((cx + x, c, .16), (1.2, 7, .3), 'Kerb white')
        for y in (-1.6, 1.6):
            m.add(B.pump(), Matrix.Translation((cx + x, c + y, .28)))
        for y in (-2.9, 2.9):
            m.lathe((cx + x, c + y, .2), (0, 0, 1), [(0, .2), (H, .17)], 'Pump white', 12)
        for y in (-4.4, 0, 4.4):
            m.box((cx + x, c + y, H + .01), (1.1, 1.1, .03), 'Neon white')
    B.post_sign(m, side * 7.0, z0 + 1.2, id, 2.6, 3.0)
    m.object('Place_' + name)
    FLOODS.append(dict(x=cx, z=round(c, 1), y=4.6, cool=True))


# building id: board, look of building() or a function, wall, roof, floors, fence in front
PLACES = {
    'L568': ('sdn_bangka', 'colonial', 'Wall white', 'tile', 1), 'L597': ('sdn_otista', 'colonial', 'Wall yellow', 'tile', 2), 'L791': ('al_ikhlas', mosque), 'L1115': ('dhanagun', temple), 'L1086': ('pasar_bogor', 'mall', 'Wall worn', 'flat', 3),
    'L1213': ('kehutanan', 'fins', 'Wall white', 'flat', 4), 'L1282': ('museum_tanah', 'colonial', 'Wall white', 'tile', 2), 'R1261': ('agro', 'colonial', 'Wall white', 'tile', 2), 'R1358': ('museum_zoologi', 'colonial', 'Wall cream', 'tile', 1),
    'R1440': ('bpn', 'columns', 'Wall white', 'tile', 2), 'L1509': ('pajak', 'glass', 'Wall white', 'flat', 4), 'L1671': ('hotel', 'fins', 'Wall cream', 'flat', 5), 'R1950': ('kantor_pos', 'colonial', 'Wall white', 'tile', 2), 'L387': ('hotel', 'glass', 'Wall white', 'flat', 6),
    'R2156': ('balai_kirti', 'library', 'Wall white', 'flat', 2), 'L2190': ('pustaka', 'colonial', 'Wall white', 'tile', 2), 'L2279': ('sman1', 'colonial', 'Wall white', 'tile', 2), 'R287': ('alumni', 'columns', 'Wall white', 'flat', 3),
    'L3065': ('mall', 'mall', 'Wall white', 'flat', 4), 'L3135': ('sd_panaragan', 'colonial', 'Wall cream', 'tile', 1), 'R3105': ('sd_panaragan2', 'colonial', 'Wall yellow', 'tile', 2), 'R3205': ('nurul_ikhlas', mosque), 'L3184': ('mall', 'glass', 'Wall white', 'flat', 5),
    'L3362': ('lelang', 'columns', 'Wall white', 'tile', 3), 'R4018': ('diploma', 'fins', 'Wall white', 'flat', 3), 'R4292': ('pasar_gb', 'mall', 'Wall worn', 'tile', 2), 'L4685': ('nurul_amal', mosque), 'L4963': ('nurul_amal2', mosque), 'L5139': ('sd_gb', 'colonial', 'Wall mint', 'tile', 2),
    'L6274': ('smk_infokom', 'plain', 'Wall blue', 'flat', 3), 'L6371': ('stikes', 'glass', 'Wall white', 'flat', 4), 'R6722': ('sd_sinbar', 'colonial', 'Wall yellow', 'tile', 1), 'L6850': ('al_azhar', 'columns', 'Wall white', 'tile', 3), 'R7106': ('distan', 'columns', 'Wall cream', 'tile', 2),
    'R8163': ('al_madinah', mosque), 'L8270': ('hotel', 'fins', 'Wall white', 'flat', 7),
}
SPECIAL = {'L1471', 'R7270', 'R8549', 'R3436'}           # the glass mall and the other filling stations


def named_places(rnd):
    """The buildings in PLACES with their boards, yards and lamps."""
    from landmarks import building
    at = {b['id']: b for b in MAP['buildings']}
    for id, spec in PLACES.items():
        if id not in at:
            print('NOT IN THE MAP', id)
            continue
        b, sign, look = at[id], 'pl_' + spec[0], spec[1]
        side = -1 if b['maxX'] < 0 else 1
        near, w, d = min(abs(b['minX']), abs(b['maxX'])), b['maxZ'] - b['minZ'], b['maxX'] - b['minX']
        m = Mesh()
        if callable(look):
            q = look(w, d, rnd)
        else:
            q, (tx, ty, tz, size) = building(w, d, '', spec[2], spec[3], look, spec[4], rnd)
            L = min(w * .7, 11 if look in ('mall', 'glass', 'fins', 'library') else 5.2)
            h = L / SIGNS[sign][4]
            q.box((tx, ty + .08, tz), (L + .2, .16, h + .16), 'Dark steel')
            q.sign([(tx - L / 2, ty - .02, tz - h / 2), (tx + L / 2, ty - .02, tz - h / 2), (tx + L / 2, ty - .02, tz + h / 2), (tx - L / 2, ty - .02, tz + h / 2)], sign)
        m.add(q, face(b, side))
        c = (b['minZ'] + b['maxZ']) / 2
        if near > 12:                                    # a yard with a low wall, lawn, lamps and the name at the street
            y0, y1 = b['minZ'] + .3, b['maxZ'] - .3
            for y2, y3 in ((y0, c - 3.4), (c + 3.4, y1)):
                if y3 - y2 > 1:
                    m.box((side * 8.75, (y2 + y3) / 2, .55), (.3, y3 - y2, .8), 'Wall white')
                    m.box((side * 8.75, (y2 + y3) / 2, 1.0), (.42, y3 - y2, .10), 'Trim stone')
                    if near > 15:
                        x0, x1 = sorted((side * 9.4, side * (near - 4.4)))
                        floor(m, x0, y2 + .3, x1, y3 - .3, KERB + .02, 'Grass', 8)
                        if near > 18:
                            prop('Tree', side * 12, y2 + 2 if y2 == y0 else y3 - 2, rnd.uniform(0, 360), rnd.uniform(.5, .66))
            floor(m, *sorted((side * 8, side * near))[:1], c - 3.2, sorted((side * 8, side * near))[1], c + 3.2, KERB + .01, 'Plaza', 6)
            name_wall(m, side, max(y0 + 3.2, c - 7) if w > 12 else c, sign, min(5.0, w * .5 if w < 12 else 5.0), 8.72)
            if w > 14:
                garden(m, side * (near - 3), c - 4.2, 'cool' if look in ('glass', 'fins') else 'warm')
                garden(m, side * (near - 3), c + 4.2, 'cool' if look in ('glass', 'fins') else 'warm')
        else:
            B.post_sign(m, side * 7.0, b['minZ'] + 1, sign, 2.6, 2.5)
            FLOODS.append(dict(x=round(side * (near - 1.6), 1), z=round(c, 1), y=3.4, cool=False))
        m.object('Place_' + id)
    return at


def fuel_and_workshop(sign):
    """The filling station and the workshop that the angkot can use."""
    old, B.SIGNS['spbu'] = B.SIGNS['spbu'], B.SIGNS[sign]
    before = set(bpy.data.objects)
    B.spbu()
    o = next(o for o in bpy.data.objects if o not in before)
    o.name = 'Place_Spbu_Loji' if ROUTE == '03' else 'Place_Spbu_Own'
    o.location.y = STOP['SPBU']['z'] - B.STOP['C']['z']
    bpy.context.view_layer.update()
    o.data.transform(o.matrix_basis)
    o.matrix_basis = Matrix.Identity(4)
    B.SIGNS['spbu'] = old
    FLOODS.append(dict(x=-12.3, z=STOP['SPBU']['z'], y=4.6, cool=True))
    m = Mesh()
    m.add(workshop(9, 9, random.Random(3)), face(BENGKEL, -1))
    m.object('Place_Bengkel')


def places():
    from landmarks import building
    rnd = random.Random(17)
    at = named_places(rnd)
    glass_mall(at['L1471'])
    tugu()
    lawang()
    gate('Kebun_Raya', 1172, 1, 'pl_kebun_raya', 9.4, 10)
    gate('Balai_Kota', 2030, 1, 'pl_balai_kota', 9.0, 9)
    m = Mesh()                                           # the town hall behind its lawn
    q, (tx, ty, tz, size) = building(46, 16, '', 'Wall white', 'tile', 'colonial', 2, rnd)
    m.add(q, Matrix.Translation((30, 2053, 0)) @ Matrix.Rotation(-math.pi / 2, 4, 'Z'))
    B.floor(m, 9.5, 2008, 26, 2052, KERB + .02, 'Grass', 8)
    m.box((18, 2030, KERB + .03), (17, 6.4, .04), 'Plaza')
    for y in (2022, 2038):
        garden(m, 24, y)
    m.object('Place_Balai_Kota_House')
    m = Mesh()                                           # Istana Bogor: far behind the trees, a long white palace with a dome
    q, _ = building(88, 18, '', 'Wall white', 'flat', 'colonial', 2, rnd)
    m.add(q, Matrix.Translation((66, 2268, 0)) @ Matrix.Rotation(-math.pi / 2, 4, 'Z'))
    m.lathe((74, 2224, 8), (0, 0, 1), [(0, 6), (2.5, 6), (2.6, 6.4), (4.4, 5.6), (6.6, 3.6), (7.8, 1.2), (8.1, 0)], 'Pump white', 28)
    B.floor(m, 14, 2196, 64, 2262, .0, 'Grass', 16)
    for y in (2206, 2224, 2242):
        garden(m, 60, y, 'cool')
    m.object('Place_Istana')
    terminal('Terminal_Baranangsiang', 96, 158, 1, 'pl_term_bs', line='pl_jalur_bubulak', coaches=6)
    terminal('Terminal_Laladon', 7925, 7950.5, -1, 'pl_term_laladon', 11, 18)
    terminal('Terminal_Bubulak', 8824, 8872, -1, 'pl_term_bubulak', 12, 26, line='pl_jalur_bs')
    filling_station('Spbu_Panaragan', 1, 3440, 3472)
    filling_station('Spbu_Sindangbarang', 1, 7270, 7292)
    filling_station('Spbu_Bubulak', 1, 8549, 8579)
    fuel_and_workshop('pl_spbu_loji')


def skyline():
    """Roofs behind the front row, with a few lit windows."""
    rnd, out = random.Random(6), Chunks('Skyline')
    for s in (-1, 1):
        y = FIRST
        while y < LAST - 12:
            w = rnd.uniform(9, 17)
            park = ROUTE == '03' and s > 0 and (440 < y < 1180 or 1500 < y < 2331)
            x, d = rnd.uniform(52, 74), rnd.uniform(8, 13)
            a, b = y, y + w
            y = b + rnd.uniform(0, 9)
            if park or any(a < q1 + 1 and b > q0 - 1 for q0, q1 in MOUTH[s]) or any(a < r['maxZ'] + 3 and b > r['minZ'] - 3 for r in [*MAP['bridges'], RAIL, *(dict(minZ=(q0 + q1) / 2 - 39, maxZ=(q0 + q1) / 2 - 24) for q0, q1 in FLY)]) or KM0 - 70 < a < KM1 and s > 0 and x < 66:
                continue
            m, h = Mesh(), rnd.choice([3.4, 3.4, 6.6, 6.6, 9.8, 13])
            block(m, s * x, (a + b) / 2, d, w, h, rnd)
            out[a].add(m, Matrix.Translation((0, 0, -low((a + b) / 2))))
    for b in MAP['buildings']:                           # they hide the ends of side streets with traffic
        if b['id'].startswith(('hide_', 'end_')):
            x0, x1, z0, z1 = b['minX'], b['maxX'], b['minZ'], b['maxZ']
            n = max(1, round((z1 - z0) / 14))
            for i in range(n):
                a, c = z0 + (z1 - z0) * i / n, z0 + (z1 - z0) * (i + 1) / n
                block(out[a], (x0 + x1) / 2, (a + c) / 2, x1 - x0, c - a - .3, rnd.choice([6.6, 9.8]), rnd)
    return out


def block(m, x, y, w, d, h, rnd):
    mat = rnd.choice(B.WALLS)
    m.box((x, y, h / 2), (w, d, h), mat)
    if h < 7 and w < 20:
        q = Mesh()
        hip(q, x - w / 2, x + w / 2, y - d / 2, y + d / 2, h, 2.2, rnd.choice(['Roof tile', 'Roof tile old']), .6, min(w, d) * .45) if w > d else None
        if w > d:
            m.add(q, Matrix.Identity(4))
        else:
            m.box((x, y, h + .15), (w + .4, d + .4, .3), 'Roof tile old')
    else:
        m.box((x, y, h + .15), (w + .3, d + .3, .3), 'Concrete')
    s = -1 if x > 0 else 1
    for f in range(max(1, int(h // 3.2))):
        for c in range(int(d // 2.6)):
            g = rnd.choices(['Window dark', 'Window lit', 'Window cool'], [6, 3, 1])[0]
            m.box((x + s * (w / 2 + .01), y - d / 2 + 1.3 + 2.6 * c, 1.8 + 3.2 * f), (.04, 1.2, 1.3), g)


# ---------------------------------------------------------------- Kapten Muslihat, drawn in its own frame
def kapten_muslihat():
    """Runs the older scripts of that street and turns the result round: new z = 2520 - z, new x = -x."""
    import landmarks
    keep = lambda b: KM - (b['minZ'] + b['maxZ']) / 2 < KM1 and b['id'] != 'side_0'
    B.MAP['buildings'][:] = [b for b in B.MAP['buildings'] if keep(b) or b['id'] == 'hedge_istana']
    first = len(props)
    B.shops(), B.station(), B.side_streets(), B.park(), B.footbridge()
    yards, floods = landmarks.landmarks()
    for x, y, yaw, k in yards:
        prop('Tree', x, y, yaw, k)
    rnd = random.Random(2)
    for y in (-246, -236, -219, -208):
        prop('Tree', -14 + rnd.uniform(-2, 2), y, rnd.uniform(0, 360), rnd.uniform(.5, .62))
    for p in props[first:]:
        p['x'], p['z'], p['yaw'] = round(-p['x'], 2), round(KM - p['z'], 2), round((p['yaw'] + 180) % 360, 1)
    for f in floods:
        FLOODS.append(dict(f, x=round(-f['x'], 2), z=round(KM - f['z'], 2)))
    drop = ('Palace', 'Shops_S', 'Skyline', 'Park_Frame', 'Park_Letters_1', 'Park_Letters_2')
    for o in list(bpy.context.scene.objects):
        if o.name.startswith(drop):
            bpy.data.objects.remove(o)
    p = next(q for q in MAP['parks'] if q['id'] == 'alun_alun')      # the name on a frame at the first corner, towards the driver
    q, x, y = Mesh(), p['minX'] + 5.2, p['minZ'] + 1.6
    for u in (x - 4.2, x + 4.2):
        q.box((u, y, KERB + 2.5), (.28, .28, 5.0), 'Wall white')
    for h in (KERB + 1.0, KERB + 4.95):
        q.box((x, y, h), (8.7, .20, .12), 'Wall white')
    q.box((x, y - .25, KERB + .9), (8.2, .06, .05), 'Neon white')
    T = Matrix.Translation((0, KM, 0)) @ HALF
    for o in list(bpy.context.scene.objects):
        o.data.transform(T @ o.matrix_basis)
        o.matrix_basis = Matrix.Identity(4)
    q.object('Park_Frame')
    text('ALUN-ALUN', (x, y, KERB + 3.75), 1.42, 'Letters', (math.pi / 2, 0, 0), name='Park_Letters_1', depth=.06)
    text('KOTA BOGOR', (x, y, KERB + 1.95), 1.24, 'Letters', (math.pi / 2, 0, 0), name='Park_Letters_2', depth=.06)
    for o in bpy.context.scene.objects:
        if o.name.startswith(('Shops', 'Station', 'Park', 'Foot', 'Side', 'Lots')) and 'Letters' not in o.name:
            soft(o, 30)
    export('Kapten_Muslihat', list(bpy.context.scene.objects))
    clear()


def wear(road):
    """Traces of use on the road: covers, repairs, cracks, oil, tyre marks, and leaves along the kerb."""
    rnd = random.Random(77)

    def lay(name, x, y, a, b, turn=0.0, h=.0075, m=None):
        c, s = math.cos(turn), math.sin(turn)
        decal(m or road[y], name, [(x + c * u - s * v, y + s * u + c * v, h) for u, v in ((-a / 2, -b / 2), (a / 2, -b / 2), (a / 2, b / 2), (-a / 2, b / 2))])
    clear_of = [(c['z'] - c['half'] - 1.5, c['z'] + c['half'] + 1.5) for c in MAP['crossings']] + [(r['minZ'] - 1, r['maxZ'] + 1) for r in MAP['bridges']] + [(RAIL['minZ'] - 3, RAIL['maxZ'] + 3)]
    y = FIRST + 4
    while y < LAST - 6:
        lanes = section(y)['own'] + section(y)['back']
        if not any(a < y < b for a, b in clear_of):
            x, name = rnd.choice(lanes), rnd.choices(['manhole', 'cracks', 'patch', 'oil', 'tyres'], [2, 5, 4, 3, 4])[0]
            if name == 'manhole':
                lay(name, x + rnd.uniform(-.7, .7), y, .78, .78, rnd.uniform(0, 3), .009)
            elif name == 'cracks':
                k = rnd.uniform(1.6, 3.2)
                lay(name, x + rnd.uniform(-.4, .4), y, k, k * rnd.uniform(1, 1.6), rnd.uniform(0, 6))
            elif name == 'patch':
                lay(name, x, y, rnd.uniform(1.0, 2.4), rnd.uniform(1.4, 5), 0, .006)
            elif name == 'oil':
                k = rnd.uniform(.5, 1.3)
                lay(name, x, y, k, k * 1.4, rnd.uniform(0, 6))
            else:
                lay(name, x, y, 2.3, rnd.uniform(5, 11), rnd.uniform(-.03, .03))
        y += rnd.uniform(2.5, 7)
    for s in (-1, 1):                                    # wind and rain carry the leaves to the kerb
        y = FIRST + 5
        while y < LAST - 5:
            if free(s, y - 1, y + 1, 1) and not any(a < y < b for a, b in clear_of):
                k = rnd.uniform(1.0, 2.2)
                lay('litter', s * (E - .55), y, 1.0, k * 1.4, 0)
                if rnd.random() < .6:
                    lay('litter', s * 7.0, y + 1, 1.8, 1.8, rnd.uniform(0, 6), KERB + .006)
            y += rnd.uniform(5, 15)


def clutter(road, taken):
    """What stands in front of the shops: parked motorcycles, folding signs, crates, gallons and stools."""
    rnd = random.Random(55)
    keep = [(q['z'] - 11, q['z'] + 11) for q in MAP['stops']] + [(p['z'] - 3, p['z'] + 3) for p in props if p['model'] == 'FoodCart'] + [(KM0, KM1)]
    shops = [(p, p['x'] / abs(p['x'])) for p in props if p['model'].startswith(('Kit_Shop', 'Kit_Row')) and abs(p['x']) < 10.5]
    for p, s in shops:
        y, dice = p['z'], rnd.random()
        if not free(s, y - 2.6, y + 2.6, .5) or any(a < y < b for a, b in keep):
            continue
        if dice < .42:                                   # a row of motorcycles, noses to the shop
            n = rnd.choice([1, 2, 2, 3, 4])
            for k in range(n):
                prop('Moto_' + rnd.choice('ABC'), s * rnd.uniform(7.55, 7.65), y + (k - (n - 1) / 2) * .82, (90 if s > 0 else -90) + rnd.uniform(-9, 9))
        elif dice < .72:
            m, x = road[y], s * 7.75
            q = rnd.choice(TRADES)
            z, h = KERB, 1.0
            for t in (-1, 1):                            # folding sign, one face for each direction
                a, b = (x - .36, x + .36) if t < 0 else (x + .36, x - .36)
                m.face([(a, y + t * .22, z + .05), (b, y + t * .22, z + .05), (b, y + t * .03, z + h), (a, y + t * .03, z + h)], 'Frame white')
                m.sign([(a, y + t * .20 + t * .012, z + .52), (b, y + t * .20 + t * .012, z + .52), (b, y + t * .175 + t * .012, z + .665), (a, y + t * .175 + t * .012, z + .665)], q)
            for k in range(rnd.randint(1, 3)):
                m.box((s * 7.85, y + .9 + .5 * k, KERB + .14), (.36, .44, .28), rnd.choice(['Wood', 'Paint Taxi', 'Pump red', 'Awning green']))
        else:
            m = road[y]
            for k in range(rnd.randint(2, 5)):           # water gallons
                m.lathe((s * 7.85, y - .7 + .32 * k, KERB), (0, 0, 1), [(0, 0), (0, .13), (.32, .135), (.40, .06), (.46, .055), (.46, 0)], 'Glass blue', 10)
            for k in range(rnd.randint(1, 3)):           # plastic stools
                m.lathe((s * rnd.uniform(7.6, 7.9), y + 1.3 + .5 * k, KERB), (0, 0, 1), [(0, .17), (.42, .13), (.44, .14), (.44, 0)], rnd.choice(['Pump red', 'Awning blue', 'Awning green']), 10)


def motorcycles():
    """The motorcycles of the traffic without the person and the helmet, leaning on the side stand."""
    for k in 'ABC':
        bpy.ops.import_scene.fbx(filepath=str(MODELS / f'Rider_{k}.fbx'))
        root, part = empty('Moto_' + k), []
        for o in list(bpy.context.selected_objects):
            if o.type != 'MESH' or o.name.startswith('Person'):
                continue
            me, M = o.data.copy(), HALF @ o.matrix_world
            for i, q in enumerate(me.materials):
                me.materials[i] = material(q.name.split('.')[0].replace('imported ', ''))
            n = link(bpy.data.objects.new('Moto_%s_%s' % (k, o.name.split('.')[0]), me))
            me.transform(Matrix.Rotation(math.radians(-9), 4, 'Y') @ M)
            helmet = [i for i, q in enumerate(me.materials) if q.name.startswith(('Helmet', 'Visor'))]
            if helmet:
                import bmesh
                b = bmesh.new()
                b.from_mesh(me)
                bmesh.ops.delete(b, geom=[f for f in b.faces if f.material_index in helmet], context='FACES')
                b.to_mesh(me), b.free()
            part.append(n)
        for o in list(bpy.context.scene.objects):
            if o is not root and o not in part:
                bpy.data.objects.remove(o)
        for o in part:
            o.parent = root
        export('Moto_' + k, [root])
        clear()


def lamps_and_carts(taken):
    rnd = random.Random(9)
    for i, y in enumerate(range(FIRST + 10, LAST, 30)):
        for s, yy in ((-1, y), (1, y + 15)):
            while yy < y + 24 and (not free(s, yy - .4, yy + .4, .6) or JPO - 3 < yy < JPO + 13 or s < 0 and any(abs(yy - q['z']) < 5.5 for q in MAP['stops'])):
                yy += 1
            if yy < y + 24:
                prop('StreetLamp', s * 5.85, yy, 180 if s < 0 else 0)
    for q in MAP['signals']:
        two = bool(section(q['z'])['back'])
        prop('TrafficSignal', -5.8, q['z'] + .2, 0, signal=q['id'])
        prop('TrafficSignal', 5.85, q['z'] + .2, 0, signal=q['id'])
        if two:
            prop('TrafficSignal', 5.85, q['farZ'] - .2, 180, signal=q['id'])
        if q['cross']:
            prop('TrafficSignal', -8.6, q['z'] + 1.2, 90, signal=q['id'], cross=True)
    for z in [s['z'] - 13 for s in MAP['stops'] if s['kind'] == 'Halte'] + [c['z'] + 9 for c in MAP['crossings'] if c['half'] > 2]:
        for s in (-1, 1):
            y = z + rnd.uniform(-3, 3)
            if free(s, y - 2, y + 2, 1):
                prop('FoodCart', s * 7.1, y, 0 if s > 0 else 180)


if __name__ == '__main__':
    clear()
    if ROUTE == '03':
        motorcycles()
        kit()
        kapten_muslihat()
        places()
        extra = {1: [(2008, 2052), (F['minZ'], F['minZ']), (3440, 3472), (7270, 7292), (8549, 8579), (96, 158), (1167, 1177)], -1: [(7925, 7951), (8824, 8872), (1431, 1507)]}
    else:
        import places_07
        kit()
        PLACES.clear(), SPECIAL.clear()
        PLACES.update(places_07.PLACES), SPECIAL.update(places_07.SPECIAL)
        extra = places_07.places(sys.modules['__main__'])
    PLACES.update({id: None for id in SPECIAL})
    houses = list(bpy.context.scene.objects)
    for o in houses:
        soft(o, 30)
    export('Route_Places' + TAG, houses)
    clear()
    road = ground()
    furniture(road)
    taken = outlines()
    taken[1] += extra[1]
    taken[-1] += [(BENGKEL['minZ'], BENGKEL['maxZ']), *extra[-1], (F['minZ'], F['maxZ'])]
    for id in PLACES:
        q = next((q for q in MAP['buildings'] if q['id'] == id), None)
        if q:
            taken[-1 if q['maxX'] < 0 else 1].append((q['minZ'], q['maxZ']))
    verge(road, taken)
    lamps_and_carts(taken)
    wear(road)
    clutter(road, taken)
    export('Route_Ground' + TAG, road.objects() + skyline().objects())
    clear()
    if ROUTE == '03':
        B.lamp(), B.signal(), B.cart()
    out = ROOT / f'godot/data/props{TAG}.json'
    out.write_text(json.dumps(dict(props=props, floods=FLOODS), separators=(',', ':')).replace('},{', '},\n{'))
    from collections import Counter
    print(len(props), 'props', Counter(p['model'].split('_')[0] for p in props), len(FLOODS), 'lamps')
