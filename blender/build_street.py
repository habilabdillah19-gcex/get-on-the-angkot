"""Parts of the street: shops, Stasiun Bogor, footbridge, railway, Alun-alun Kota Bogor, a filling station, stops,
signs, lamps, traffic lights and carts. build_route.py puts them along the route.

The places along Jalan Kapten Muslihat are drawn in a frame of their own, kept in kapten_muslihat_scene.json:
x to the left and z against the route. build_route.py turns them round."""
import sys, os, random
sys.path.insert(0, os.path.dirname(__file__))
from common import *

MAP = json.loads((HERE / 'kapten_muslihat_scene.json').read_text())
STOP = {s['id']: s for s in MAP['stops']}
KERB, H1 = .16, 3.3
ROADS = {r['id']: r for r in MAP['roads']}
WEST, JUANDA = ROADS['kapten_muslihat']['minZ'], (ROADS['cross_street']['minZ'], ROADS['cross_street']['maxZ'])
MOUTHS = [r for r in MAP['roads'] if r['id'] in ('mayor_oking', 'dewi_sartika', 'paledang', 'polisi_1')]   # side streets
SQUARE = next(p for p in MAP['parks'] if p['id'] == 'alun_alun')
RAIL, JPO = MAP['rail'], MAP['footbridgeZ']


def open_side(side, y, margin=0):
    """True when the pavement on this side (-1 left, 1 right) is really there at y."""
    return not any((r['maxX'] < 0) == (side < 0) and r['minZ'] - margin < y < r['maxZ'] + margin for r in MOUTHS + MAP['forecourts']) and not RAIL['minZ'] - margin < y < RAIL['maxZ'] + margin
props = []


def prop(model, x, y, yaw=0, scale=1.0, **k):
    props.append(dict(model=model, x=round(x, 2), z=round(y, 2), yaw=round(yaw, 1), scale=round(scale, 2), **k))


def flat(m, x0, y0, x1, y1, z, mat):
    m.face([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], mat)


def floor(m, x0, y0, x1, y1, z, mat, step=10):
    nx, ny = max(1, round(abs(x1 - x0) / step)), max(1, round(abs(y1 - y0) / step))
    for i in range(nx):
        for j in range(ny):
            flat(m, x0 + (x1 - x0) * i / nx, y0 + (y1 - y0) * j / ny, x0 + (x1 - x0) * (i + 1) / nx, y0 + (y1 - y0) * (j + 1) / ny, z, mat)


# ---------------------------------------------------------------- ground
def ground():
    m = Mesh()
    for r in MAP['roads']:
        floor(m, r['minX'], r['minZ'], r['maxX'], r['maxZ'], 0, 'Asphalt')
    f = MAP['forecourts'][0]
    floor(m, f['minX'], f['minZ'], f['maxX'], f['maxZ'], .004, 'Concrete', 4)
    m.object('Road')
    m = Mesh()
    E = MAP['roadHalfWidth']
    paint, z = 'Road paint', .012
    # middle line: broken where passing is allowed, double elsewhere; lane dashes
    o = MAP['overtake']
    for q0, q1 in ((WEST, o['minZ']), (o['maxZ'], 148.6)):
        for d in (-.10, .10):
            floor(m, d - .05, q0, d + .05, q1, z, paint, 40)
    y = o['minZ']
    while y < o['maxZ']:
        flat(m, -.07, y, .07, y + 3, z, paint)
        y += 6
    for s in (-1, 1):
        y = WEST + 2
        while y < 138:
            flat(m, s * 2.7 - .06, y, s * 2.7 + .06, y + 3, z, paint)
            y += 7
        flat(m, s * 2.7 - .06, 138, s * 2.7 + .06, 148.6, z, paint)
    x = -138
    while x < 138:                                       # three lines for the four lanes of one-way Juanda
        if not -8 < x < 9:
            for yy in (158.55, 161, 163.45):
                flat(m, x, yy - .06, x + 3, yy + .06, z, paint)
        x += 7
    # stop lines and crossings
    flat(m, -5.2, 148.75, -.2, 149.15, z, paint)
    flat(m, -9.0, 156.2, -8.65, 165.8, z, paint)
    c = MAP['signals'][0]
    k = -5.1
    while k < 5:
        flat(m, k, c['crossingZ'] - 1.4, k + .48, c['crossingZ'] + 1.4, z, 'Zebra')
        k += .96
    # lane arrows
    def arrow(x, y, turn):
        flat(m, x - .07, y, x + .07, y + 1.6, z, paint)
        if turn:
            s = turn
            flat(m, min(x, x + s * .55), y + 1.5, max(x, x + s * .55), y + 1.64, z, paint)
            q = [(x + s * .55, y + 1.25, z), (x + s * .95, y + 1.57, z), (x + s * .55, y + 1.89, z)]
            m.face(q if s > 0 else q[::-1], paint)
        else:
            m.face([(x - .3, y + 1.6, z), (x + .3, y + 1.6, z), (x, y + 2.5, z)], paint)
    for y in (130, 142):
        arrow(-1.4, y, 1)
        arrow(-4.0, y, 1)
    for x in (-60, -30, 30):                             # Juanda runs one way, to the right
        for yy in (157.35, 159.7, 162.3, 164.65):
            m.face([(x + 1.6, yy + .3, z), (x + 1.6, yy - .3, z), (x + 2.5, yy, z)], paint)
            flat(m, x, yy - .07, x + 1.6, yy + .07, z, paint)
    # stop boxes: the same rectangles the rules use
    for id, mat in (('A', 'Zone green'), ('B', 'Zone green'), ('BENGKEL', 'Zone cyan'), ('LARANGAN', 'Zone red'), ('END', 'Zone green'), ('C', 'Zone cyan')):
        s = STOP[id]
        x0, x1, y0, y1 = s['x'] - s['halfX'], s['x'] + s['halfX'], s['z'] - s['halfZ'], s['z'] + s['halfZ']
        if x0 < -E - .001 and id != 'C':
            x0 = -E + .02
        w = .12
        for q in ((x0, y0, x1, y0 + w), (x0, y1 - w, x1, y1), (x0, y0, x0 + w, y1), (x1 - w, y0, x1, y1)):
            flat(m, *q, z + .002, mat)
        if id == 'LARANGAN':
            n = 14
            for i in range(n):
                a, b = y0 + (y1 - y0) * i / n, y0 + (y1 - y0) * (i + 1) / n
                p, q = (x0, x1) if i % 2 else (x1, x0)
                m.face([(p - .07, a, z + .003), (p + .07, a, z + .003), (q + .07, b, z + .003), (q - .07, b, z + .003)], mat)
    m.object('Markings')
    # pavements with painted kerbs
    m = Mesh()
    f0, f1 = f['minZ'], f['maxZ']
    for w in MAP['sidewalks']:
        x0, y0, x1, y1 = w['minX'], w['minZ'], w['maxX'], w['maxZ']
        floor(m, x0, y0, x1, y1, KERB, 'Pavers', 6)
        if x1 - x0 < 5:
            mid = (x0 + x1) / 2 + (.55 if x0 < 0 else -.55)
            flat(m, mid - .15, y0, mid + .15, y1, KERB + .004, 'Zone yellow' if 'Zone yellow' in SPECS else 'Road paint')
            for yy, fl in ((y0, 0), (y1, 1)):
                q = [(x0, yy, 0), (x1, yy, 0), (x1, yy, KERB), (x0, yy, KERB)]
                m.face(q if not fl else q[::-1], 'Concrete')

    def kerb(ax, at, a, b, s):
        """Row of blocks along an edge; s points to the road."""
        n = max(1, round((b - a) / 1.0))
        for i in range(n):
            p, q = a + (b - a) * i / n, a + (b - a) * (i + 1) / n
            mat = 'Kerb black' if i % 2 else 'Kerb white'
            if ax == 'y':
                pts = [(at - s * .17, KERB + .005), (at - s * .02, KERB + .005), (at, KERB - .02), (at, 0)]
                rows = [[(x, y, z) for x, z in pts] for y in (p, q)]
                m.grid(rows, mat, smooth=False, flip=s > 0)
            else:
                pts = [(at - s * .17, KERB + .005), (at - s * .02, KERB + .005), (at, KERB - .02), (at, 0)]
                rows = [[(x, y, z) for y, z in pts] for x in (p, q)]
                m.grid(rows, mat, smooth=False, flip=s < 0)
    for w in MAP['sidewalks']:
        if w['maxX'] - w['minX'] < 5:
            kerb('y', -E if w['maxX'] < 0 else E, w['minZ'], w['maxZ'], 1 if w['maxX'] < 0 else -1)
    j = ROADS['juanda_south']['minX']
    kerb('x', 156, -150, -E, 1)
    kerb('x', 156, E, 150, 1)
    kerb('x', 166, -j, j, -1)
    v0, v1 = STOP['C']['z'] - 4, STOP['C']['z'] + 4
    floor(m, -E - .6, v0, -E, v1, KERB, 'Grass', 4)
    kerb('y', -E, v0, v1, 1)
    kerb('y', -E - .6, v0, v1, -1)
    for y in range(int(WEST) + 6, 150, 12):             # drain grates
        for s in (-1, 1):
            if not open_side(s, y, 1):
                continue
            flat(m, s * (E - .2) - .2, y, s * (E - .2) + .2, y + .6, .014, 'Dark steel')
    m.object('Pavement')
    # soil and grass around the block, so the horizon is never empty
    m = Mesh()
    for q in ((-170, -480, -7.95, 153.45), (7.95, -480, 170, 153.45), (-140, 169, 140, 260), (-170, 166, -150, 260), (150, 166, 170, 260), (-7.95, -480, 7.95, -440)):
        floor(m, *q, -.02 if q[1] < 160 else .0, 'Grass', 30)
    m.object('Land')


# ---------------------------------------------------------------- shops
WALLS = ['Wall cream', 'Wall white', 'Wall mint', 'Wall blue', 'Wall yellow', 'Wall worn', 'Wall terracotta', 'Wall mossy']
TRADES = ['kopi', 'sembako', 'fotokopi', 'sotomie', 'apotek', 'cukur', 'pulsa', 'kain', 'laundry', 'elektronik', 'roti', 'sepatu']


def awning(m, x0, x1, z, depth, mat, scallop=True):
    n = max(4, round((x1 - x0) / .35))
    rows = [[(x0 + (x1 - x0) * i / n, -.02 - depth * t, z - .55 * t + .05 * math.sin(t * 3.1)) for i in range(n + 1)] for t in (0, .33, .66, 1)]
    if scallop:
        rows.append([(x0 + (x1 - x0) * i / n, -.03 - depth, z - .55 - (.20 if i % 2 else .12)) for i in range(n + 1)])
    stripe = lambda i, j: mat if (j // 2) % 2 == 0 or not scallop else 'Cloth White'
    m.grid(rows, stripe, smooth=False)
    m.grid([[(x, y, z - .012) for x, y, z in r] for r in rows], stripe, smooth=False, flip=True)
    for x in (x0 + .05, x1 - .05):
        m.tube([(x, 0, z - .75), (x, -depth, z - .55)], .014, 'Steel', 6)


def win(m, x, z, w, h, r, lit, style):
    """Window with reveal, frame, sill. Wall plane is y = 0, road side is -y."""
    y = .10
    glass = 'Window lit' if lit == 1 else 'Window cool' if lit == 2 else 'Window dark'
    fr = 'Frame white' if style % 2 else 'Frame'
    m.box((x, -.005, z + h / 2), (w + .16, .05, h + .16), fr)
    m.box((x, -.034, z + h / 2), (w, .012, h), glass)
    n = 2 if w < 1.4 else 3
    for i in range(1, n):
        m.box((x - w / 2 + w * i / n, -.045, z + h / 2), (.045, .02, h), fr)
    m.box((x, -.045, z + h * .72), (w, .02, .04), fr)
    m.box((x, -.08, z - .10), (w + .3, .16, .07), 'Trim stone')
    if style % 3 == 0:
        m.box((x, -.16, z + h + .16), (w + .35, .34, .05), 'Trim stone')
    if style % 4 == 1:                                   # iron bars
        for i in range(7):
            m.box((x - w / 2 + w * i / 6, -.10, z + h / 2), (.014, .014, h), 'Dark steel')
        for k in (.1, .5, .9):
            m.box((x, -.10, z + h * k), (w, .014, .016), 'Dark steel')


def ac(m, x, z):
    m.box((x, -.24, z), (.80, .30, .54), 'Frame white')
    m.lathe((x - .12, -.392, z), (0, -1, 0), [(0, .21), (.006, .20), (.006, .03)], 'Dark steel', 18)
    m.tube([(x + .3, -.1, z - .2), (x + .5, -.05, z - .5), (x + .5, -.05, z - 1.6)], .02, 'Frame white', 6)


DECALS = ['manhole', 'cracks', 'patch', 'oil', 'tyres', 'litter', 'stain', 'posters']


def decal(m, name, pts):
    """pts: bottom left, bottom right, top right, top left as seen by the reader. Lies a little above its surface."""
    i = DECALS.index(name)
    u, v = i % 4 / 4, 1 - (i // 4 + 1) / 2
    m.face(pts, 'Road detail', [(u + .002, v + .004), (u + .248, v + .004), (u + .248, v + .496), (u + .002, v + .496)])


def sides(m, w, depth, H, floors, rnd):
    """The walls beside a building, which show wherever the neighbour is lower: rain marks, vents, pipes, air conditioners."""
    for s in (-1, 1):
        x = -.012 if s < 0 else w + .012
        at = lambda y, z, out=0.0: (x + s * out, y, z)
        def quad(name, y0, y1, z0, z1):
            a, b = (y1, y0) if s < 0 else (y0, y1)
            decal(m, name, [at(a, z0), at(b, z0), at(b, z1), at(a, z1)])
        y = .1
        while y < depth - 1.5:
            k = rnd.uniform(1.8, 3.2)
            quad('stain', y, min(depth - .1, y + k), H - rnd.uniform(1.8, min(4.5, H - .4)), H)
            y += k * rnd.uniform(.8, 1.3)
        y = rnd.uniform(.5, 1.1)
        m.tube([at(y, H - .2, .07), at(y, .2, .07)], .05, rnd.choice(['Frame white', 'Dark steel']), 6)
        for f in range(floors):
            z = H1 + 1.3 + 3 * f
            for y in ((2.4, 5.2) if rnd.random() < .6 else (3.6,)):
                if y > depth - 1:
                    continue
                m.box(at(y, z + .4, .02), (.10, 1.0, 1.0), 'Frame white')
                q = [at(y - .42, z - .02, .08), at(y + .42, z - .02, .08), at(y + .42, z + .82, .08), at(y - .42, z + .82, .08)]
                m.face(q if s > 0 else q[::-1], rnd.choice(['Window dark', 'Window dark', 'Window lit']))
                m.box(at(y, z + 1.0, .20), (.44, 1.2, .07), 'Concrete')
                quad('stain', y - .5, y + .5, z - 1.5, z - .1)
                if rnd.random() < .5:
                    m.box(at(y + 1.1, z + .1, .20), (.30, .80, .54), 'Frame white')
                    m.lathe(at(y + 1.0, z + .1, .352), (s, 0, 0), [(0, .21), (.006, .20), (.006, .03)], 'Dark steel', 14)


def shop(w, depth, rnd, trade, floors, wall, open_front):
    """Local frame: facade on y = 0 looking to -y, x from 0 to w."""
    m = Mesh()
    H = H1 + .25 + floors * 3.0
    P = .22                                               # pier width
    # side and back walls, upper facade
    m.face([(0, depth, 0), (0, 0, 0), (0, 0, H), (0, depth, H)], wall)
    m.face([(w, 0, 0), (w, depth, 0), (w, depth, H), (w, 0, H)], wall)
    m.face([(w, depth, 0), (0, depth, 0), (0, depth, H), (w, depth, H)], 'Wall mossy')
    m.face([(0, 0, H1), (w, 0, H1), (w, 0, H), (0, 0, H)], wall)
    for x in (0, w - P):
        m.box((x + P / 2, .05, H1 / 2), (P, .24, H1), wall)
    # ground floor
    n = 2 if w > 5 else 1
    bay = (w - 2 * P) / n
    for i in range(n):
        a = P + bay * i
        b = a + bay
        if i:
            m.box((a, .05, H1 / 2), (.14, .2, H1), wall)
            a += .07
        if i < n - 1:
            b -= .07
        if open_front and (i == 0 or rnd.random() < .6):
            d, t = 2.2, H1 - .45
            m.face([(a, d, 0), (b, d, 0), (b, d, t), (a, d, t)], 'Shop shelf', [(0, 0), ((b - a) / 3.4, 0), ((b - a) / 3.4, 1), (0, 1)])
            m.face([(a, 0, 0), (a, d, 0), (a, d, t), (a, 0, t)][::-1], 'Wall white')
            m.face([(b, 0, 0), (b, d, 0), (b, d, t), (b, 0, t)], 'Wall white')
            m.face([(a, 0, t), (a, d, t), (b, d, t), (b, 0, t)], 'Wall white')
            m.face([(a, 0, .16), (b, 0, .16), (b, d, .16), (a, d, .16)], 'Plaza')
            m.box(((a + b) / 2, d * .5, t - .04), (bay * .6, .10, .05), 'Neon white')
            m.box(((a + b) / 2, .02, t + .22), (b - a, .10, .46), 'Shutter')
            # counter with goods
            m.box((a + bay * .32, .55, .62), (bay * .5, .5, .92), 'Wood')
            for k in range(9):
                m.box((a + bay * (.10 + .05 * k), .50 + rnd.uniform(-.12, .12), 1.16 + rnd.uniform(0, .04)), (.11, .13, rnd.uniform(.10, .28)), rnd.choice(['Pump red', 'Awning blue', 'Paint Taxi', 'Cloth Orange', 'Cloth White', 'Awning green']))
            if rnd.random() < .5:
                for k in range(3):
                    m.box((b - .35, .25, .30 + .27 * k), (.42, .32, .25), rnd.choice(['Wood', 'Paint Taxi', 'Pump red']))
        else:
            mat = rnd.choice(['Shutter', 'Shutter green', 'Shutter worn'])
            m.face([(a, .06, .02), (b, .06, .02), (b, .06, H1 - .25), (a, .06, H1 - .25)], mat)
            m.box(((a + b) / 2, .05, H1 - .14), (b - a, .22, .26), 'Dark steel')
            m.box(((a + b) / 2, .03, .06), (b - a, .06, .08), 'Dark steel')
    m.box((w / 2, .3, .08), (w, .7, .16), 'Concrete')
    # sign board
    h = .82
    sw = min(w - .5, h * 5)
    x0 = (w - sw) / 2
    z0 = H1 - .02
    m.box((w / 2, -.09, z0 + h / 2), (sw + .1, .14, h + .1), 'Dark steel')
    m.sign([(x0, -.166, z0), (x0 + sw, -.166, z0), (x0 + sw, -.166, z0 + h), (x0, -.166, z0 + h)], trade)
    for k in (.2, .5, .8):
        m.tube([(x0 + sw * k, -.1, z0 + h + .05), (x0 + sw * k, -.40, z0 + h + .16), (x0 + sw * k, -.50, z0 + h + .06)], .012, 'Dark steel', 6)
        m.ellipsoid((x0 + sw * k, -.50, z0 + h + .03), (.05, .05, .035), 'Lamp lens', 8, 5)
    awning(m, .15, w - .15, H1 - .06, rnd.uniform(1.0, 1.35), rnd.choice(['Awning red', 'Awning blue', 'Awning green'])) if rnd.random() < .72 else None
    # small vertical blade sign
    # upper floors
    for f in range(floors):
        z = H1 + 1.15 + f * 3.0
        style = rnd.randrange(12)
        k = 3 if w > 6 and rnd.random() < .6 else 2
        balcony = rnd.random() < .35
        for i in range(k):
            x = w * (i + .5) / k
            lit = rnd.choices([0, 1, 2], [5, 4, 1])[0]
            win(m, x, z + (0 if f else .12), min(1.5, w / k - .8), 1.35, 0, lit, style)
        m.box((w / 2, -.06, H1 + .25 + (f + 1) * 3.0 - .12), (w, .16, .16), 'Trim stone')
        if balcony and f:
            m.box((w / 2, -.45, z - .35), (w - .3, .9, .12), 'Concrete')
            for i in range(int(w / .16)):
                m.box((.2 + .16 * i, -.86, z + .12), (.018, .018, .82), 'Dark steel')
            m.box((w / 2, -.86, z + .54), (w - .3, .05, .05), 'Dark steel')
        if rnd.random() < .55:
            ac(m, w * rnd.choice([.5, .95 if k == 2 else .66]) - .2, z - .25)
    # roof
    if rnd.random() < .5:
        r, e = 1.5, .45
        A, B = [(-.1, -e, H - .05), (w + .1, -e, H - .05)], [(-.1, depth / 2, H + r), (w + .1, depth / 2, H + r)]
        C = [(-.1, depth + e, H - .05), (w + .1, depth + e, H - .05)]
        mat = rnd.choice(['Roof tile', 'Roof tile old'])
        m.face([A[0], A[1], B[1], B[0]], mat)
        m.face([B[0], B[1], C[1], C[0]], mat)
        m.face([A[1], A[0], B[0], B[1]], 'Frame')
        for x, s in ((-.0, 1), (w, -1)):
            q = [(x, 0, H), (x, depth, H), (x, depth / 2, H + r - .1)]
            m.face(q[::-1] if s > 0 else q, wall)
        m.tube([B[0], B[1]], .09, mat, 8)
        m.box((w / 2, -e, H - .10), (w + .2, .04, .18), 'Frame')
    else:
        m.face([(0, 0, H), (w, 0, H), (w, depth, H), (0, depth, H)], 'Concrete')
        for q in ((w / 2, .08, w, .16), (w / 2, depth - .08, w, .16)):
            m.box((q[0], q[1], H + .4), (q[2], q[3], .8), wall)
        for x in (.08, w - .08):
            m.box((x, depth / 2, H + .4), (.16, depth, .8), wall)
        m.box((w / 2, .06, H + .83), (w + .06, .28, .08), 'Trim stone')
        if rnd.random() < .7:                             # water tank on a stand
            x, y = w * rnd.uniform(.3, .7), depth * .5
            for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                m.box((x + a * .45, y + b * .45, H + .7), (.07, .07, 1.4), 'Dark steel')
            m.lathe((x, y, H + 1.4), (0, 0, 1), [(0, 0), (0, .55), (.35, .56), (.38, .54), (.75, .56), (1.0, .52), (1.12, .22), (1.18, .20), (1.18, 0)], rnd.choice(['Cloth Orange', 'Awning blue']), 20)
        m.tube([(w * .15, depth * .4, H), (w * .15, depth * .4, H + 3.0)], .02, 'Steel', 6)
        for k in range(4):
            m.box((w * .15, depth * .4, H + 2.2 + .22 * k), (.7 - .12 * k, .012, .012), 'Steel')
    m.tube([(w - .12, -.05, H - .2), (w - .12, -.05, .2)], .045, rnd.choice(['Frame white', 'Dark steel']), 8)
    sides(m, w, depth, H, floors, random.Random(int(w * 100) + depth))       # its own dice: the fronts stay as they are
    for k in range(2):                                    # rain marks under the ledge of the front
        x = w * (.05 + .5 * k)
        decal(m, 'stain', [(x, -.012, H1 + .9), (x + w * .42, -.012, H1 + .9), (x + w * .42, -.012, H - .3), (x, -.012, H - .3)]) if floors else None
    return m


def workshop(w, depth, rnd):
    m = shop(w, depth, rnd, 'bengkel', 1, 'Wall worn', False)
    # replaced ground floor: one wide lit opening with tools, tyres and a bench
    q = Mesh()
    a, b, d, t = .3, w - .3, 2.6, H1 - .3
    q.box((w / 2, d + .03, t / 2), (b - a, .06, t), 'Wall yellow')
    for x in (a, b):
        q.box((x, d / 2, t / 2), (.06, d, t), 'Wall white')
    q.box((w / 2, d / 2, t), (b - a, d, .05), 'Wall white')
    q.box((w / 2, d / 2, .17), (b - a, d, .03), 'Concrete')
    q.box((w / 2, 1.2, t - .08), (3.2, .12, .06), 'Neon white')
    q.box((w * .30, d - .04, 1.7), (2.2, .05, 1.1), 'Wood')
    for i in range(14):
        x = w * .30 - 1 + .15 * i
        q.box((x, d - .09, 1.70 + rnd.uniform(-.2, .2)), (.035, .03, rnd.uniform(.25, .55)), rnd.choice(['Steel', 'Pump red', 'Chrome']))
    q.box((w * .30, d - .45, .95), (2.4, .7, .07), 'Wood')
    for x in (-1.1, 1.1):
        q.box((w * .30 + x, d - .45, .55), (.07, .6, .8), 'Dark steel')
    q.box((w * .30 + .5, d - .45, 1.12), (.42, .3, .28), 'Pump red')
    for x, n in ((b - .5, 5), (b - 1.2, 3)):
        for k in range(n):
            q.lathe((x, 1.6, .20 + .19 * k), (0, 0, 1), [(0, .17), (0, .30), (.05, .33), (.13, .33), (.18, .30), (.18, .17)], 'Rubber', 20)
    # drop the shutters of the plain shop
    keep = [i for i, f in enumerate(m.f) if not (m.mats[m.m[i]].startswith('Shutter') and all(m.v[v][2] < H1 for v in f)) and not (m.mats[m.m[i]] == 'Dark steel' and all(m.v[v][2] < .11 for v in f))
            and not (all(.0 < m.v[v][2] <= H1 + .01 for v in f) and all(abs(m.v[v][0] - w / 2) < .1 for v in f))]
    off, uvs = 0, []
    for f in m.f:
        uvs.append(m.uv[off:off + len(f)])
        off += len(f)
    n = Mesh()
    n.v, n.mats = m.v, m.mats
    n.f, n.m, n.smooth, n.uv = [m.f[i] for i in keep], [m.m[i] for i in keep], [m.smooth[i] for i in keep], [u for i in keep for u in uvs[i]]
    n.add(q, Matrix.Identity(4))
    return n


def shops():
    rnd = random.Random(3)
    chunks = {}
    order = TRADES * 12
    k = 0

    def place(key, m, M):
        chunks.setdefault(key, Mesh()).add(m, M)
    face = lambda x, y, deg: Matrix.Translation((x, y, 0)) @ Matrix.Rotation(math.radians(deg), 4, 'Z')
    for b in MAP['buildings']:
        if not b['id'].startswith('shop_'):
            continue
        west = b['maxX'] < 0
        w, d = b['maxZ'] - b['minZ'], b['maxX'] - b['minX']
        mid = (b['minZ'] + b['maxZ']) / 2
        floors = rnd.choice([1, 1, 2, 2, 1, 3])
        near = abs(mid - STOP['BENGKEL']['z']) < 3.6 and west
        m = workshop(w, d, rnd) if near else shop(w, d, rnd, order[k], floors, WALLS[(k * 5 + 1) % len(WALLS)], rnd.random() < .70)
        k += 1
        # local -y looks at the road: east for the west side
        place(('W' if west else 'E') + str(int((mid + 448) // 56)), m, face(b['maxX'], b['minZ'], 90) if west else face(b['minX'], b['maxZ'], -90))
    # rows along Juanda, only seen from the junction and after the turn; the palace side opposite is a hedge
    x = -18
    while x > -88:
        place('SW', shop(7, 7, rnd, order[k % 60], rnd.choice([1, 2]), rnd.choice(WALLS), rnd.random() < .6), face(x, 153.2, 180))
        k += 1
        x -= 7.1
    x = 139
    while x > 24:
        place('SE' + str(int(x // 60)), shop(7, 7, rnd, order[k % 60], rnd.choice([1, 2]), rnd.choice(WALLS), True), face(x, 153.2, 180))
        k += 1
        x -= 7.1
    for key, m in chunks.items():
        m.object('Shops_' + key)
    # plain blocks with a few lit windows: houses in the side streets, the far west end and the skyline
    m = Mesh()

    def block(x0, y0, x1, y1, h, share=.75, step=2.4):
        mat = rnd.choice(WALLS)
        x, y, w, d = (x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0
        m.box((x, y, h / 2), (w, d, h), mat)
        m.box((x, y, h + .15), (w + .3, d + .3, .3), 'Concrete')
        for f in range(int(h // 3.2)):
            z = 1.8 + 3.2 * f
            for axis, n in ((0, int(w // step)), (1, int(d // step))):
                for c in range(n):
                    for s in (-1, 1):
                        if rnd.random() > share:
                            continue
                        g = rnd.choices(['Window dark', 'Window lit', 'Window cool'], [6, 3, 1])[0]
                        t = -(w, d)[axis] / 2 + step / 2 + step * c
                        m.box((x + t, y + s * (d / 2 + .01), z) if axis == 0 else (x + s * (w / 2 + .01), y + t, z), (1.2, .04, 1.3) if axis == 0 else (.04, 1.2, 1.3), g)
    for b in MAP['buildings']:
        if b['id'].startswith(('far_', 'side_')):
            block(b['minX'], b['minZ'], b['maxX'], b['maxZ'], rnd.choice([3.6, 6.8, 6.8, 10]))
    for i in range(64):
        side = i % 4
        w, d, h = rnd.uniform(9, 18), rnd.uniform(8, 14), rnd.uniform(6, 17)
        x, y = ((rnd.uniform(-72, -56), rnd.uniform(-420, 140)), (rnd.uniform(52, 78), rnd.uniform(-420, 140)), (rnd.uniform(52, 78), rnd.uniform(-420, 140)), (rnd.choice([-1, 1]) * rnd.uniform(172, 190), rnd.uniform(140, 200)))[side]
        q = (x - w / 2, y - d / 2, x + w / 2, y + d / 2)
        free = [*MOUTHS, RAIL, MAP['forecourts'][0], *MAP['parks'], *[b for b in MAP['buildings'] if not b['id'].startswith('shop_')]]
        if not any(q[0] < r['maxX'] + 1 and q[2] > r['minX'] - 1 and q[1] < r['maxZ'] + 1 and q[3] > r['minZ'] - 1 for r in free):
            block(*q, h)
    m.object('Skyline')


# ---------------------------------------------------------------- side streets, railway, palace hedge
def side_streets():
    m = Mesh()
    for r in MOUTHS:                                     # bollards: the game keeps to Kapten Muslihat
        x = -5.7 if r['maxX'] < 0 else 5.7
        n = int((r['maxZ'] - r['minZ']) / 1.3)
        for i in range(1, n):
            y = r['minZ'] + (r['maxZ'] - r['minZ']) * i / n
            m.lathe((x, y, 0), (0, 0, 1), [(0, .10), (.62, .09), (.66, .05), (.66, 0)], 'Paint Yellow', 12)
            m.lathe((x, y, .36), (0, 0, 1), [(0, .098), (.14, .096)], 'Kerb white', 12)
    # rails in the road, planks, raised booms and the warning cross
    y0, y1 = RAIL['minZ'], RAIL['maxZ']
    c = (y0 + y1) / 2
    for a, b in ((RAIL['minX'], -8), (8, RAIL['maxX'])):
        floor(m, a, y0 - .6, b, y1 + .6, .02, 'Concrete', 6)
        for i in range(int((b - a) / .7)):
            m.box((a + .7 * i, c, .07), (.24, 2.5, .10), 'Wood')
    floor(m, -8, y0 + .25, 8, y1 - .25, .012, 'Concrete', 3)
    for d in (-.535, .535):
        m.box((0, c + d, .012 if False else .02), (120, .07, .03), 'Steel')
        for a, b in ((RAIL['minX'], -8), (8, RAIL['maxX'])):
            m.box(((a + b) / 2, c + d, .14), (b - a, .07, .13), 'Steel')
        for e in (-.10, .10):
            m.box((0, c + d + e, .014), (16, .05, .012), 'Dark steel')
    for s, y in ((-1, y0 - 1.5), (1, y1 + 1.5)):
        x = s * 6.0
        m.lathe((x, y, KERB), (0, 0, 1), [(0, .12), (3.4, .08), (3.4, 0)], 'Kerb white', 12)
        m.box((x, y, KERB + 1.0), (.42, .5, .9), 'Paint Yellow')
        for i in range(8):                               # boom, up
            a = math.radians(82)
            m.box((x - s * .35 * 0 + -s * math.cos(a) * (.4 + .62 * i), y - s * .28, 1.3 + math.sin(a) * (.4 + .62 * i)), (.10, .06, .62), 'Pump red' if i % 2 else 'Kerb white', Matrix.Rotation(-s * (math.pi / 2 - a), 3, 'Y'))
        for k in (-1, 1):
            m.box((x, y - s * -.10, 3.2), (1.25, .03, .17), 'Pump red', Matrix.Rotation(k * .7, 3, 'Y'))
            m.lathe((x + k * .26, y + s * .06, 2.5), (0, s, 0), [(0, .13), (.05, .13), (.06, 0)], 'Black plastic', 16)
            m.lathe((x + k * .26, y + s * .13, 2.5), (0, s, 0), [(0, .09), (.02, 0)], 'Signal off', 16)
    m.object('Side_Streets')
    # opposite the junction: fence and hedge of the palace garden
    h = next(b for b in MAP['buildings'] if b['id'] == 'hedge_istana')
    m = Mesh()
    n = int((h['maxX'] - h['minX']) / 2.4)
    for i in range(n):
        x = h['minX'] + (h['maxX'] - h['minX']) * (i + .5) / n
        m.ellipsoid((x, (h['minZ'] + h['maxZ']) / 2, 1.9), (1.45, .85, 1.95), 'Hedge', 10, 7)
        if i % 2 == 0:
            m.box((x, h['minZ'] - 1.3, 1.25), (.5, .5, 2.5), 'Wall white')
            m.box((x, h['minZ'] - 1.3, 2.58), (.66, .66, .16), 'Trim stone')
            m.ellipsoid((x, h['minZ'] - 1.3, 2.86), (.20, .20, .20), 'Lamp lens', 12, 8)
    m.box(((h['minX'] + h['maxX']) / 2, (h['minZ'] + h['maxZ']) / 2, 1.5), (h['maxX'] - h['minX'], .5, 3.0), 'Hedge')
    m.box(((h['minX'] + h['maxX']) / 2, h['minZ'] - 1.3, .30), (h['maxX'] - h['minX'], .30, .60), 'Wall white')
    for z in (.9, 2.1):
        m.box(((h['minX'] + h['maxX']) / 2, h['minZ'] - 1.3, z), (h['maxX'] - h['minX'], .04, .05), 'Dark steel')
    for i in range(int((h['maxX'] - h['minX']) / .3)):
        m.box((h['minX'] + .3 * i, h['minZ'] - 1.3, 1.4), (.025, .025, 1.7), 'Dark steel')
    m.object('Palace_Hedge')


# ---------------------------------------------------------------- station
def arch_window(m, x, y, z, w, h, lit, door=False):
    """Tall arched opening on a wall looking to -y."""
    n = 14
    def outline(k):
        r = w / 2 * k
        return [(x - r, y, z)] + [(x - r * math.cos(math.pi * i / n), y, z + h - w / 2 + r * math.sin(math.pi * i / n)) for i in range(n + 1)] + [(x + r, y, z)]
    out, inn = outline(1.22), outline(1.0)
    f = lambda L, d: [(a, b - d, c) for a, b, c in L]
    m.grid([f(out, 0), f(out, .10), f(inn, .10), f(inn, -.0)], 'Trim stone', smooth=False, flip=True)
    m.face(f(inn, .012)[::-1], 'Wood' if door else lit)
    if door:
        m.face([(a, y - .02, max(c, z + h - w / 2 + .05)) for a, b, c in inn][::-1], lit)
        for i in range(5):
            m.box((x - w / 2 + w * i / 4, y - .03, z + (h - w / 2) / 2), (.05, .03, h - w / 2), 'Frame')
    for i in (1, 2):
        m.box((x - w / 2 + w * i / 3, y - .03, z + h * .48), (.045, .03, h * .96), 'Frame white')
    for k in (.33, .66):
        m.box((x, y - .03, z + h * k), (w, .03, .045), 'Frame white')
    if not door:
        m.box((x, y - .12, z - .08), (w * 1.4, .26, .12), 'Trim stone')


def hip(m, x0, x1, y0, y1, z, h, mat, e=.7, ridge=None):
    x0, x1, y0, y1 = x0 - e, x1 + e, y0 - e, y1 + e
    r = (y1 - y0) / 2 if ridge is None else ridge
    cy = (y0 + y1) / 2
    A, B, C, D = (x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)
    E, F_ = (x0 + r, cy, z + h), (x1 - r, cy, z + h)
    for q in ((A, B, F_, E), (C, D, E, F_), (B, C, F_), (D, A, E)):
        m.face(q, mat, slope_uv(q, mat))
    m.face([D, C, B, A], 'Frame white')
    for a, b in ((A, E), (B, F_), (C, F_), (D, E), (E, F_)):
        m.tube([a, b], .10, mat, 8)
    for p, q in ((A, B), (B, C), (C, D), (D, A)):
        a, b = Vector(p), Vector(q)
        m.tube([a, b], .07, 'Frame white', 6)


def slope_uv(q, mat):
    """Tiles run down the slope."""
    p = [Vector(v) for v in q]
    u = (p[1] - p[0]).normalized()
    n = (p[1] - p[0]).cross(p[2] - p[0]).normalized()
    v = n.cross(u)
    k = tile(mat)
    return [((a - p[0]).dot(u) / k, (a - p[0]).dot(v) / k) for a in p]


def station():
    b = next(q for q in MAP['buildings'] if q['id'] == 'stasiun')
    # drawn looking to -y, then turned so that it faces the road
    x0, x1, y0, y1 = -(b['maxZ'] - b['minZ']) / 2, (b['maxZ'] - b['minZ']) / 2, 0, b['maxX'] - b['minX']
    turn = Matrix.Translation((b['maxX'], (b['minZ'] + b['maxZ']) / 2, 0)) @ Matrix.Rotation(math.pi / 2, 4, 'Z')
    c = 0
    m = Mesh()
    W2, HW, HC = 4.7, 5.2, 8.6
    yc = y0 + .1
    wall = 'Wall cream'

    def block(a, b_, ya, h):
        for q in (((a, ya), (b_, ya)), ((b_, ya), (b_, y1)), ((b_, y1), (a, y1)), ((a, y1), (a, ya))):
            (p, r), (s, t) = q
            m.face([(p, r, 0), (s, t, 0), (s, t, h), (p, r, h)], wall)
        m.box(((a + b_) / 2, ya - .04, .45), (b_ - a + .1, .14, .9), 'Trim stone')
        for z, d in ((h - .18, .30), (h - .42, .18), (h - .95, .08)):
            m.box(((a + b_) / 2, (ya + y1) / 2, z), (b_ - a + 2 * d, y1 - ya + 2 * d, .12 if z > h - .5 else .08), 'Trim stone')
        for x in (a, b_):                                  # quoins
            for k in range(int((h - 1.4) / .5)):
                m.box((x, ya, 1.1 + .5 * k), (.62 if k % 2 else .42, .12, .40), 'Trim stone')
    block(x0, c - W2, yc + .9, HW)
    block(c + W2, x1, yc + .9, HW)
    block(c - W2, c + W2, yc, HC)
    hip(m, x0, c - W2 + .6, yc + .9, y1, HW, 2.3, 'Roof tile old')
    hip(m, c + W2 - .6, x1, yc + .9, y1, HW, 2.3, 'Roof tile old')
    hip(m, c - W2, c + W2, yc, y1, HC, 3.0, 'Roof tile old', ridge=4.2)
    for s in (-1, 1):
        for i in range(7):
            arch_window(m, c + s * (W2 + 1.7 + 2.45 * i), yc + .9, 1.35, 1.25, 2.9, 'Window lit')
    for i in (-1, 0, 1):
        arch_window(m, c + i * 2.7, yc, .20, 1.75, 3.5, 'Window lit', door=True)
        arch_window(m, c + i * 2.7, yc, 5.55 if i else 5.2, 1.0, 1.9 if i else 0.02 + 1.9, 'Window lit') if i else None
    # clock under a small pediment
    m.lathe((c, yc - .02, 6.75), (0, -1, 0), [(0, .92), (.10, .92), (.14, .84), (.10, .78)], 'Trim stone', 40)
    m.lathe((c, yc - .02, 6.75), (0, -1, 0), [(.10, .79), (.105, 0)], 'Clock face', 40)
    for k in range(12):
        a = math.pi / 6 * k
        m.box((c + .66 * math.sin(a), yc - .135, 6.75 + .66 * math.cos(a)), (.05, .02, .13), 'Black plastic', Matrix.Rotation(a, 3, 'Y'))
    for a, L, w in ((math.radians(172), .40, .07), (math.radians(-60 + 0), .58, .045)):
        m.box((c + L / 2 * math.sin(a), yc - .15, 6.75 + L / 2 * math.cos(a)), (w, .02, L), 'Black plastic', Matrix.Rotation(a, 3, 'Y'))
    # canopy with the name
    m.box((c, yc - 1.0, 4.15), (2 * W2 + .6, 2.1, .16), 'Concrete')
    m.box((c, yc - 2.0, 4.15), (2 * W2 + .7, .12, .34), 'Trim stone')
    for i in range(6):
        m.box((c - 4 + 1.6 * i, yc - 1.0, 4.06), (.9, .12, .04), 'Neon white')
    for s in (-1, 1):
        for x in (W2 - .1, 1.45):
            m.lathe((c + s * x, yc - 1.85, 0), (0, 0, 1), [(0, .20), (.35, .20), (.38, .13), (3.75, .11), (3.85, .19), (4.07, .19)], 'Trim stone', 16)
    sw, h = 6.3, .9
    m.box((c, yc - 1.96, 4.86), (sw + .16, .12, h + .16), 'Dark steel')
    m.sign([(c - sw / 2, yc - 2.03, 4.41), (c + sw / 2, yc - 2.03, 4.41), (c + sw / 2, yc - 2.03, 5.31), (c - sw / 2, yc - 2.03, 5.31)], 'stasiun')
    for s in (-1, 1):
        m.tube([(c + s * 2.6, yc - 1.95, 5.3), (c + s * 2.6, yc - .05, 6.0)], .02, 'Dark steel', 6)
        # wall lanterns
        for x in (1.35, 4.2):
            p = (c + s * x, yc - .22, 3.3)
            m.box((p[0], yc - .1, 3.5), (.04, .2, .04), 'Dark steel')
            m.box(p, (.16, .16, .26), 'Lamp lens')
            m.box((p[0], p[1], 3.46), (.22, .22, .05), 'Dark steel')
    for i in range(3):
        m.box((c, yc - .30 - .28 * (2 - i), .025 + .05 * i), (2 * W2 - .4, .28 + 1.2 * 0, .05 + .10 * i), 'Concrete')
    n = Mesh()
    n.add(m, turn)
    n.object('Station')
    # forecourt: paving, a low fence to the pavement with a wide gate, taxis' planters
    p = next(q for q in MAP['parks'] if q['id'] == 'stasiun_plaza')
    m = Mesh()
    floor(m, p['minX'], p['minZ'], p['maxX'], p['maxZ'], KERB, 'Plaza', 8)
    mid, x = (b['minZ'] + b['maxZ']) / 2, p['maxX'] - .3
    for a, e in ((p['minZ'], mid - 7), (mid + 7, p['maxZ'])):
        m.box((x, (a + e) / 2, KERB + .22), (.3, e - a, .44), 'Wall white')
        for i in range(int((e - a) / .28) + 1):
            m.box((x, a + .28 * i, KERB + .85), (.025, .025, .85), 'Pole green')
        m.box((x, (a + e) / 2, KERB + 1.27), (.05, e - a, .05), 'Pole green')
    for y in (mid - 7, mid + 7):                         # gate posts with the name across
        m.box((x, y, KERB + 2.2), (.55, .55, 4.4), 'Wall cream')
    m.box((x, mid, KERB + 4.7), (.35, 14.6, 1.25), 'Dark steel')
    w = 8.0
    for s in (1,):
        a = x + .18 + .01
        m.sign([(a, mid - w / 2, 4.32), (a, mid + w / 2, 4.32), (a, mid + w / 2, 5.42), (a, mid - w / 2, 5.42)], 'stasiun')
    m.object('Station_Plaza')


# ---------------------------------------------------------------- fuel station
def pump():
    m = Mesh()
    m.box((0, 0, .10), (.62, .96, .20), 'Concrete')
    m.box((0, 0, .95), (.46, .74, 1.5), 'Pump white')
    m.box((0, 0, 1.80), (.52, .82, .28), 'Pump red')
    m.box((0, 0, .34), (.48, .76, .26), 'Pump red')
    for s in (-1, 1):
        m.box((s * .236, 0, 1.38), (.012, .54, .34), 'Black plastic')
        for k in range(3):
            m.box((s * .244, 0, 1.48 - .10 * k), (.006, .34, .055), 'Radio glow')
        y = .20 * s
        m.sign([(s * .241, -.30 * s, .62), (s * .241, .30 * s, .62), (s * .241, .30 * s, .92), (s * .241, -.30 * s, .92)], 'pump')
        for q in (-1, 1):
            m.box((s * .06, q * .385, 1.15), (.10, .05, .26), 'Black plastic')
            m.tube([(s * .06, q * .40, 1.22), (s * .10, q * .50, 1.0), (s * .10, q * .52, .55), (s * .08, q * .42, .42)], .016, 'Rubber', 8)
    return m


def spbu():
    f = MAP['forecourts'][0]
    c = STOP['C']['z']
    isl = next(w for w in MAP['walls'] if w['id'] == 'fuel_island')
    ix = (isl['minX'] + isl['maxX']) / 2
    m = Mesh()
    iw, il = isl['maxX'] - isl['minX'], isl['maxZ'] - isl['minZ']
    m.box((ix, c, .08), (iw, il, .16), 'Kerb white')
    for y in (c - 1.35, c + 1.35):
        m.add(pump(), Matrix.Translation((ix, y, .14)))
    x0, x1, y0, y1, H = -16.6, -6.6, c - 7.5, c + 7.5, 4.9
    for y in (c - 2.6, c + 2.6):
        m.lathe((ix, y, .16), (0, 0, 1), [(0, .20), (.6, .20), (.62, .16), (H, .16)], 'Pump white', 20)
    m.box(((x0 + x1) / 2, c, H + .28), (x1 - x0, y1 - y0, .5), 'Pump white')
    for q in ((x0, c, .05, y1 - y0), (x1, c, .05, y1 - y0)):
        m.box((q[0], q[1], H + .28), (q[2], q[3] + .1, .56), 'Pump red')
    for y in (y0, y1):
        m.box(((x0 + x1) / 2, y, H + .28), (x1 - x0 + .1, .05, .56), 'Pump red')
    for z in (H + .10,):
        for q in ((x1 + .03, c, .03, y1 - y0 + .16),):
            m.box((q[0], q[1], z), (q[2], q[3], .06), 'Neon white')
        for y in (y0 - .03, y1 + .03):
            m.box(((x0 + x1) / 2, y, z), (x1 - x0 + .16, .03, .06), 'Neon white')
    for x in (-14.6, -9.4):
        for y in (-5.2, -1.75, 1.75, 5.2):
            m.box((x, c + y, H + .02), (1.0, 1.0, .03), 'Neon white')
    s = 4.2
    for x, d in ((x1 + .06, 1),):
        m.sign([(x, c - s / 2, H + .30 - .24), (x, c + s / 2, H + .30 - .24), (x, c + s / 2, H + .30 + .24), (x, c - s / 2, H + .30 + .24)], 'spbu')
    for y, d in ((y0 - .06, -1), (y1 + .06, 1)):
        a, b = (x1 - 5.8, x1 - 1.6)
        q = [(a, y, H + .06), (b, y, H + .06), (b, y, H + .54), (a, y, H + .54)]
        m.sign(q if d < 0 else [q[1], q[0], q[3], q[2]], 'spbu')
    # totem at the verge, seen from the approach
    tx, ty = -5.72, c - 3.2
    m.box((tx, ty, 2.6), (.16, .30, 5.2), 'Dark steel')
    m.box((tx - .55, ty, 4.4), (1.9, .22, 1.9), 'Pump white')
    for d in (-1, 1):
        y = ty + d * .115
        q = [(tx - 1.42, y, 4.85), (tx + .32, y, 4.85), (tx + .32, y, 5.18), (tx - 1.42, y, 5.18)]
        m.sign(q if d < 0 else [q[1], q[0], q[3], q[2]], 'spbu')
        q = [(tx - 1.30, y, 3.65), (tx + .20, y, 3.65), (tx + .20, y, 4.55), (tx - 1.30, y, 4.55)]
        m.sign(q if d < 0 else [q[1], q[0], q[3], q[2]], 'pump')
    # walls round the forecourt, kiosk behind
    for w in MAP['walls']:
        if w['id'] in ('fuel_back', 'fuel_south', 'fuel_north'):
            sx, sy = w['maxX'] - w['minX'], w['maxZ'] - w['minZ']
            m.box(((w['minX'] + w['maxX']) / 2, (w['minZ'] + w['maxZ']) / 2, .62), (sx, sy, 1.24), 'Wall white')
            m.box(((w['minX'] + w['maxX']) / 2, (w['minZ'] + w['maxZ']) / 2, 1.27), (sx + .08, sy + .08, .07), 'Pump red')
    k = shop(9, 6, random.Random(8), 'roti', 0, 'Wall white', True)
    m.add(k, Matrix.Translation((-18.2, c - 4.5, 0)) @ Matrix.Rotation(math.radians(90), 4, 'Z'))
    for y in (f['minZ'] + 2, f['maxZ'] - 2):             # painted ground arrows
        flat(m, -11, y - 1.2, -10.8, y + .6, .016, 'Road paint')
        m.face([(-11.25, y + .6, .016), (-10.55, y + .6, .016), (-10.9, y + 1.5, .016)], 'Road paint')
    m.object('Fuel_Station')


# ---------------------------------------------------------------- stops, signs, poles
def shelter(m, x, y, sign):
    B = KERB
    back = x - 1.02
    L = 4.6
    for yy in (-L / 2 + .15, 0, L / 2 - .15):
        m.tube([(back, y + yy, B), (back, y + yy, 2.45), (back + .25, y + yy, 2.62), (back + 1.65, y + yy, 2.72)], .045, 'Pole green', 10)
    rows = [[(back - .15 + 1.95 * t, y - L / 2 - .15 + (L + .3) * i / 8, 2.62 + .20 * math.sin(t * 2.2)) for i in range(9)] for t in (0, .25, .5, .75, 1)]
    m.grid(rows, 'Awning green', flip=True)
    m.grid([[(a, b, c + .04) for a, b, c in r] for r in rows], 'Corrugated')
    m.box((back + 1.0, y, 2.66), (.10, 2.6, .05), 'Neon white')
    m.box((back + .32, y, B + .46), (.42, L - 1.0, .06), 'Wood')
    for yy in (-1.5, 0, 1.5):
        m.box((back + .32, y + yy, B + .22), (.36, .06, .44), 'Dark steel')
    m.box((back + .02, y, 1.75), (.02, L - .5, 1.1), 'Clear glass')
    w, h = 2.6, .52
    m.box((back + 1.80, y, 2.92), (.08, w + .1, h + .08), 'Dark steel')
    a = back + 1.845
    m.sign([(a, y - w / 2, 2.66), (a, y + w / 2, 2.66), (a, y + w / 2, 3.18), (a, y - w / 2, 3.18)], sign)
    # flag sign facing the driver
    px, py = -5.75, y - L / 2 - .9
    m.tube([(px, py, B), (px, py, 3.25)], .04, 'Pole green', 10)
    for d in (-1, 1):
        q = [(px - 1.50, py + d * .03, 2.72), (px - .02, py + d * .03, 2.72), (px - .02, py + d * .03, 3.02), (px - 1.50, py + d * .03, 3.02)]
        m.sign(q if d < 0 else [q[1], q[0], q[3], q[2]], sign)


def post_sign(m, x, y, id, w, z=2.7, towards=-1):
    h = w / SIGNS[id][4]
    m.tube([(x, y, KERB), (x, y, z + h + .1)], .035, 'Steel', 10)
    for d in (-1, 1):
        q = [(x - w / 2, y + d * .045, z), (x + w / 2, y + d * .045, z), (x + w / 2, y + d * .045, z + h), (x - w / 2, y + d * .045, z + h)]
        if d == towards:
            m.sign(q if d < 0 else [q[1], q[0], q[3], q[2]], id)
        else:
            m.face(q if d < 0 else [q[1], q[0], q[3], q[2]], 'Steel')
    m.box((x, y, z + h / 2), (w + .03, .07, h + .03), 'Steel')


def plate(m, x, y, id, h=1.25, z=2.05):
    """Upright traffic sign on a pole, read by drivers going +y."""
    w = h * SIGNS[id][4]
    m.tube([(x, y + .04, KERB), (x, y + .04, z + h + .05)], .04, 'Steel', 10)
    m.box((x, y, z + h / 2), (w + .04, .03, h + .04), 'Steel')
    m.sign([(x - w / 2, y - .018, z), (x + w / 2, y - .018, z), (x + w / 2, y - .018, z + h), (x - w / 2, y - .018, z + h)], id)


def street_name(m, x, y, id, w=2.5, z=2.75):
    """Green name board at a corner, over the pavement, read from both sides."""
    h, s = w / SIGNS[id][4], 1 if x < 0 else -1
    m.tube([(x, y, KERB), (x, y, z + h + .15)], .045, 'Pole green', 10)
    a, b = sorted((x - s * .05, x - s * (.05 + w)))
    a, b = (a, b) if x < 0 else (a, b)
    m.box(((a + b) / 2, y, z + h / 2), (w + .05, .05, h + .05), 'Steel')
    m.sign([(a, y - .03, z), (b, y - .03, z), (b, y - .03, z + h), (a, y - .03, z + h)], id)
    m.sign([(b, y + .03, z), (a, y + .03, z), (a, y + .03, z + h), (b, y + .03, z + h)], id)


def gantry(m, y, id, w=4.3, z=5.0):
    """Large green direction board on an arm over the left lanes."""
    h, x = w / SIGNS[id][4], -6.1
    m.lathe((x, y, KERB), (0, 0, 1), [(0, .30), (.12, .30), (.14, .16), (z + h * .9, .11), (z + h * .9, 0)], 'Steel', 16)
    for q in (.28, .78):
        m.tube([(x, y, z + h * q), (x + w + .9, y, z + h * q)], .06, 'Steel', 10)
    a, b = x + .75, x + .75 + w
    m.box(((a + b) / 2, y - .09, z + h / 2), (w + .06, .05, h + .06), 'Steel')
    m.sign([(a, y - .12, z), (b, y - .12, z), (b, y - .12, z + h), (a, y - .12, z + h)], id)
    m.box(((a + b) / 2, y - .75, z - .12), (w * .8, .10, .07), 'Dark steel')
    m.box(((a + b) / 2, y - .74, z - .07), (w * .76, .08, .03), 'Neon white')
    for q in (a + .4, b - .4):
        m.tube([(q, y - .06, z - .02), (q, y - .75, z - .12)], .02, 'Dark steel', 6)


def furniture():
    m = Mesh()
    for id, sg in (('A', 'halteA'), ('B', 'halteB')):
        shelter(m, STOP[id]['waitX'], STOP[id]['z'], sg)
    s = STOP['LARANGAN']
    for y in (s['z'] - s['halfZ'], s['z'] - 1, s['z'] + s['halfZ']):
        plate(m, -5.85, y, 'larang_berhenti')
    post_sign(m, -6.35, s['z'] - s['halfZ'] + 3, 'ngetem', 2.4, 2.3)
    plate(m, -5.85, RAIL['minZ'] - 26, 'kereta')
    plate(m, -5.85, -30, 'pelan')
    plate(m, -5.85, 139, 'zebra')
    plate(m, 5.85, 147, 'wajib_kanan')
    street_name(m, -5.9, ROADS['mayor_oking']['maxZ'] + .8, 'jl_mayor_oking')
    street_name(m, 5.9, ROADS['paledang']['maxZ'] + .8, 'jl_paledang')
    street_name(m, 5.9, ROADS['polisi_1']['minZ'] - .8, 'jl_polisi_1')
    street_name(m, -5.9, ROADS['dewi_sartika']['minZ'] - .8, 'jl_dewi_sartika')
    street_name(m, 6.3, 148.6, 'jl_juanda')
    street_name(m, -5.9, 60, 'jalan')
    gantry(m, STOP['A']['z'] - 26, 'arah_stasiun')
    gantry(m, ROADS['dewi_sartika']['minZ'] - 13, 'arah_sartika')
    gantry(m, 124, 'arah_juanda')
    # benches, bins, planters
    for y in range(-292, 150, 17):
        for sd in (-1, 1):
            if any(abs(y - STOP[q]['z']) < 9 for q in ('A', 'B', 'BENGKEL')) and sd < 0 or not open_side(sd, y, 2) or not open_side(sd, y + 1.3, 1) or JPO - 14 < y < JPO + 3:
                continue
            x = sd * 7.35
            m.lathe((x, y, KERB), (0, 0, 1), [(0, .25), (.05, .30), (.42, .36), (.46, .36), (.46, .30), (.40, .30), (.40, 0)], 'Concrete', 18)
            for k in range(7):
                a = k * 2.4
                m.ellipsoid((x + .16 * math.cos(a), y + .16 * math.sin(a), KERB + .62 + .06 * (k % 3)), (.20, .20, .24), 'Hedge', 8, 6)
            m.lathe((x, y + 1.3, KERB), (0, 0, 1), [(0, .15), (.62, .19), (.66, .20), (.66, .0)], 'Pole green', 14)
    m.object('Furniture')
    # power poles with sagging cables on the west side
    m = Mesh()
    P = [y for y in range(-424, 150, 24) if open_side(-1, y, 1) and not SQUARE['minZ'] - 2 < y < SQUARE['maxZ'] + 2]
    tops = []
    for y in P:
        x = -7.8
        m.lathe((x, y, KERB), (0, 0, 1), [(0, .15), (8.8, .09), (8.8, 0)], 'Concrete', 12)
        for z, w in ((8.3, 1.6), (7.5, 1.1)):
            m.box((x, y, z), (w, .09, .10), 'Dark steel')
            for k in (-1, -.35, .35, 1):
                m.lathe((x + k * w * .46, y, z + .05), (0, 0, 1), [(0, .03), (.10, .035), (.12, .02), (.12, 0)], 'Pump white', 8)
        if y % 48 == 0 or y == P[2]:
            m.lathe((x + .32, y, 6.2), (0, 0, 1), [(0, .0), (0, .26), (.75, .26), (.80, .2), (.80, 0)], 'Dark steel', 16)
        tops.append((x, y))
    for (xa, ya), (xb, yb) in zip(tops, tops[1:]):
        if yb - ya > 60:                                 # no wires across the square
            continue
        for z, k, sag, r in ((8.42, -.73, .55, .012), (8.42, .73, .60, .012), (7.62, -.5, .55, .011), (7.62, .5, .5, .011), (6.7, .08, .80, .026), (6.45, .12, .95, .020), (6.3, .10, .7, .016)):
            m.tube([(xa + k + (xb - xa) * t, ya + (yb - ya) * t, z - sag * 4 * t * (1 - t)) for t in (i / 8 for i in range(9))], r, 'Black plastic', 4, False)
    for (xa, ya) in tops[::2]:                          # house drops
        m.tube([(xa, ya, 6.7), (xa - .8, ya + 3, 5.6), (xa - 1.0, ya + 5, 5.4)], .012, 'Black plastic', 4, False)
    m.object('Cables')


def footbridge(y=JPO, D=-1):
    """Roofed footbridge between the station and Paledang, beside the railway as in OpenStreetMap. Stairs go towards D."""
    m = Mesh()
    deck, end, half = 5.05, 6.95, .95
    m.box((0, y, deck - .06), (2 * end, 2 * half, .12), 'Concrete')
    for s in (-1, 1):
        yy = y + s * half
        m.box((0, yy, deck - .30), (2 * end, .10, .50), 'Pole green')               # girder
        for z, r in ((deck + .06, .03), (deck + 1.12, .035)):
            m.tube([(-end, yy, z), (end, yy, z)], r, 'Pole green', 8)
        n = 40
        for i in range(n + 1):
            x = -end + 2 * end * i / n
            m.box((x, yy, deck + .58), (.022, .022, 1.08), 'Pole green')
        for i in range(8):
            x = -end + 2 * end * i / 7
            m.box((x, yy, deck + 1.25), (.07, .07, 2.5), 'Pole green')
    roof = [[(-end - .2 + (2 * end + .4) * i / 14, y + 1.25 * math.sin(a), deck + 2.45 + .42 * math.cos(a)) for i in range(15)] for a in (math.radians(-90 + 180 * k / 8) for k in range(9))]
    m.grid(roof, 'Corrugated')
    m.grid([[(a, b, c - .02) for a, b, c in r] for r in roof], 'Corrugated', flip=True)
    for i in range(5):
        m.box((-5.4 + 2.7 * i, y, deck + 2.55), (1.1, .09, .05), 'Lamp lens')
    # name boards towards both directions of traffic, lit from below
    w, h = 4.6, 4.6 / SIGNS['jpo'][4]
    for d in (-1, 1):
        yy, z0 = y + d * (half + .11), deck + .05
        m.box((0, y + d * (half + .07), z0 + h / 2 * 2), (2 * w + .2, .06, 2 * h + .14), 'Dark steel')
        q = [(-w, yy, z0), (w, yy, z0), (w, yy, z0 + 2 * h), (-w, yy, z0 + 2 * h)]
        m.sign(q if d < 0 else [q[1], q[0], q[3], q[2]], 'jpo')
        m.box((0, yy + d * .30, z0 - .10), (2 * w, .05, .04), 'Neon white')
    for s in (-1, 1):
        x = s * 6.62
        for yy in (y - .75, y + .75):
            m.lathe((x, yy, KERB), (0, 0, 1), [(0, .24), (.30, .24), (.32, .15), (deck - KERB - .3, .15)], 'Concrete', 14)
        # stairs along the pavement
        n, run, w = 28, 9.2, 1.1
        for i in range(n):
            z = deck - (deck - KERB) * (i + 1) / n
            m.box((x, y + D * (half + run * (i + .5) / n), z + .03), (w, run / n + .03, .07), 'Concrete')
        a, b = Vector((0, y + D * half, deck)), Vector((0, y + D * (half + run), KERB))
        for e in (-1, 1):
            X = Vector((x + e * w / 2, 0, 0))
            m.tube([X + a - Vector((0, 0, .12)), X + b + Vector((0, 0, .02))], .09, 'Pole green', 6)
            m.tube([X + a + Vector((0, 0, 1.05)), X + b + Vector((0, 0, 1.0))], .03, 'Pole green', 8)
            for i in range(15):
                p = X + a.lerp(b, i / 14)
                m.box(p + Vector((0, 0, .5)), (.025, .025, 1.0), 'Pole green')
    m.object('Footbridge')


def big_letters(word, x, y, z, height, mat):
    """Free standing letters along the pavement, read from the road on the +x side."""
    o = text(word, (x, y, z), height, mat, (math.pi / 2, 0, math.pi / 2), name='Park_Letters', depth=.07)
    return o


def park():
    """Alun-alun Kota Bogor: paved square between the station and Jalan Dewi Sartika, open to the street."""
    p = next(q for q in MAP['parks'] if q['id'] == 'alun_alun')
    x0, y0, x1, y1 = p['minX'], p['minZ'], p['maxX'], p['maxZ']           # x1 is the side of the road
    m = Mesh()
    floor(m, x0, y0, x1, y1, KERB, 'Plaza', 8)
    cx, cy = -25, (y0 + y1) / 2
    lawns = [(x1 - 13, y0 + 3, x1 - 2.2, y0 + 17), (x1 - 13, y1 - 17, x1 - 2.2, y1 - 3), (x0 + 3, y0 + 3, x1 - 17, y0 + 20), (x0 + 3, y1 - 20, x1 - 17, y1 - 3), (x0 + 3, y0 + 24, x0 + 16, y1 - 24)]
    for a, b, c, d in lawns:                             # low kerbs, a flower row on the street side
        floor(m, a, b, c, d, KERB + .10, 'Grass', 5)
        for q in ((a, b, c, b), (c, b, c, d), (c, d, a, d), (a, d, a, b)):
            m.box(((q[0] + q[2]) / 2, (q[1] + q[3]) / 2, KERB + .10), (abs(q[2] - q[0]) + .24, abs(q[3] - q[1]) + .24, .20), 'Trim stone')
        n = int((d - b) / .9)
        for i in range(n):
            m.ellipsoid((c - .6, b + .9 * (i + .5), KERB + .36), (.34, .52, .34), ('Hedge', 'Cloth Pink', 'Hedge', 'Cloth Orange')[i % 4], 8, 6)
    # wide steps of light: rings in the paving round the fountain
    for q, w in ((7.6, .30), (10.4, .22)):
        m.lathe((cx, cy, KERB + .004), (0, 0, 1), [(0, q), (.001, q + w)], 'Road paint', 56)
    m.lathe((cx, cy, KERB), (0, 0, 1), [(0, 5.2), (.45, 5.2), (.50, 5.1), (.50, 4.8), (.30, 4.75), (.30, 0)], 'Trim stone', 48)
    m.lathe((cx, cy, KERB + .36), (0, 0, 1), [(0, 4.78), (.001, 0)], 'Window cool', 48)
    for k in range(13):                                  # jets of water
        a = 2 * math.pi * k / 12
        q = (cx, cy) if k == 12 else (cx + 3.2 * math.cos(a), cy + 3.2 * math.sin(a))
        h = 3.2 if k == 12 else 1.5
        m.lathe((*q, KERB + .36), (0, 0, 1), [(0, .05), (h * .6, .07), (h, .16), (h * 1.03, 0)], 'Pump white', 10)
        m.lathe((*q, KERB + .37), (0, 0, 1), [(0, .30), (.02, 0)], 'Neon white', 12)
    # low wall with the name, in the middle of the street front
    wall = x1 - 3.0
    m.box((wall - .1, cy, KERB + .45), (.9, 25, .9), 'Trim stone')
    m.box((wall - .1, cy, KERB + .93), (1.0, 25.2, .08), 'Wall white')
    m.box((wall + .42, cy, KERB + .06), (.06, 24.4, .05), 'Neon white')
    # name again on a board further on, read from the driver's seat
    for y in (y1 - 22,):
        m.box((x1 - 1.0, y, KERB + 1.9), (.30, .36, 3.8), 'Wall white')
        m.box((x1 - 4.6, y, KERB + 1.9), (.30, .36, 3.8), 'Wall white')
        a, b, z = x1 - 5.0, x1 - .6, KERB + 2.55
        h = (b - a) / SIGNS['alunalun'][4]
        m.box(((a + b) / 2, y - .20, z + h / 2 + .12), (b - a + .12, .06, h + .36), 'Dark steel')
        m.sign([(a, y - .24, z + .12), (b, y - .24, z + .12), (b, y - .24, z + h + .12), (a, y - .24, z + h + .12)], 'alunalun')
    for i in range(9):                                   # benches and globe lamps along the front
        y = y0 + 5 + i * (y1 - y0 - 10) / 8
        if abs(y - cy) > 13:
            m.box((x1 - 1.2, y, KERB + .44), (.44, 1.7, .06), 'Wood')
            for s in (-.7, .7):
                m.box((x1 - 1.2, y + s, KERB + .21), (.40, .06, .42), 'Dark steel')
        for x in (x1 - 1.6, x1 - 15):
            yy = y + 2.2
            m.lathe((x, yy, KERB), (0, 0, 1), [(0, .10), (.3, .09), (.34, .045), (3.2, .04), (3.2, 0)], 'Pole green', 10)
            m.ellipsoid((x, yy, KERB + 3.4), (.21, .21, .21), 'Lamp lens', 14, 10)
    # open tent of the officers at the pavement
    ty = STOP['LARANGAN']['z'] + 9
    for x in (x1 - 2.6, x1 - .2):
        for y in (ty - 1.2, ty + 1.2):
            m.tube([(x, y, KERB), (x, y, 2.35)], .03, 'Steel', 8)
    q = [(x1 - 2.8, ty - 1.4, 2.32), (x1, ty - 1.4, 2.32), (x1, ty + 1.4, 2.32), (x1 - 2.8, ty + 1.4, 2.32)]
    top = (x1 - 1.4, ty, 3.1)
    for i in range(4):
        m.face([q[i], q[(i + 1) % 4], top], 'Awning green')
        m.face([top, q[(i + 1) % 4], q[i]], 'Awning green')
    m.box((x1 - 1.4, ty + .7, KERB + .74), (1.6, .6, .05), 'Wood')
    w, h = 2.4, 2.4 / SIGNS['satpol'][4]
    m.sign([(x1 - 1.4 - w / 2, ty - 1.42, 2.02), (x1 - 1.4 + w / 2, ty - 1.42, 2.02), (x1 - 1.4 + w / 2, ty - 1.42, 2.02 + h), (x1 - 1.4 - w / 2, ty - 1.42, 2.02 + h)], 'satpol')
    m.sign([(x1 + .02, ty - w / 2, 2.02), (x1 + .02, ty + w / 2, 2.02), (x1 + .02, ty + w / 2, 2.02 + h), (x1 + .02, ty - w / 2, 2.02 + h)], 'satpol')
    m.object('Park')
    # the same name on a frame at the first corner, towards the driver
    q = Mesh()
    ym = y0 + 1.6
    for x in (x1 - 1.0, x1 - 9.4):
        q.box((x, ym, KERB + 2.5), (.28, .28, 5.0), 'Wall white')
    for z in (KERB + 1.0, KERB + 4.95):
        q.box((x1 - 5.2, ym, z), (8.7, .20, .12), 'Wall white')
    q.box((x1 - 5.2, ym - .25, KERB + .9), (8.2, .06, .05), 'Neon white')
    q.object('Park_Frame')
    text('ALUN-ALUN', (x1 - 5.2, ym, KERB + 3.75), 1.42, 'Letters', (math.pi / 2, 0, 0), name='Park_Letters_1', depth=.06)
    text('KOTA BOGOR', (x1 - 5.2, ym, KERB + 1.95), 1.24, 'Letters', (math.pi / 2, 0, 0), name='Park_Letters_2', depth=.06)
    big_letters('ALUN-ALUN KOTA BOGOR', wall, cy, KERB + 1.62, 1.75, 'Letters')
    rnd = random.Random(5)
    for (a, b, c, d), n in zip(lawns, (3, 3, 9, 9, 6)):
        pts = []
        for _ in range(400):
            q = (rnd.uniform(a + 1, c - 4), rnd.uniform(b + 1, d - 1))
            if all(math.dist(q, r) > 6.0 for r in pts):
                pts.append(q)
            if len(pts) == n:
                break
        for q in pts:
            prop('Tree', *q, rnd.uniform(0, 360), rnd.uniform(.62, .85))


def lamp():
    r = empty('StreetLamp')
    m = Mesh()
    m.lathe((0, 0, 0), (0, 0, 1), [(0, .16), (.5, .15), (.55, .09), (6.6, .055)], 'Pole green', 14)
    arm = [(0, 0, 6.5), (0, 0, 7.1), (-.25, 0, 7.5), (-.9, 0, 7.68), (-1.7, 0, 7.70)]
    m.tube(arm, [.055, .05, .042, .036, .032], 'Pole green', 10)
    m.tube([(0, 0, 6.6), (-.8, 0, 7.55)], .014, 'Pole green', 6)
    rows = []
    for x, w, h in ((-1.55, .05, .05), (-1.7, .13, .09), (-2.1, .16, .09), (-2.4, .10, .05)):
        rows.append([(x, w * math.cos(a), 7.68 + h * math.sin(a) * (1 if math.sin(a) > 0 else .35)) for a in (2 * math.pi * k / 14 for k in range(14))])
    m.grid(rows, 'Dark steel', close=True)
    m.face(rows[0][::-1], 'Dark steel')
    m.face(rows[-1], 'Dark steel')
    m.lathe((-2.02, 0, 7.665), (0, 0, -1), [(0, .125), (.03, .10), (.045, 0)], 'Lamp lens', 16)
    m.object('Lamp_Mesh', r)
    empty('LampHead', (-2.02, 0, 7.55), r)
    export('StreetLamp', [r])
    return r


def signal():
    r = empty('TrafficSignal')                           # lamps look to -y, toward drivers going +y
    m = Mesh()
    m.lathe((0, 0, 0), (0, 0, 1), [(0, .14), (.3, .13), (.32, .075), (5.4, .06), (5.4, 0)], 'Dark steel', 14)
    for z0 in (2.55, 4.45):
        x = .0 if z0 < 3 else 0
        m.box((x, -.16, z0 + .46), (.34, .20, .98), 'Black plastic')
        m.box((x, -.05, z0 + .46), (.62, .015, 1.24), 'Black plastic')
        for k in range(3):
            c = Vector((x, -.262, z0 + .15 + .31 * k))
            m.lathe(c, (0, -1, 0), [(0, .115), (.02, .115), (.022, 0)], 'Signal off', 20)
            hood = [[c + Vector((.135 * math.cos(a), -d, .135 * math.sin(a))) for a in (math.radians(-15 + 210 * i / 14) for i in range(15))] for d in (0, .20)]
            m.grid(hood, 'Black plastic')
            m.grid(hood, 'Black plastic', flip=True)
    m.object('Signal_Mesh', r)
    for k, n in enumerate(('Green', 'Yellow', 'Red')):
        g = Mesh()
        for z0 in (2.55, 4.45):
            g.lathe((0, -.288, z0 + .15 + .31 * k), (0, -1, 0), [(0, .108), (.012, .09), (.022, .05), (.025, 0)], 'Signal ' + n.lower(), 20)
        g.object('Signal_' + n, r)
    export('TrafficSignal', [r])
    return r


def cart():
    """Food cart with a warm lamp and two stools."""
    r = empty('FoodCart')
    m = Mesh()
    m.box((0, 0, .72), (.75, 1.5, .62), 'Wood')
    m.box((0, 0, 1.05), (.85, 1.6, .05), 'Steel')
    m.box((0, -.25, 1.33), (.60, .9, .50), 'Clear glass')
    for x in (-.30, .30):
        for y in (-.70, .20):
            m.box((x, y, 1.33), (.03, .03, .5), 'Steel')
    for k in range(6):
        m.ellipsoid((-.12 + .24 * (k % 2), -.55 + .26 * (k // 2), 1.17), (.10, .10, .07), ('Cloth Orange', 'Angkot cream', 'Pump red')[k % 3], 10, 6)
    m.lathe((0, .5, 1.08), (0, 0, 1), [(0, .20), (.24, .22), (.26, .20), (.26, 0)], 'Steel', 20)
    for x in (-.42, .42):
        for y in (-.75, .75):
            m.tube([(x, y, 1.05), (x, y, 2.05)], .018, 'Steel', 6)
    rows = [[(-.62 + 1.24 * t, y, 2.05 + .24 * math.sin(math.pi * t)) for t in (i / 8 for i in range(9))] for y in (-.95, 0, .95)]
    m.grid(rows, 'Awning red')
    m.grid(rows, 'Awning red', flip=True)
    m.ellipsoid((0, 0, 1.95), (.06, .06, .08), 'Lamp lens', 10, 8)
    for y in (-.45, .45):
        for x in (-.40, .40):
            m.lathe((x, y, .30), (1, 0, 0), [(-.02, .24), (-.03, .29), (.03, .29), (.02, .24)], 'Rubber', 24)
            m.lathe((x, y, .30), (1, 0, 0), [(-.01, .25), (.01, .05), (.02, 0)], 'Steel', 12)
    for x, y in ((.95, -.4), (.95, .35)):
        m.lathe((x, y, 0), (0, 0, 1), [(0, .17), (.42, .13), (.45, .15), (.46, 0)], 'Awning blue', 14)
    m.object('Cart_Mesh', r)
    export('FoodCart', [r])
    return r
