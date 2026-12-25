"""The player's green angkot of route 03: right-hand drive, ten passenger seats, sliding door on the left.

The shell is one parametric surface S(station, z). Windows, gaskets, stripes, gaps and lamps are placed
on that surface, so everything follows the curves. Node names of the v0.2.1 handover are kept."""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from common import *
from mathutils import noise

clear()
SX = .36                                   # steering side, metres right of the middle
WB, WR = 1.225, .29                        # axle distance from the middle, wheel radius
DOOR = (.40, -.32)                         # sliding door opening along Y


def curve(pts):
    def f(z):
        if z <= pts[0][0]:
            return pts[0][1]
        for (a, p), (b, q) in zip(pts, pts[1:]):
            if z <= b:
                t = (z - a) / (b - a)
                return p + (q - p) * t
        return pts[-1][1]
    return f


W = curve([(.24, .785), (.34, .838), (.55, .858), (.80, .862), (1.02, .853), (1.70, .770), (1.76, .752)])
F = curve([(.24, 2.00), (.34, 2.07), (.60, 2.075), (.80, 2.045), (.98, 1.985), (1.04, 1.945), (1.70, 1.47), (1.76, 1.415)])
R = curve([(.24, 2.02), (.34, 2.075), (.80, 2.085), (1.04, 2.06), (1.70, 1.965), (1.76, 1.945)])
RF, RR = curve([(.24, .16), (.9, .20), (1.1, .17), (1.76, .15)]), curve([(.24, .10), (1.76, .13)])

ARC = 6
FRONT_X = [0, .12, .25, .38, .50]                                                       # share of the flat part, scaled below
SIDE_A = [0, .06, .16, .28, .40, .52, .64, .76, .88, 1]                                  # from the front corner to the B pillar line
Y_B = .52
SIDE_Y = [.46, .40, .34, .27, .20, .13, .06, -.01, -.08, -.15, -.22, -.26, -.32, -.38, -.42, -.48, -.54, -.60, -.66, -.72, -.78, -.84, -.90, -.96, -1.02, -1.08, -1.10,
          -1.18, -1.24, -1.30, -1.36, -1.42, -1.48, -1.54, -1.60, -1.66, -1.72, -1.78, -1.84, -1.88]
REAR_X = [.95, .82, .62, .40, .20, 0]


def half(z, d=0.0):
    """Right half of the outline at height z, from front middle to rear middle. d moves it inward."""
    w, f, r, a, b = W(z) - d, F(z) - d, R(z) - d, max(.03, RF(z) - d), max(.03, RR(z) - d)
    p = [((w - a) * t / .5, f - .028 * (t / .5) ** 2) for t in FRONT_X]
    f2 = f - .028
    p += [(w - a + a * math.sin(q), f2 - a + a * math.cos(q)) for q in (math.pi / 2 * k / ARC for k in range(1, ARC + 1))]
    y0 = f2 - a
    p += [(w, y0 + (Y_B - y0) * t) for t in SIDE_A[1:]]
    y1 = -(r - b)
    p += [(w, max(y, y1)) for y in SIDE_Y]
    p += [(w - b + b * math.cos(q), y1 - b * math.sin(q)) for q in (math.pi / 2 * k / 4 for k in range(0, 5))]
    p += [((w - b) * t, -r - .012 * (1 - t)) for t in REAR_X]
    return p


NH = len(half(.5))
I_ARC, I_SIDE, I_Y = len(FRONT_X) - 1, len(FRONT_X) - 1 + ARC, len(FRONT_X) - 1 + ARC + len(SIDE_A) - 1
iy = lambda y: I_Y + 1 + min(range(len(SIDE_Y)), key=lambda i: abs(SIDE_Y[i] - y))
I_RC = I_Y + len(SIDE_Y) + 1
NL = 2 * NH - 2                            # full loop


def S(st, z, d=0.0):
    """st 0..NH-1 on the right side, negative on the left."""
    s = -1 if st < 0 else 1
    a = min(abs(st), NH - 1)
    h = half(z, d)
    i = min(int(a), NH - 2)
    t = a - i
    return Vector((s * (h[i][0] * (1 - t) + h[i + 1][0] * t), h[i][1] * (1 - t) + h[i + 1][1] * t, z))


def out(st, z):
    e = .02
    a, b = S(st + e, z) - S(st - e, z), S(st, z + .01) - S(st, z - .01)
    n = a.cross(b).normalized() if a.length > 1e-6 else Vector((0, 1, 0))
    c = Vector((S(st, z).x, S(st, z).y * .4, 0))
    return n if n.dot(c) > 0 else -n


Z = [.24, .28, .34, .39, .44, .49, .54, .60, .66, .72, .78, .84, .90, .96, 1.02, 1.07, 1.12, 1.18, 1.26, 1.34, 1.42, 1.50, 1.58, 1.62, 1.66, 1.70, 1.76]
zi = lambda z: min(range(len(Z)), key=lambda i: abs(Z[i] - z))
# windows as (first station, last station, bottom, top, corner radius, sides)
WIN = {'Windscreen': (0, I_ARC + 3, 1.07, 1.70, .06), 'FrontDoor': (I_SIDE + 1, I_Y, 1.07, 1.66, .05), 'Mid': (iy(.34), iy(-.26), 1.07, 1.62, .06), 'RearA': (iy(-.42), iy(-1.10), 1.07, 1.62, .06),
       'RearB': (iy(-1.18), iy(-1.84), 1.07, 1.62, .06), 'Tail': (I_RC + 4 + 1, NH - 1, 1.02, 1.66, .10)}
DOOR_I = (iy(DOOR[0]), iy(DOOR[1]))
DOOR_Z = (zi(.34), zi(1.70))


def hole(st, k):
    """True when the cell from station st to st+1 (absolute) and level k is glass."""
    for a, b, z0, z1, _ in WIN.values():
        if a <= st < b and zi(z0) <= k < zi(z1):
            return True
    return False


def in_door(side, st, k):
    return side < 0 and DOOR_I[0] <= st < DOOR_I[1] and DOOR_Z[0] <= k < DOOR_Z[1]


ARCH = .362


def shape(p):
    """Pulls points near the axles onto the wheel arch circle."""
    for y in (WB, -WB):
        d = Vector((p.y - y, p.z - WR - .01))
        if abs(p.x) > .60 and d.length < ARCH:
            d = d.normalized() if d.length > 1e-4 else Vector((0, 1))
            return Vector((p.x, y + d.x * ARCH, WR + .01 + d.y * ARCH))
    return p


def arch_cell(pts):
    return abs(pts[0].x) > .60 and any(all(math.hypot(p.y - y, p.z - WR - .01) < ARCH + 1e-4 for p in pts) for y in (WB, -WB))


def paint(side, st, k):
    # the Bogor livery: light green over a skirt in the colour of the route
    return 'Angkot blue' if Z[k] < .65 else 'Angkot green'


def shell(keep):
    """Outer skin, inner skin and the rims between them."""
    m = Mesh()
    T = .034
    kept = {}
    for side in (1, -1):
        for st in range(NH - 1):
            for k in range(len(Z) - 1):
                q = [S(side * a, b) for a, b in ((st, Z[k]), (st + 1, Z[k]), (st + 1, Z[k + 1]), (st, Z[k + 1]))]
                if side < 0 and st == 0:
                    q[0], q[3] = S(0, Z[k]), S(0, Z[k + 1])
                kept[side, st, k] = keep(side, st, k) and not hole(st, k) and not arch_cell(q)
    for (side, st, k), ok in kept.items():
        if not ok:
            continue
        cs = [(st, Z[k]), (st + 1, Z[k]), (st + 1, Z[k + 1]), (st, Z[k + 1])]
        o = [shape(S(side * a, b)) for a, b in cs]
        i = [shape(S(side * a, b, T)) for a, b in cs]
        f = side > 0
        m.face(o[::-1] if f else o, paint(side, st, k), smooth=True)
        m.face(i if f else i[::-1], 'Headliner' if Z[k] > 1.65 else 'Angkot green inside', smooth=True)
        for (a, b), nb in (((0, 1), (side, st, k - 1)), ((1, 2), (side, st + 1, k)), ((2, 3), (side, st, k + 1)), ((3, 0), (side, st - 1, k))):
            if nb[2] in (-1, len(Z) - 1) and nb[2] == len(Z) - 1:
                continue
            if nb[1] in (-1, NH - 1):
                continue
            if not kept.get(nb, False):
                q = [o[a], o[b], i[b], i[a]]
                m.face(q if f else q[::-1], 'Trim' if Z[k] < .75 else 'Angkot green inside')
    return m


def ribbon(m, path, w, mat, off=.0025, step=.35):
    """Flat strip on the skin along (station, z) points."""
    pts = []
    for (a, p), (b, q) in zip(path, path[1:]):
        n = max(1, int(abs(b - a) / step + abs(q - p) / .06))
        pts += [(a + (b - a) * i / n, p + (q - p) * i / n) for i in range(n)]
    pts.append(path[-1])
    P = [shape(S(a, z)) + out(a, z) * off for a, z in pts]
    rows = []
    for i, p in enumerate(P):
        t = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
        s = t.cross(out(*pts[i])).normalized() * w / 2
        rows.append([p - s, p + s])
    m.grid(rows, mat, flip=True)


def patch(m, a, b, z0, z1, mat, off=.006, r=0.0, n=8, k=4, bulge=0.0):
    """Rounded rectangle on the skin between two stations; r is the corner radius as a share of the short side."""
    ring = []
    c = 5
    A, B = (a + b) / 2, (z0 + z1) / 2
    for i, (sx, sz) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        for j in range(c + 1):
            q = math.pi / 2 * (i + j / c)
            ring.append((sx * (1 - r) + r * math.cos(q), sz * (1 - r) + r * math.sin(q)))
    rows = []
    for t in (1, .8, .45, .0):
        rows.append([S(A + (b - a) / 2 * u * t, B + (z1 - z0) / 2 * v * t) + out(A + (b - a) / 2 * u * t, B + (z1 - z0) / 2 * v * t) * (off + bulge * (1 - t * t)) for u, v in ring])
    # outline drops to the skin, so the part looks solid
    rows.insert(0, [S(A + (b - a) / 2 * u, B + (z1 - z0) / 2 * v) for u, v in ring])
    e1, e2 = rows[1][1] - rows[1][0], rows[2][0] - rows[1][0]
    m.grid(rows, mat, close=True, flip=e1.cross(e2).dot(out(A, B)) < 0)


def window(m, glass, name, side):
    a, b, z0, z1, r = WIN[name]
    both = a == 0 or b == NH - 1
    if both and side < 0:
        return
    lo, hi = (-b, b) if a == 0 else (a, 2 * (NH - 1) - a) if both else (a, b)

    def P(u, v, d):
        st, z = lo + (hi - lo) * u, z0 + (z1 - z0) * v
        if both and a:                    # tailgate wraps over the middle of the rear
            st = st if st <= NH - 1 else -(2 * (NH - 1) - st)
        st *= side
        return S(st, z, d)
    size = Vector(((P(0, .5, 0) - P(.5, .5, 0)).length + (P(.5, .5, 0) - P(1, .5, 0)).length, z1 - z0))
    outer, inner, tube = [], [], []
    c = 6
    for i, (sx, sz) in enumerate(((1, 1), (0, 1), (0, 0), (1, 0))):
        for j in range(c + 1):
            q = math.pi / 2 * (i + j / c)
            rx, rz = r / size.x, r / size.y
            e = .012
            x = sx - (1 if sx else -1) * (rx + e / size.x) + rx * math.cos(q)
            y = sz - (1 if sz else -1) * (rz + e / size.y) + rz * math.sin(q)
            inner.append((x, y))
            mx = max(abs(math.cos(q)), abs(math.sin(q)))
            outer.append((sx - (1 if sx else -1) * rx * (1 - (1 if sx else -1) * math.cos(q) / mx), sz - (1 if sz else -1) * rz * (1 - (1 if sz else -1) * math.sin(q) / mx)))
    n = 6
    dense = lambda L: [(p[0] + (q[0] - p[0]) * k / n, p[1] + (q[1] - p[1]) * k / n) if abs(p[0] - q[0]) + abs(p[1] - q[1]) > .1 else p for p, q in zip(L, L[1:] + L[:1]) for k in range(n if abs(p[0] - q[0]) + abs(p[1] - q[1]) > .1 else 1)]
    inner, outer = dense(inner), dense(outer)
    if len(inner) != len(outer):
        k = len(inner)
        outer = [outer[int(i * len(outer) / k)] for i in range(k)]
    A, B = [P(u, v, -.001) for u, v in outer], [P(u, v, .004) for u, v in inner]
    C, D = [P(u, v, .036) for u, v in outer], [P(u, v, .030) for u, v in inner]
    m.grid([A, B], 'Black plastic', close=True, flip=side < 0)
    m.grid([C, D], 'Black plastic', close=True, flip=side > 0)
    m.grid([B, D], 'Black plastic', close=True, flip=side < 0)
    m.tube(B + B[:1], .009, 'Rubber', 6, False)
    g = [[P(.004 + .992 * i / 16, .01 + .98 * j / 4, .016) for i in range(17)] for j in range(5)]
    glass.grid(g, 'Clear glass', flip=side < 0)
    return P


def letters(m, word, side, y, z, height):
    """Black lettering laid on the side panel, centred on y."""
    c = bpy.data.curves.new('letters', 'FONT')
    c.font = bpy.data.fonts.load(str(ROOT / 'Assets/Angkot3D/Resources/Angkot3D/Fonts/Manrope-ExtraBold.ttf'), check_existing=True)
    c.body, c.size, c.align_x, c.resolution_u = word, height, 'CENTER', 2
    o = link(bpy.data.objects.new('letters', c))
    bpy.context.view_layer.update()
    e = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    me = e.to_mesh()
    assert len(me.polygons), 'no lettering'
    P = [Vector((side * (W(z + v.co.y) + .0035), y + side * v.co.x, z + v.co.y)) for v in me.vertices]
    for f in me.polygons:
        q = [P[i] for i in f.vertices]
        m.face(q if (q[1] - q[0]).cross(q[2] - q[0]).x * side > 0 else q[::-1], 'Black plastic')
    e.to_mesh_clear()
    bpy.data.objects.remove(o)


def dent(zone):
    c, axis, rad = {'Left': (Vector((-.86, -.80, .72)), Vector((1, 0, 0)), (.62, .34)), 'Right': (Vector((.86, -.70, .74)), Vector((-1, 0, 0)), (.62, .34)),
                    'Rear': (Vector((.18, -2.09, .74)), Vector((0, 1, 0)), (.52, .32)), 'Front': (Vector((-.30, 2.07, .66)), Vector((0, -1, 0)), (.55, .32))}[zone]
    side = 1 if axis.x else 0

    def f(p):
        near = (p - c).dot(axis)
        if near > .28:
            return Vector()
        u = (p[side] - c[side]) / rad[0]
        v = (p.z - c.z) / rad[1]
        g = math.exp(-1.6 * (u * u + v * v)) - math.exp(-1.6 * 2.9)
        if g <= 0:
            return Vector()
        crumple = noise.noise(Vector((p[side] * 7, p.z * 9, 3))) * .55 + noise.noise(Vector((p[side] * 17, p.z * 21, 9))) * .22
        return axis * (.125 * g * (1 + .8 * crumple))
    return f


def damage_keys(o):
    o.shape_key_add(name='Basis')
    base = [v.co.copy() for v in o.data.vertices]
    M = o.matrix_world.copy()
    for z in ('Front', 'Left', 'Right', 'Rear'):
        f = dent(z)
        d = [f(M @ p) for p in base]
        if max(v.length for v in d) < .004:
            continue
        k = o.shape_key_add(name='Collision damage ' + z)
        for i, v in enumerate(d):
            k.data[i].co = base[i] + v
        k.value = 0


def exterior(root):
    m = shell(lambda s, st, k: not in_door(s, st, k))
    # roof crown
    top = [S(st, Z[-1]) for st in range(NH)] + [S(-st, Z[-1]) for st in range(NH - 2, 0, -1)]
    lin = [S(st, Z[-1], .034) for st in range(NH)] + [S(-st, Z[-1], .034) for st in range(NH - 2, 0, -1)]
    rows, inside = [top], [lin]
    loop = lambda d, z: [Vector((*S(st, Z[-1], d).xy, z)) for st in range(NH)] + [Vector((*S(-st, Z[-1], d).xy, z)) for st in range(NH - 2, 0, -1)]
    for d, z in ((.012, 1.79), (.035, 1.822), (.075, 1.850), (.13, 1.870), (.21, 1.884), (.32, 1.893), (.46, 1.898), (.60, 1.900)):
        rows.append(loop(d, z))
        inside.append(loop(d + .034, z - .034))
    m.grid(rows, 'Angkot green', close=True, flip=True)
    m.face(rows[-1][::-1], 'Angkot green', smooth=True)
    m.grid(inside, 'Headliner', close=True)
    m.face(inside[-1], 'Headliner', smooth=True)
    # pressed ribs along the roof, rain gutter
    for x in (-.48, -.24, 0, .24, .48):
        h = 1.900 - .030 * (abs(x) / .5) ** 3
        m.tube([(x, 1.02, h - .016), (x, .98, h - .006), (x, -1.45, h - .006), (x, -1.50, h - .016)], .013, 'Angkot green', 8)
    for s in (-1, 1):
        g = [S(s * st, 1.752) + out(s * st, 1.752) * .010 for st in range(I_SIDE, I_RC + 1)]
        m.tube(g, .011, 'Angkot green', 6)
    glass = Mesh()
    for n in WIN:
        for s in (1, -1):
            if n == 'Mid' and s < 0:
                continue
            window(m, glass, n, s)
    # splashes of road dirt on the skirt
    for sts in ([-I_RC + (2 * I_RC) * 0 + i * (I_RC - I_SIDE + 5) / 60 for i in range(61)], [I_SIDE - 5 + i * (I_RC - I_SIDE + 5) / 60 for i in range(61)]):
        zs = [.26, .34, .42, .50, .58, .66]
        P = [[S(a, z) + out(a, z) * .003 for a in sts] for z in zs]
        ok = lambda i, j: None if any(math.hypot(P[a][b].y - y, P[a][b].z - WR - .01) < ARCH + .015 for y in (WB, -WB) for a in (i, i + 1) for b in (j, j + 1)) else 'Road dirt'
        dirt = Mesh()
        dirt.grid(P, ok, uv=lambda i, j: (j / 20, i / 5), flip=True)
        m.add(dirt, Matrix.Identity(4))
    # panel gaps, stripe borders, handles
    G = .008
    B, D0, D1 = I_Y + .3, DOOR_I[0], DOOR_I[1]
    for s in (1, -1):
        ribbon(m, [(s * (I_SIDE + .6), 1.07), (s * (I_SIDE + .55), .80)], G, 'Black plastic')
        ribbon(m, [(s * B, 1.68), (s * B, .36), (s * (I_Y - 3.2), .36)], G, 'Black plastic')
        ribbon(m, [(s * (I_SIDE + .4), 1.68), (s * B, 1.68)], G, 'Black plastic')
        m.tube([S(s * a, 1.030) + out(s * a, 1.030) * .001 for a in [I_SIDE + .8 + i * (I_RC + .8 - I_SIDE) / 40 for i in range(41)]], .007, 'Angkot green', 6)     # pressed crease
        for w in ('RearA', 'RearB') if s > 0 else ('RearA', 'RearB'):                     # sliding panes
            a = (WIN[w][0] + WIN[w][1]) / 2
            ribbon(m, [(s * a, 1.08), (s * a, 1.61)], .022, 'Black plastic', -.008)
            ribbon(m, [(s * (WIN[w][0] + .4), 1.10), (s * (WIN[w][1] - .4), 1.10)], .016, 'Black plastic', -.008)
        patch(m, *sorted((s * (I_Y - 1.7), s * (I_Y - .5))), .895, .945, 'Black plastic', .003, .5)
        h = [S(s * (I_Y - t), .925) + out(s * (I_Y - t), .925) * e for t, e in ((1.65, .006), (1.45, .030), (.75, .030), (.55, .006))]
        m.tube(h, .010, 'Chrome', 8)
    ribbon(m, [(D1 + 0, .36), (D1 + 0, 1.68), (D0, 1.68)], G, 'Black plastic')
    ribbon(m, [(-D1 - .1, .985), (-I_RC, .985)], .022, 'Steel', .005)                       # door rail
    e = I_RC + 4 + .45
    ribbon(m, [(e, .56), (e, 1.70), (NH - 1, 1.70)], G, 'Black plastic')
    ribbon(m, [(-e, .56), (-e, 1.70), (-NH + 1, 1.70)], G, 'Black plastic')
    ribbon(m, [(e, .56), (NH - 1, .56)], G, 'Black plastic')
    ribbon(m, [(-e, .56), (-NH + 1, .56)], G, 'Black plastic')
    # lettering on the sides, route sticker, plate and banner on the tailgate
    for s in (1, -1):
        letters(m, 'ANGKUTAN KOTA', s, -1.20, .885, .135)
        a, b = (iy(.27), iy(.06)) if s > 0 else (iy(-.42), iy(-.62))
        pts = [S(s * st, z) + out(s * st, z) * .005 for st, z in ((b, .865), (a, .865), (a, .975), (b, .975))]
        m.sign(pts if s > 0 else [pts[1], pts[0], pts[3], pts[2]], 'stiker')
    q = lambda x, z, d=.012: Vector((x, -R(z) - .012 - d, z))
    m.box((0, -R(.80) - .020, .80), (.66, .030, .235), 'Chrome')
    m.box((0, -R(.80) - .030, .80), (.60, .024, .190), 'Black plastic')
    y = -R(.80) - .046
    m.sign([Vector((x, y, z)) for x, z in ((-.24, .72), (.24, .72), (.24, .88), (-.24, .88))], 'plat')
    for x in (-.14, .14):                                # plate lamps
        m.box((x, y - .012, .905), (.07, .03, .018), 'Black plastic')
    m.tube([q(.0, .985, .02), q(.0, .985, .035), q(.13, .985, .035), q(.13, .985, .02)], .009, 'Black plastic', 6)       # tailgate handle
    m.tube([q(-.05, 1.045, .015), q(-.02, 1.06, .03), q(.42, 1.12, .012)], .006, 'Black plastic', 6)
    m.sign([q(-.40, 1.555, .004), q(.40, 1.555, .004), q(.40, 1.635, .004), q(-.40, 1.635, .004)], 'spanduk')
    m.sign([q(.30, 1.10, .004), q(.46, 1.10, .004), q(.46, 1.18, .004), q(.30, 1.18, .004)], 'stiker')
    # spoiler over the tailgate
    rows = [[Vector((x, y - .05 * (x / .70) ** 2 * -1, z - .035 * (x / .70) ** 2)) for x in (-.70 + 1.40 * i / 16 for i in range(17))] for y, z in ((-1.80, 1.880), (-1.92, 1.905), (-2.06, 1.900), (-2.085, 1.885), (-2.06, 1.870), (-1.90, 1.862))]
    m.grid(rows, 'Angkot green', flip=True)
    for i in (0, -1):
        m.face([w[i] for w in rows][::1 if i else -1], 'Angkot green')
    # wheel arch lips
    for s in (1, -1):
        for y in (WB, -WB):
            pts = []
            for i in range(25):
                a = math.radians(-6 + 192 * i / 24)
                z = WR + .01 + ARCH * math.sin(a)
                pts.append(Vector((s * (W(z) + .002), y + ARCH * math.cos(a), z)))
            m.tube([p for p in pts if p.z > .27], .021, 'Angkot blue', 8)
            f = Vector((s * .74, y - ARCH - .035, .20))
            m.box(f, (.20, .012, .22), 'Rubber', Matrix.Rotation(-.10, 3, 'X'))            # mud flap
            m.box(f + Vector((0, -.009, .02)), (.13, .004, .05), 'Kerb white', Matrix.Rotation(-.10, 3, 'X'))
            back = [p + Vector((-s * .26, 0, 0)) for p in pts]
            m.grid([pts, back], 'Trim', flip=s < 0)
            m.face([Vector((s * .60, y + ARCH * math.cos(t), WR + .01 + ARCH * math.sin(t))) for t in (math.pi * j / 14 for j in range(15))][::s], 'Trim')
    # bumpers
    for sts in ([-(I_ARC + 6.5) + i * (2 * I_ARC + 13) / 40 for i in range(41)], [I_RC - 1.5 + i * (NH - 1 - I_RC + 1.5) / 20 for i in range(21)] + [-(NH - 1) + i * (NH - 1 - I_RC + 1.5) / 20 for i in range(1, 21)]):
        rows = []
        for z, d in ((.215, .0), (.222, .050), (.245, .078), (.33, .088), (.44, .092), (.505, .088), (.545, .070), (.562, .035), (.566, .0)):
            rows.append([S(t, z) + out(t, .45) * d for t in sts])
        e1, e2 = rows[3][1] - rows[3][0], rows[4][0] - rows[3][0]
        m.grid(rows, 'Angkot blue', flip=e1.cross(e2).dot(out(sts[1], .45)) < 0)
        m.tube([S(t, .385) + out(t, .45) * .092 for t in sts[2:-2]], .007, 'Trim', 6)
        for i in (0, -1):
            m.face([r[i] for r in rows][::1 if i else -1], 'Angkot blue')
    # nose: grille, lamps, plate, badge line, wipers
    patch(m, -3.3, 3.3, .650, .830, 'Steel', .008, .08)
    for s in (1, -1):
        lo, hi = sorted((s * 2.6, s * (I_ARC + 1.2)))
        rows = [[S(lo + (hi - lo) * i / 8, z) + out(lo + (hi - lo) * i / 8, .45) * .096 for i in range(9)] for z in (.425, .495)]
        m.grid(rows, 'Indicator lamp', flip=(rows[0][1] - rows[0][0]).cross(rows[1][0] - rows[0][0]).dot(out(s * I_ARC, .45)) < 0)
    rows = [[S(t, z) + out(t, .45) * .094 for t in (-2.2, -1.1, 0, 1.1, 2.2)] for z in (.270, .335)]
    m.grid(rows, 'Black plastic', flip=True)
    ribbon(m, [(-(I_ARC + 2.4), 1.050), (I_ARC + 2.4, 1.050)], .030, 'Black plastic', .004)       # cowl under the windscreen
    for i in range(5):
        z = .680 + i * .030
        m.tube([S(t, z) + out(t, z) * .009 for t in (-3.1, -1.5, 0, 1.5, 3.1)], .0055, 'Trim', 6)
    for s in (1, -1):
        lo, hi = sorted((s * (I_ARC - .75), s * (I_ARC + 2.6)))
        patch(m, lo, hi, .625, .838, 'Black plastic', .006, .10)
        lo, hi = sorted((s * (I_ARC - .65), s * (I_ARC + 1.5)))
        patch(m, lo, hi, .640, .824, 'Chrome', .010, .12, bulge=.002)
        patch(m, lo + .10, hi - .10, .652, .812, 'Head lamp', .014, .12, bulge=.007)
        for i in range(1, 6):                            # fluted lens
            a = lo + .10 + (hi - lo - .20) * i / 6
            ribbon(m, [(a, .662), (a, .802)], .0035, 'Chrome', .0225)
        lo, hi = sorted((s * (I_ARC + 1.65), s * (I_ARC + 2.5)))
        patch(m, lo, hi, .640, .824, 'Indicator lamp', .012, .12, bulge=.004)
        # tail clusters
        a, b = sorted((s * (I_RC + .9), s * (I_RC + 5.05)))
        patch(m, a, b, .655, .960, 'Black plastic', .005, .08)
        a, b = sorted((s * (I_RC + 1.0), s * (I_RC + 4.95)))
        patch(m, a, b, .775, .950, 'Tail lamp', .014, .08, bulge=.005)
        e = I_RC + 2.7
        a, b = sorted((s * (I_RC + 1.0), s * e))
        patch(m, a, b, .665, .768, 'Indicator lamp', .014, .10, bulge=.005)
        a, b = sorted((s * e, s * (I_RC + 4.95)))
        patch(m, a, b, .665, .768, 'Lamp glass', .014, .10, bulge=.005)
        for z in (.818, .862, .906):                     # ribs of the lens
            ribbon(m, [(s * (I_RC + 1.15), z), (s * (I_RC + 4.8), z)], .004, 'Black plastic', .0205)
    y = F(.40) + .100
    m.sign([Vector((.23, y, .285)), Vector((-.23, y, .285)), Vector((-.23, y, .438)), Vector((.23, y, .438))], 'plat')
    for x0, x1 in ((.56, .02), (-.02, -.56)):
        a, b = Vector((x0, F(1.05) + .02, 1.055)), Vector((x1 + .03, F(1.13) + .012, 1.115))
        m.tube([a + Vector((0, .01, -.02)), (a + b) / 2 + Vector((0, .02, .01)), b], .006, 'Black plastic', 6)
        m.box((a + b) / 2 + Vector((0, .004, .03)), ((x0 - x1) * .96, .008, .014), 'Rubber', Matrix.Rotation(-.10 * (1 if x0 > x1 else -1), 3, 'Y'))
    # underbody, exhaust, step
    m.box((0, 0, .30), (1.30, 3.9, .06), 'Trim')
    m.box((0, 0, .24), (.9, 2.9, .08), 'Dark steel')
    m.tube([(-.5, -1.2, .24), (-.52, -2.0, .25), (-.52, -2.14, .24)], .022, 'Rust', 10)
    m.box((-.80, (DOOR[0] + DOOR[1]) / 2, .355), (.14, DOOR[0] - DOOR[1], .03), 'Steel')
    # mirrors
    for s in (1, -1):
        c = Vector((s * 1.01, 1.50, 1.14))
        m.tube([(s * .835, 1.50, 1.06), (s * .92, 1.52, 1.10), c + Vector((-s * .06, .03, 0))], [.016, .014, .012], 'Black plastic', 8)
        rows = []
        for yy, k in ((-.028, .97), (-.02, 1), (.03, .92), (.055, .55)):
            rows.append([c + Vector((.088 * k * math.copysign(abs(math.cos(a)) ** .6, math.cos(a)), yy, .125 * k * math.copysign(abs(math.sin(a)) ** .6, math.sin(a)))) for a in (2 * math.pi * i / 20 for i in range(20))])
        m.grid(rows, 'Black plastic', close=True)
        m.face(rows[-1], 'Black plastic')
        m.face(rows[0][::-1], 'Black plastic')
        g = Mesh()
        g.face([Vector((.078 * math.copysign(abs(math.cos(a)) ** .6, math.cos(a)), 0, .115 * math.copysign(abs(math.sin(a)) ** .6, math.sin(a)))) for a in (2 * math.pi * i / 20 for i in range(20))], 'Mirror',
               [(.5 - .5 * math.copysign(abs(math.cos(a)) ** .6, math.cos(a)), .5 + .5 * math.copysign(abs(math.sin(a)) ** .6, math.sin(a))) for a in (2 * math.pi * i / 20 for i in range(20))])
        o = g.object('ANGKOT_Mirror_' + ('R' if s > 0 else 'L'), root, loc=c + Vector((0, -.0295, 0)))
        o.rotation_euler.z = s * -.20 if s > 0 else .34
    # banner in the windscreen, red number box on the roof
    n = 8
    top = lambda t, z, d: S(t, z) + out(t, z) * d
    for i in range(n):
        a, b = 2.6 - 5.2 * i / n, 2.6 - 5.2 * (i + 1) / n
        u0, v0, u1, v1, _ = SIGNS['spanduk']
        x, y = u0 + (u1 - u0) * i / n, u0 + (u1 - u0) * (i + 1) / n
        m.face([top(a, 1.642, .004), top(b, 1.642, .004), top(b, 1.694, .004), top(a, 1.694, .004)], 'Signs', [(x, v0), (y, v0), (y, v1), (x, v1)])
        a, b = 6.6 - 13.2 * i / n, 6.6 - 13.2 * (i + 1) / n             # dark sun strip on the inside
        m.face([top(b, 1.642, -.024), top(a, 1.642, -.024), top(a, 1.694, -.024), top(b, 1.694, -.024)], 'Black plastic')
    box = [[Vector((sx * w, 1.02 + sy * d, z)) for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))] for w, d, z in ((.20, .085, 1.888), (.20, .085, 1.915), (.150, .050, 2.035), (.140, .042, 2.042))]
    m.grid(box, 'Paint Red', close=True, smooth=False)
    m.face(box[-1], 'Paint Red')
    for sy in (1, -1):
        P = lambda x, t: Vector((x * sy * -1, 1.02 + sy * (.085 + (.050 - .085) * t + .003), 1.915 + .12 * t))
        m.sign([P(-.10, .08), P(.10, .08), P(.10, .92), P(-.10, .92)], 'atap')
    o = m.object('ANGKOT_Body', root)
    soft(o, 42)
    damage_keys(o)
    glass.object('ANGKOT_Glass', root)

    def lamps(name, items):
        q = Mesh()
        for a in items:
            patch(q, *a)
        return q.object(name, root)
    sg = lambda s, a, b: sorted((s * a, s * b))
    lamps('Lamp_Head', [(*sg(s, I_ARC - .40, I_ARC + 1.25), .668, .796, 'Head lamp on', .024, .15) for s in (1, -1)])
    lamps('Lamp_Tail', [(*sg(s, I_RC + 1.5, I_RC + 4.6), .795, .930, 'Tail glow', .022, .3) for s in (1, -1)])
    lamps('Lamp_Brake', [(*sg(s, I_RC + 1.2, I_RC + 4.8), .782, .943, 'Brake lamp on', .024, .3) for s in (1, -1)])
    lamps('Lamp_Reverse', [(*sg(s, I_RC + 2.9, I_RC + 4.8), .672, .760, 'Reverse lamp on', .022, .3) for s in (1, -1)])
    for s, n in ((1, 'Right'), (-1, 'Left')):
        lamps('Lamp_Signal_' + n, [(*sg(s, I_ARC + 1.75, I_ARC + 2.4), .655, .805, 'Indicator on', .024, .35), (*sg(s, I_RC + 1.1, I_RC + 2.6), .672, .760, 'Indicator on', .024, .2)])
    # scratches on top of the dents
    for name, a, b, z0, z1 in (('DamageSide_Left', -iy(-1.55), -iy(-.35), .50, .99), ('DamageSide_Right', iy(-.25), iy(-1.45), .50, .99)):
        q = Mesh()
        rows = [[shape(S(a + (b - a) * i / 20, z0 + (z1 - z0) * j / 8)) + out(a + (b - a) * i / 20, z0 + (z1 - z0) * j / 8) * .004 for i in range(21)] for j in range(9)]
        q.grid(rows, 'Scratch', uv=lambda i, j: (j / 20, i / 8), flip=False)
        o = q.object(name, root)
        damage_keys(o)
    for name, s, f, x0, x1 in (('DamageRear_Scratch', -1, R, -.35, .60), ('DamageFront_Scratch', 1, F, -.60, .30)):
        q = Mesh()
        rows = [[Vector((x0 + (x1 - x0) * i / 16, s * (f(.56 + .36 * j / 8) + (.018 if s < 0 else -.02 * (abs(x0 + (x1 - x0) * i / 16) / .6) ** 2 + .008)), .56 + .36 * j / 8)) for i in range(17)] for j in range(9)]
        q.grid(rows, 'Scratch', uv=lambda i, j: (j / 16, i / 8), flip=s > 0)
        o = q.object(name, root)
        damage_keys(o)


def sliding_door(root):
    c = Vector((-.86, (DOOR[0] + DOOR[1]) / 2, 0))
    m = shell(lambda s, st, k: in_door(s, st, k))
    glass = Mesh()
    window(m, glass, 'Mid', -1)
    ribbon(m, [(-DOOR_I[0], 1.035), (-DOOR_I[1], 1.035)], .016, 'Black plastic', .006)
    a = -DOOR_I[0] - .5
    patch(m, a - 2.0, a - .4, .895, .945, 'Black plastic', .003, .5)
    m.tube([S(a - t, .925) + out(a - t, .925) * e for t, e in ((.5, .006), (.75, .032), (1.65, .032), (1.9, .006))], .011, 'Chrome', 8)
    m.tube([S(-DOOR_I[1] + .6, .80, .05), S(-DOOR_I[1] + .6, .82, .09), S(-DOOR_I[1] + .6, 1.02, .09), S(-DOOR_I[1] + .6, 1.04, .05)], .011, 'Steel', 8)
    o = m.object('ANGKOT_SlidingDoor')
    g = glass.object('DoorGlass')
    for x in (o, g):
        x.data.transform(Matrix.Translation(-c))
    o.location, o.parent = c, root
    g.parent = o
    soft(o, 42)


def wheels(root):
    for y, a in ((WB, 'F'), (-WB, 'R')):
        for s, b in ((1, 'R'), (-1, 'L')):
            m = Mesh()
            r, w = WR, .085
            m.lathe((0, 0, 0), (s, 0, 0), [(-w, r * .66), (-w * 1.06, r * .84), (-w * .86, r * .97), (-w * .55, r), (-w * .12, r), (-w * .10, r * .975), (w * .10, r * .975), (w * .12, r), (w * .55, r), (w * .86, r * .97), (w * 1.06, r * .84), (w * .92, r * .70), (w * .82, r * .665)], 'Rubber', 40)
            # white-painted steel rim with vent holes and a cap, common on old angkots
            m.lathe((0, 0, 0), (s, 0, 0), [(w * .82, r * .67), (w * .94, r * .655), (w * .84, r * .61), (w * .30, r * .57), (w * .28, r * .46), (w * .66, r * .36), (w * .62, r * .20), (w * .62, r * .19)], 'Alloy', 40)
            m.lathe((0, 0, 0), (s, 0, 0), [(w * .55, r * .22), (w * .98, r * .20), (w * 1.05, r * .12), (w * 1.06, 0)], 'Chrome', 24)
            m.lathe((0, 0, 0), (s, 0, 0), [(-w * .8, r * .66), (-w * .8, 0)], 'Dark steel', 24)
            for k in range(8):
                t = 2 * math.pi * k / 8
                c = Vector((s * w * .42, r * .47 * math.cos(t), r * .47 * math.sin(t)))
                m.ellipsoid(c, (.010, .022, .022), 'Trim', 10, 6)
            for k in range(5):
                t = 2 * math.pi * k / 5
                m.lathe((s * w * .62, r * .285 * math.cos(t), r * .285 * math.sin(t)), (s, 0, 0), [(0, .011), (.016, .011), (.02, .006), (.02, 0)], 'Steel', 8)
            o = m.object(f'ANGKOT_Wheel_{a}{b}', root, loc=(s * .745, y, r))


def cushion(m, c, s, mat, rot=None, seams=0):
    """Soft box: rounded superellipse in every section."""
    R3 = rot or Matrix.Identity(3)
    rows = []
    for i in range(9):
        t = -1 + 2 * i / 8
        k = (1 - abs(t) ** 5) ** (1 / 5) if abs(t) < 1 else .55
        k = max(k, .72)
        rows.append([Vector(c) + R3 @ Vector((s[0] / 2 * t, s[1] / 2 * k * math.copysign(abs(math.cos(a)) ** .5, math.cos(a)), s[2] / 2 * k * math.copysign(abs(math.sin(a)) ** .55, math.sin(a)) + (.012 * math.cos(t * 9) if math.sin(a) > .3 and seams else 0))) for a in (2 * math.pi * j / 20 for j in range(20))])
    m.grid(rows, mat, close=True, flip=True)
    m.face(rows[0], mat)
    m.face(rows[-1][::-1], mat)


def cabin(root):
    m = Mesh()
    m.box((0, -.40, .405), (1.60, 3.10, .03), 'Floor mat')
    m.box((0, 1.40, .405), (1.55, 1.0, .03), 'Floor mat')
    for s in (1, -1):
        m.box((s * .69, WB, .52), (.24, .76, .27), 'Angkot green inside')
        m.box((s * .69, -WB, .52), (.24, .76, .27), 'Angkot green inside')
    # engine hump and front seats
    m.box((0, .62, .53), (1.46, .62, .24), 'Dash')
    for x in (SX, -.40):
        cushion(m, (x, .66, .70), (.56, .52, .15), 'Vinyl', seams=1)
        cushion(m, (x, .36, 1.00), (.54, .13, .60), 'Vinyl', Matrix.Rotation(.14, 3, 'X'))
        m.box((x, .43, .99), (.30, .012, .42), 'Vinyl accent', Matrix.Rotation(.14, 3, 'X'))
        cushion(m, (x, .30, 1.36), (.28, .10, .15), 'Vinyl', Matrix.Rotation(.10, 3, 'X'))
    # two benches along the sides
    for x, n, y0 in ((.56, 5, -1.72), (-.56, 4, -1.72)):
        L = n * .40
        mid = y0 - .20 + L / 2
        m.box((x * 1.05, mid, .56), (.36, L - .06, .28), 'Angkot green inside')
        cushion(m, (x, mid, .755), (.44, L, .12), 'Vinyl')
        for i in range(1, n):
            m.box((x, y0 - .20 + .40 * i, .817), (.42, .008, .006), 'Black plastic')
        cushion(m, (x * 1.36, mid, .98), (.07, L, .30), 'Vinyl')
    # grab rails and straps, roof lamp
    for x in (-.30, .30):
        m.tube([(x, -1.85, 1.80), (x, -1.83, 1.70), (x, .10, 1.70), (x, .12, 1.80)], .013, 'Steel', 8)
    m.lathe((0, -.75, 1.856), (0, 0, -1), [(0, .09), (.014, .09), (.02, .07)], 'Black plastic', 20)
    m.lathe((0, -.75, 1.838), (0, 0, -1), [(0, .068), (.010, .055), (.012, 0)], 'Cabin lamp', 20)
    # tariff note and jerry can
    m.box((-.70, -2.0 + .06, .56), (.16, .10, .26), 'Pump red')
    o = m.object('ANGKOT_Cabin', root)
    soft(o, 40)
    seats = [(-.40, .60, .78, 0)] + [(.55, -1.72 + .40 * i, .815, 90) for i in range(5)] + [(-.55, -1.72 + .40 * i, .815, -90) for i in range(4)]
    for i, (x, y, z, yaw) in enumerate(seats):
        e = empty('PassengerSeat_%02d' % (i + 1), (x, y, z), root)
        e.rotation_euler.z = math.radians(yaw)       # faces the aisle; 0 looks forward
    empty('DriverSeat', (SX, .60, .78), root)
    empty('EyePoint', (SX, .80, 1.385), root)
    empty('DoorStep', (-1.25, (DOOR[0] + DOOR[1]) / 2, 0), root)


DIAL = Matrix.Rotation(math.radians(66), 3, 'X')         # dials lean back toward the driver's eye


def cockpit(root):
    m = Mesh()
    # dash: profile in (y, z) swept across the car, with a hood in front of the driver
    prof = [(1.88, 1.035), (1.80, 1.062), (1.66, 1.068), (1.54, 1.060), (1.475, 1.035), (1.455, 1.000), (1.462, .94), (1.485, .86), (1.50, .78), (1.53, .71), (1.62, .66), (1.86, .64)]
    xs = [-.82 + 1.64 * i / 60 for i in range(61)]
    rows = []
    for y, z in prof:
        row = []
        for x in xs:
            t = max(0, 1 - (abs(x - SX) / .27) ** 4)
            h = t ** .5
            top = max(0, min(1, (z - .98) / .06))
            e = .03 * max(0, abs(x) / .82) ** 6
            row.append(Vector((x, y + e - .055 * h * top * (y < 1.7), z + .070 * h * top * (1.40 < y < 1.70))))
        rows.append(row)
    m.grid(rows, lambda i, j: 'Dash' if i < 5 else 'Dash light', flip=False)
    o = m.object('ANGKOT_Dashboard', root)
    fix_normals(o)
    m = Mesh()
    # instrument panel under the hood
    c = Vector((SX, 1.418, 1.030))
    Q = lambda x, y, z: c + DIAL @ Vector((x, y, z))
    rows = []
    for k, z in ((1.0, -.05), (1.0, .000), (.97, .006), (.955, -.004)):
        rows.append([Q(.205 * k * math.copysign(abs(math.cos(a)) ** .35, math.cos(a)), .078 * k * math.copysign(abs(math.sin(a)) ** .35, math.sin(a)), z) for a in (2 * math.pi * j / 48 for j in range(48))])
    m.grid(rows, 'Black plastic', close=True)
    m.face(rows[-1], 'Dash')
    for x, r, mat in ((-.085, .066, 'Dial speed'), (.085, .058, 'Dial fuel')):
        m.lathe(Q(x, 0, -.004), DIAL @ Vector((0, 0, 1)), [(0, r * 1.10), (.016, r * 1.10), (.019, r * 1.05), (.014, r), (.004, r * .98)], 'Chrome', 40)
        ring = [(math.cos(a), math.sin(a)) for a in (2 * math.pi * j / 40 for j in range(40))]
        m.face([Q(x + r * u, r * v, .002) for u, v in ring], mat, [(.5 + u / 2, .5 + v / 2) for u, v in ring])
    m.object('ANGKOT_Instruments', root)
    for n, x, r in (('Analog speed needle', -.085, .050), ('Analog fuel needle', .085, .044)):
        g = Mesh()                           # rest pose points straight up on the dial
        a, b = DIAL @ Vector((-.0028, -.010, .0)), DIAL @ Vector((.0028, -.010, .0))
        t = DIAL @ Vector((0, r, 0))
        up = DIAL @ Vector((0, 0, .0025))
        g.grid([[a, a + up, b + up, b], [t - (b - a) * .15, t + up - (b - a) * .15, t + up + (b - a) * .15, t + (b - a) * .15]], 'Needle', smooth=False, flip=True)
        g.lathe((0, 0, 0), DIAL @ Vector((0, 0, 1)), [(-.002, .009), (.006, .009), (.008, .006), (.008, 0)], 'Black plastic', 16)
        g.object(n, root, loc=Q(x, 0, .008))
    for s, n in ((1, 'Right'), (-1, 'Left')):       # signal telltales between the dials
        g = Mesh()
        x = s * .012
        g.face([Q(x + s * d, y, .004) for d, y in ((0, .032), (0, .044), (.010, .038))][::s], 'Tell green')
        g.object('Tell_Signal_' + n, root)
    # air vents, radio, switches, glove box
    m = Mesh()
    face = lambda x, z, d=0.0: Vector((x, 1.462 + (.94 - z) * .28 - d, z))
    for x in (-.70, -.10, .10, .70):
        w, h = .15 if abs(x) > .5 else .15, .075
        cz = .955
        m.box(face(x, cz, .004), (w + .02, .02, h + .02), 'Black plastic')
        for k in range(5):
            m.box(face(x, cz - h / 2 + h * (k + .5) / 5, .016), (w, .016, .004), 'Dash light', Matrix.Rotation(-.5, 3, 'X'))
        m.box(face(x, cz, .022), (.010, .010, h * .9), 'Chrome')
    m.box(face(0, .845, .004), (.215, .03, .075), 'Black plastic')
    m.box(face(0, .853, .020), (.120, .004, .034), 'Radio glow')
    for s in (-1, 1):
        m.lathe(face(s * .085, .845, .018), (0, -1, 0), [(0, .017), (.018, .015), (.020, 0)], 'Chrome', 20)
    for k in range(5):
        m.box(face(-.045 + k * .0225, .822, .020), (.016, .006, .010), 'Dash')
    m.box(face(0, .765, .004), (.20, .02, .05), 'Trim')
    m.box(face(-.47, .815, .003), (.36, .012, .13), 'Dash')
    m.box(face(-.47, .862, .012), (.07, .014, .016), 'Chrome')
    m.box((-.35, 1.62, 1.078), (.24, .15, .012), 'Dash light')        # coin tray
    for i, (x, y) in enumerate(((-.41, 1.60), (-.36, 1.64), (-.30, 1.61), (-.33, 1.66))):
        m.lathe((x, y, 1.085), (0, 0, 1), [(0, .012), (.003, .012), (.003, 0)], 'Alloy', 14)
    m.box((-.05, 1.66, 1.079), (.13, .07, .008), 'Cloth White', Matrix.Rotation(.3, 3, 'Z'))
    # column stalks, gear lever, handbrake, pedals
    col = Vector((SX, 1.40, .90))
    hub = Vector((SX, 1.165, 1.05))
    m.tube([col, hub + Vector((0, .05, -.02))], [.045, .038], 'Black plastic', 16)
    for s in (-1, 1):
        a = hub + Vector((s * .03, .055, -.01))
        m.tube([a, a + Vector((s * .09, .01, .025)), a + Vector((s * .135, 0, .035))], [.009, .008, .010], 'Black plastic', 8)
    m.tube([(.02, 1.12, .55), (.02, 1.08, .74), (.02, 1.06, .85)], [.014, .010, .009], 'Steel', 10)
    m.ellipsoid((.02, 1.058, .875), (.026, .026, .032), 'Black plastic', 16, 10)
    m.lathe((.02, 1.12, .53), (0, 0, 1), [(0, .075), (.05, .055), (.09, .018)], 'Rubber', 20)
    m.tube([(.10, .90, .66), (.10, 1.03, .72)], [.013, .017], 'Black plastic', 10)
    for x in (.24, .36, .47):
        m.box((x, 1.56, .52), (.055, .012, .08), 'Rubber', Matrix.Rotation(-.5, 3, 'X'))
        m.tube([(x, 1.57, .54), (x, 1.66, .68)], .008, 'Steel', 6)
    # sun visors, header trim, A pillar trims, door cards with winder
    for x in (SX, -.36):
        cushion(m, (x, 1.30, 1.735), (.50, .17, .028), 'Headliner', Matrix.Rotation(-.42, 3, 'X'))
    for s in (1, -1):
        rows = []
        for k in range(9):
            z = 1.06 + .68 * k / 8
            a, b = S(s * (I_ARC + 3.1), z, .038), S(s * (I_SIDE + .95), z, .038)
            mid = (a + b) / 2 + Vector((-s * .030, -.030, 0))
            rows.append([a, mid, b])
        m.grid(rows, 'Dash light', flip=s > 0)
        x = s * .812
        rows = [[Vector((s * (W(z) - .040 - t), y, z)) for y in (1.66, 1.2, .90, .54)] for z, t in ((.46, 0), (.50, .012), (.70, .014), (.72, .045), (.76, .045), (.78, .014), (.98, .012), (1.045, .0))]
        m.grid(rows, 'Dash light', flip=s < 0)
        m.lathe((x - s * .02, 1.30, .86), (-s, 0, 0), [(0, .022), (.02, .018), (.02, 0)], 'Chrome', 16)
        m.tube([(x - s * .035, 1.30, .86), (x - s * .045, 1.22, .89), (x - s * .07, 1.22, .89)], .008, 'Chrome', 8)
    # inside mirror housing
    mc = Vector((.185, 1.40, 1.605))
    m.tube([(.12, 1.44, 1.745), mc + Vector((0, .03, .02))], .008, 'Black plastic', 8)
    rows = []
    MR = Matrix.Rotation(math.radians(-20), 3, 'Z') @ Matrix.Rotation(math.radians(8), 3, 'X')
    oval = lambda k: [(.128 * k * math.copysign(abs(math.cos(a)) ** .55, math.cos(a)), .036 * k * math.copysign(abs(math.sin(a)) ** .7, math.sin(a))) for a in (2 * math.pi * j / 32 for j in range(32))]
    for y, k in ((-.006, 1), (.004, 1.04), (.020, .9), (.026, .4)):
        rows.append([mc + MR @ Vector((u, y, v)) for u, v in oval(k)])
    m.grid(rows, 'Black plastic', close=True)
    m.face(rows[-1], 'Black plastic')
    m.face(rows[0][::-1], 'Black plastic')
    o = m.object('ANGKOT_Cockpit', root)
    soft(o, 40)
    g = Mesh()
    g.face([Vector((u * .94, 0, v * .90)) for u, v in oval(1)], 'Mirror', [(.5 - u / .256, .5 + v / .072) for u, v in oval(1)])
    q = g.object('ANGKOT_Mirror_Inside', root, loc=mc + MR @ Vector((0, -.0075, 0)))
    q.rotation_euler = MR.to_euler()
    # charm: beads and a small tassel, swings with the car
    g = Mesh()
    for k in range(9):
        g.ellipsoid((0, 0, -.018 - k * .013), (.0055, .0055, .0055), 'Angkot cream' if k % 3 else 'Pump red', 10, 6)
    g.lathe((0, 0, -.135), (0, 0, -1), [(0, .004), (.012, .011), (.03, .009), (.085, .014)], 'Vinyl accent', 14)
    g.object('ANGKOT_Charm', root, loc=mc + Vector((.0, .012, -.035)))
    # steering wheel, turns about its own column axis (local Z before the tilt is applied to the mesh)
    ax = Vector((0, -math.sin(math.radians(58)), math.cos(math.radians(58)) + .0)).normalized()
    B = ax.to_track_quat('Z', 'Y').to_matrix()
    if (B @ Vector((0, 1, 0))).z < 0:
        B = B @ Matrix.Rotation(math.pi, 3, 'Z')
    g = Mesh()
    P = lambda a, r, h=0: B @ Vector((r * math.cos(a), r * math.sin(a), h))
    rim, tb = .182, .0135
    rows = [[P(a, rim + (tb + .0012 * math.cos(a * 60)) * math.cos(b), tb * math.sin(b)) for b in (2 * math.pi * j / 12 for j in range(12))] for a in (2 * math.pi * i / 72 for i in range(73))]
    g.grid(rows, 'Wheel rim leather', close=True)
    for a, w in ((90, 11), (28, 4), (152, 4), (270, 7)):                          # bright grip bands
        rows = [[P(math.radians(a - w + 2 * w * i / 8), rim + (tb + .0022) * math.cos(b), (tb + .0022) * math.sin(b)) for b in (2 * math.pi * j / 12 for j in range(12))] for i in range(9)]
        g.grid(rows, 'Grip band', close=True)
    for a in (math.radians(200), math.radians(340), math.radians(270)):
        rows = []
        for r, w, h in ((.03, .030, -.030), (.08, .022, -.022), (.14, .016, -.010), (.176, .018, -.002)):
            t = B @ Vector((-math.sin(a), math.cos(a), 0))
            nn = B @ Vector((0, 0, 1))
            p = P(a, r, h)
            rows.append([p - t * w - nn * .004, p - t * w * .7 + nn * .005, p + t * w * .7 + nn * .005, p + t * w - nn * .004])
        g.grid(rows, 'Steel', close=True, flip=True)
    g.lathe((0, 0, 0), B @ Vector((0, 0, 1)), [(-.05, .050), (-.030, .062), (-.012, .060), (-.004, .045), (-.002, 0)], 'Dash light', 32)
    g.lathe(P(0, 0, -.002), B @ Vector((0, 0, 1)), [(0, .022), (.002, .020), (.0025, 0)], 'Angkot green', 24)
    o = g.object('ANGKOT_SteeringWheel', root, loc=hub)
    fix_normals(o)
    empty('SteeringAxis', hub + (B @ Vector((0, 0, 1))) * .2, root)
    return hub, B, rim


def swap_sign(o, a, b):
    """Moves the texture of one sign to another of the same shape."""
    uv, p, q = o.data.uv_layers[0].data, SIGNS[a], SIGNS[b]
    signs = [i for i, slot in enumerate(o.material_slots) if slot.material.name == 'Signs']
    for f in o.data.polygons:
        if f.material_index in signs and all(p[0] - .001 < uv[i].uv.x < p[2] + .001 and p[1] - .001 < uv[i].uv.y < p[3] + .001 for i in f.loop_indices):
            for i in f.loop_indices:
                uv[i].uv = uv[i].uv.x - p[0] + q[0], uv[i].uv.y - p[1] + q[1]


def arms(root, hub, B, rim):
    """Driver's forearms and hands. Shape keys hold the rim while the wheel turns 60 degrees each way."""
    from human import dress_poses
    meshes = []
    for key, deg in (('Basis', 0), ('SteerLeft30', 30), ('SteerLeft60', 60), ('SteerRight30', -30), ('SteerRight60', -60)):
        hands = {}
        for side, a0 in (('R', 18), ('L', 162)):           # the driver's right hand is at +x here
            a = math.radians(a0 + deg)
            rimp = hub + B @ Vector((rim * math.cos(a), rim * math.sin(a), 0))
            radial = B @ Vector((math.cos(a), math.sin(a), 0))
            tang = B @ Vector((-math.sin(a), math.cos(a), 0)) * (1 if side == 'R' else -1)
            n = B @ Vector((0, 0, 1))
            hands[side] = (rimp, radial, tang, n)
        meshes.append((key, hands))
    dress_poses(root, meshes, hub)


if __name__ == '__main__':
    root = empty('ANGKOT_PlayerVehicle')
    exterior(root)
    sliding_door(root)
    wheels(root)
    cabin(root)
    hub, B, rim = cockpit(root)
    arms(root, hub, B, rim)
    bpy.context.view_layer.update()
    export('Angkot', [root])
    bpy.ops.wm.save_as_mainfile(filepath='/tmp/angkot.blend')
    # the other angkots in traffic: same shell, one mesh, a third of the triangles
    keep = [o for o in root.children_recursive if o.type == 'MESH' and (o.name.startswith(('ANGKOT_Body', 'ANGKOT_Glass', 'ANGKOT_SlidingDoor', 'DoorGlass', 'ANGKOT_Wheel_', 'ANGKOT_Cabin', 'Lamp_Tail')))]
    for o in keep:
        o.shape_key_clear() if o.data.shape_keys else None
        M = o.matrix_world.copy()
        o.parent = None
        o.data.transform(M)
        o.matrix_world = Matrix.Identity(4)
    one = join(keep, 'Car_Angkot_Mesh')
    swap_sign(one, 'plat', 'plat_angkot')
    d = one.modifiers.new('d', 'DECIMATE')
    d.ratio = .32
    bpy.context.view_layer.objects.active = one
    bpy.ops.object.modifier_apply(modifier='d')
    npc = empty('Car_Angkot')
    one.parent = npc
    export('Car_Angkot', [npc])
    # route 02 has an orange skirt and its own number
    for slot in one.material_slots:
        if slot.material.name == 'Angkot blue':
            slot.material = material('Angkot orange')
    for a, b in (('spanduk', 'spanduk02'), ('atap', 'atap02'), ('stiker', 'stiker02'), ('plat_angkot', 'plat_angkot02')):
        swap_sign(one, a, b)
    npc.name = 'Car_Angkot_02'
    export('Car_Angkot_02', [npc])
