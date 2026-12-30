"""Poses the CC0 MakeHuman base mesh and dresses it by body region. No real person's likeness.

Poses are written facing -Y with the left hand at +X; `person` turns the finished mesh to the map frame.
Every pose becomes a shape key, so the game needs no skeleton."""
import json, math, os
import numpy as np
from mathutils import Matrix, Vector
from common import *

SRC = os.environ.get('ANGKOT_SOURCES', '/tmp/src') + '/mh'
_cache, EYES = {}, {}


def read_obj():
    v, faces, group = [], [], ''
    for line in open(SRC + '/base.obj'):
        if line.startswith('v '):
            v.append([float(x) for x in line.split()[1:4]])
        elif line.startswith('g '):
            group = line[2:].strip()
        elif line.startswith('f '):
            faces.append((group, [int(p.split('/')[0]) - 1 for p in line.split()[1:]]))
    return np.array(v), faces


def target(name, v, w):
    for line in open(f'{SRC}/{name}.target'):
        if line[:1].isdigit():
            i, x, y, z = line.split()
            v[int(i)] += w * np.array((float(x), float(y), float(z)))


def base(sex):
    if sex in _cache:
        return _cache[sex]
    v, faces = read_obj()
    target(f'asian-{sex}-young', v, 1)
    target(f'universal-{sex}-young-averagemuscle-averageweight', v, 1)
    v = np.stack([v[:, 0], -v[:, 2], v[:, 1]], 1)     # Z up, facing -Y
    body = sorted({i for g, f in faces if g == 'body' for i in f})
    lo, hi = v[body, 2].min(), v[body, 2].max()
    s = (1.70 if sex == 'male' else 1.60) / (hi - lo)
    v = (v - (0, 0, lo)) * s
    v[sorted({i for g, f in faces if g.startswith('helper') and 'eye' in g and 'lash' not in g for i in f}), 1] += .0015     # the ball stays behind the lids
    teeth = sorted({i for g, f in faces if g == 'helper-upper-teeth' for i in f})
    v[teeth] = v[teeth] * (.62, 1, 1) - (0, .0080, .0062)      # in front of the lining of the mouth, not through the cheeks
    sk = json.load(open(SRC + '/default.mhskel'))
    J = {k: v[i].mean(0) for k, i in sk['joints'].items()}
    bones = {k: (b['parent'], J[b['head']], J[b['tail']]) for k, b in sk['bones'].items()}
    W = json.load(open(SRC + '/default_weights.mhw'))['weights']
    _cache[sex] = (v, faces, bones, W)
    return _cache[sex]


def align(a, b):
    return np.array(Vector(a).rotation_difference(Vector(b)).to_matrix())


def frame(d, n):
    d = np.array(d, float) / np.linalg.norm(d)
    n = np.array(n, float) - d * np.dot(n, d)
    n /= np.linalg.norm(n)
    return np.stack([d, n, np.cross(d, n)], 1)


def ik(root, a, b, goal, pole):
    root, goal = np.array(root), np.array(goal, float)
    d = goal - root
    L = min(np.linalg.norm(d), (a + b) * .999)
    u = d / np.linalg.norm(d)
    x = (a * a - b * b + L * L) / (2 * L)
    h = math.sqrt(max(0, a * a - x * x))
    p = np.array(pole, float)
    p -= u * p.dot(u)
    p /= np.linalg.norm(p)
    return root + u * x + p * h, root + u * L


def marks(bones):
    """Heights of the mouth and the brows on the rest pose."""
    eye = bones['eye.L'][1]
    return bones['oris01'][2][2] + .002, eye[2] + .021, eye[0]


def units(sex):
    """The face muscles of MakeHuman (CC0), in the size and axes of our body."""
    v, faces, _, _ = base(sex)
    if sex not in _units:
        raw, _ = read_obj()
        target(f'asian-{sex}-young', raw, 1)
        target(f'universal-{sex}-young-averagemuscle-averageweight', raw, 1)
        body = sorted({i for g, f in faces if g == 'body' for i in f})
        s = (1.70 if sex == 'male' else 1.60) / (raw[body, 1].max() - raw[body, 1].min())

        def load(*names):
            d = np.zeros_like(raw)
            for n in names:
                target('face/' + n, d, 1)
            return np.stack([d[:, 0], -d[:, 2], d[:, 1]], 1) * s
        both = lambda n: load(n % 'left', n % 'right')
        _units[sex] = dict(
            smile=load('mouth-corner-puller'), glum=load('mouth-depression'), open=load('mouth-open'), wide=load('mouth-retraction'), show=load('mouth-parling'),
            shut=both('eye-%s-closure'), slit=both('eye-%s-slit'), stare=both('eye-%s-opened-up'),
            down=both('eyebrows-%s-down'), up=both('eyebrows-%s-up'), inner=both('eyebrows-%s-inner-up'), sneer=both('nose-%s-elevation') + load('nose-compression'))
    return _units[sex]


_units = {}


def expression(v, sex, open=0, smile=0, raised=0, frown=0, worry=0, blink=0, teeth=0):
    """How far every vertex of the face moves. All values 0 to 1, smile also down to -1. A little stronger than in life, because a phone is small."""
    if not (open or smile or raised or frown or worry or blink or teeth):
        return np.zeros_like(v)
    u = units(sex)
    good, bad = max(0, smile), max(0, -smile)
    return (u['smile'] * good * 1.15 + u['slit'] * (good * .35 + frown * .55) + u['show'] * max(teeth, good * .5) + u['glum'] * bad * 1.1 + u['open'] * open * .9 + u['wide'] * worry * .7
            + u['shut'] * blink + u['stare'] * raised * 1.1 + u['up'] * raised * 1.2 + u['inner'] * worry * 1.5 + u['down'] * frown * 1.6 + u['sneer'] * frown * .8)


_brows = {}


def brows(sex):
    """Two bands over the eyes, each corner held by one face of the skin: (face, weights)."""
    if sex in _brows:
        return _brows[sex]
    from mathutils.bvhtree import BVHTree
    from mathutils.interpolate import poly_3d_calc
    v, faces, bones, _ = base(sex)
    skin = [f for g, f in faces if g == 'body']
    tree = BVHTree.FromPolygons([Vector(p) for p in v], skin)
    _, brow, eye = marks(bones)
    hold, quads, n = [], [], 6
    thick = .0034 if sex == 'male' else .0024
    for s in (1, -1):
        for i in range(n + 1):
            t = i / n
            x, z = eye - .017 + .040 * t, brow - .0035 + .0075 * math.sin(math.pi * min(1, t * 1.15) * .72) - .004 * max(0, t - .7) / .3
            w = thick * (1 - .75 * max(0, t - .35) / .65)
            for d in (w, -w):
                hit, _, f, _ = tree.ray_cast(Vector((s * x, -.3, z + d)), Vector((0, 1, 0)))
                hold.append((skin[f], poly_3d_calc([Vector(v[k]) for k in skin[f]], hit)))
        a = len(hold) - 2 * (n + 1)
        quads += [[a + 2 * i, a + 2 * i + 1, a + 2 * i + 3, a + 2 * i + 2][::s] for i in range(n)]
    _brows[sex] = hold, quads
    return _brows[sex]


def moustache(sex):
    """One band over the upper lip, held by the skin like the brows."""
    from mathutils.bvhtree import BVHTree
    from mathutils.interpolate import poly_3d_calc
    v, faces, bones, _ = base(sex)
    skin = [f for g, f in faces if g == 'body']
    tree = BVHTree.FromPolygons([Vector(p) for p in v], skin)
    mouth, n, hold = marks(bones)[0], 12, []
    for i in range(n + 1):
        t = 2 * i / n - 1
        for d in (1, -1):
            z = mouth + .0145 - .009 * abs(t) ** 2.2 + d * .0042 * (1 - .8 * abs(t) ** 3) - .0012 * math.exp(-(t / .12) ** 2)
            hit, _, f, _ = tree.ray_cast(Vector((.029 * t, -.3, z)), Vector((0, 1, 0)))
            hold.append((skin[f], poly_3d_calc([Vector(v[k]) for k in skin[f]], hit)))
    return hold, [[2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2] for i in range(n)]


_towel = {}


def towel(sex, wear):
    """A small towel around the neck: rows of three points on the dressed person, each held by one face."""
    key = sex, str(sorted((k, v) for k, v in wear.items() if k != 'towel'))
    if key in _towel:
        return _towel[key]
    from mathutils.bvhtree import BVHTree
    from mathutils.interpolate import poly_3d_calc
    P, fs, _, _ = dressed(sex, {}, {k: v for k, v in wear.items() if k != 'towel'})
    tree = BVHTree.FromPolygons([Vector(p) for p in P], fs)
    nz = base(sex)[2]['neck01'][1][2]
    ny = base(sex)[2]['neck01'][1][1]
    hold = []
    axis = Vector((0, ny, nz))
    rows = []
    for s in (1, -1):
        side = []
        for i in range(9):                       # the ends on the chest
            z = nz - .26 + .029 * i
            side.append([(Vector((s * (.072 + .004 * i / 8) + s * u * .026, -.6, z)), Vector((0, 1, 0))) for u in (-1, 0, 1)])
        for i in range(7):                       # over the shoulder and round the back
            a = math.radians(-62 + 150 * i / 6)
            c = Vector((s * math.cos(a), math.sin(a), 0))
            side.append([(axis + c * .5 + Vector((0, 0, .5 + h)), -(c * .5 + Vector((0, 0, .5)))) for h in (.012, -.018, -.048)])
        rows += side if s > 0 else side[::-1]
    for row in rows:
        for o, d in row:
            hit, _, f, _ = tree.ray_cast(o, d.normalized())
            hold.append((fs[f], poly_3d_calc([Vector(P[k]) for k in fs[f]], hit)))
    m = len(rows)
    _towel[key] = hold, m
    return _towel[key]


def pose(sex, spec):
    """spec: root (offset), lean, hands {L:(wrist, pole, dir, palm)}, feet {L:(ankle, pole, dir)}, head pitch/yaw, curl, face (see `expression`)."""
    v, faces, bones, W = base(sex)
    rest = v
    v = v + expression(v, sex, **spec.get('face', {}))
    R, H = {}, {}
    order = []
    left = dict(bones)
    while left:
        for k in list(left):
            if left[k][0] is None or left[k][0] in order:
                order.append(k)
                del left[k]
    aim, full, extra = {}, {}, {}
    rot = lambda ax, deg: np.array(Matrix.Rotation(math.radians(deg), 3, ax))
    R0 = rot('X', spec.get('hip', 0))
    lean = spec.get('lean', 0)
    for b in ('spine05', 'spine04', 'spine03', 'spine02', 'spine01'):
        extra[b] = rot('X', lean / 5)
    for b in ('neck01', 'neck02', 'neck03', 'head'):
        extra[b] = rot('Z', spec.get('yaw', 0) / 4) @ rot('X', spec.get('nod', 0) / 4)
    goals = {}

    def solve(b):
        p, h, t = bones[b]
        if p is None:
            R[b], H[b] = R0, h + np.array(spec.get('root', (0, 0, 0)))
            return
        H[b] = H[p] + R[p] @ (h - bones[p][1])
        r = R[p]
        if b in extra:
            r = r @ extra[b]
        side = b[-1]
        if b == 'upperarm01.' + side and side in spec.get('hands', {}):
            g = spec['hands'][side]
            j = {x: bones[f'{x}.{side}'][1] for x in ('upperarm01', 'lowerarm01', 'wrist')}
            e, w = ik(H[b], np.linalg.norm(j['lowerarm01'] - j['upperarm01']), np.linalg.norm(j['wrist'] - j['lowerarm01']), g[0], g[1])
            r = align(R[p] @ (j['lowerarm01'] - j['upperarm01']), e - H[b]) @ R[p]
            goals['arm' + side] = w - e
        if b == 'lowerarm01.' + side and 'arm' + side in goals:
            r = align(r @ (bones['wrist.' + side][1] - h), goals['arm' + side]) @ r
        if b == 'wrist.' + side and side in spec.get('hands', {}):
            g = spec['hands'][side]
            i1, p1 = bones[f'finger2-1.{side}'][1], bones[f'finger5-1.{side}'][1]
            d = (i1 + p1) / 2 - h
            n = np.cross(i1 - h, p1 - h)
            if np.dot(n, (0, 0, -1)) < 0 and abs(n[2]) > .1 * np.linalg.norm(n) or False:
                n = -n
            # palm faces the body in the rest pose
            if np.dot(n, (-1 if side == 'L' else 1, 0, -1)) < 0:
                n = -n
            r = frame(g[2], g[3]) @ frame(d, n).T
            goals['palm' + side] = n / np.linalg.norm(n)
        if b.startswith('finger') and side in spec.get('hands', {}):
            c = spec.get('curl', {}).get(side, 25)
            thumb = b.startswith('finger1')
            seg = int(b.split('-')[1][0])
            c = (c * .45 if thumb else c * (1, 1.15, .8)[seg - 1])
            d = t - h
            ax = np.cross(d, goals['palm' + side])
            ax /= np.linalg.norm(ax)
            r = r @ np.array(Matrix.Rotation(math.radians(c), 3, Vector(ax)))
        if b == 'upperleg01.' + side and side in spec.get('feet', {}):
            g = spec['feet'][side]
            j = {x: bones[f'{x}.{side}'][1] for x in ('upperleg01', 'lowerleg01', 'foot')}
            e, w = ik(H[b], np.linalg.norm(j['lowerleg01'] - j['upperleg01']), np.linalg.norm(j['foot'] - j['lowerleg01']), g[0], g[1])
            r = align(R[p] @ (j['lowerleg01'] - j['upperleg01']), e - H[b]) @ R[p]
            goals['leg' + side] = w - e
        if b == 'lowerleg01.' + side and 'leg' + side in goals:
            r = align(r @ (bones['foot.' + side][1] - h), goals['leg' + side]) @ r
        if b == 'foot.' + side and side in spec.get('feet', {}):
            r = frame(spec['feet'][side][2], (0, 0, 1)) @ frame((0, -1, 0), (0, 0, 1)).T
        R[b] = r

    for b in order:
        solve(b)
    out = np.zeros_like(v)
    tot = np.zeros(len(v))
    dom = np.zeros(len(v))
    region = np.empty(len(v), object)
    region[:] = ''
    for b, pairs in W.items():
        if not pairs or b not in R:
            continue
        idx = np.array([p[0] for p in pairs], int)
        w = np.array([p[1] for p in pairs])
        out[idx] += w[:, None] * ((v[idx] - bones[b][1]) @ R[b].T + H[b])
        tot[idx] += w
        better = w > dom[idx]
        region[idx[better]] = b
        dom[idx[better]] = w[better]
    ok = tot > 0
    out[ok] /= tot[ok][:, None]
    return rest, out, faces, region, H, R, bones


def region_of(sex, wear, rest, region, bones):
    """Material for a vertex of the rest pose."""
    top, bottom, skin = wear['top'], wear['bottom'], wear['skin']
    hipz, neckz = bones['spine05'][1][2] - .070, bones['neck01'][1][2]
    ankle = bones['foot.L'][1][2]
    skull = np.array([rest[i] for i in range(len(rest)) if region[i] == 'head' and i < 13380])
    crown, front, back = skull[:, 2].max(), np.percentile(skull[:, 1], 2), skull[:, 1].max()

    def kind(i):
        b, (x, y, z) = region[i], rest[i]
        if 'foot' in b or 'toe' in b or z < ankle + .02 and 'leg' in b:
            return wear['shoes']
        limb = any(q in b for q in ('lowerarm', 'wrist', 'finger', 'metacarpal', 'upperarm02', 'leg'))
        if wear.get('vest') and not limb and abs(x) < .158 and hipz + .115 < z < neckz + .02:
            return wear['vest']
        if z < hipz and ('leg' in b or 'pelvis' in b or b == 'root' or not ('arm' in b or 'finger' in b or 'wrist' in b or 'metacarpal' in b)):
            return bottom
        if 'finger' in b or 'metacarpal' in b or 'wrist' in b:
            return skin
        if 'lowerarm' in b:
            return top if wear.get('sleeve', 'long') == 'long' else skin
        if 'upperarm02' in b and wear.get('sleeve') == 'short':
            return skin if np.linalg.norm(rest[i] - bones['lowerarm01.' + b[-1]][1]) < .13 else top
        face = ((x / .066) ** 2 + ((z - (crown - .118)) / .092) ** 2) < 1 and y < front + .075
        if wear.get('hijab') and (z > neckz - .045 or 'neck' in b or 'head' in b) and 'arm' not in b:
            return skin if face else wear['hijab']
        if any(q in b for q in ('jaw', 'oris', 'risorius', 'levator', 'tongue')):
            return skin
        open_ = wear.get('collar') and 'arm' not in b and abs(x) < .062 and z > neckz - .004 - .055 * max(0, 1 - abs(x) / .045) * (y < bones['neck01'][1][1])
        if open_ and z <= neckz + .035:
            return skin
        if 'neck' in b or 'head' in b or z > neckz + .035:
            if z > neckz + .02:
                t = min(1, max(0, (y - front) / (back - front) * 2.2 - .55))
                if wear.get('cap') and z > crown - .062 - .02 * t:
                    return wear['cap']
                ear = abs(x) > .069 and front + .045 < y < front + .125 and z < crown - .082
                if z > crown - (.055 + .135 * t * t * (3 - 2 * t)) and not ear:
                    return wear['hair']
                return skin
        return top
    return kind


def dressed(sex, spec, wear, only=None):
    """One pose as arrays: points, faces, material names, uvs."""
    rest, v, faces, region, H, R, bones = pose(sex, spec)
    knee = bones['lowerleg01.L'][1][2]
    mouth = marks(bones)[0]
    lip = rest[[i for i in range(len(rest)) if region[i] == 'oris05']][:, 1].min()
    kind = region_of(sex, wear, rest, region, bones)
    K = [None] * len(v)
    for g, f in faces:
        if g == 'body' or g.startswith('helper') and ('eye' in g and 'lash' not in g or g == 'helper-upper-teeth'):
            for i in f:
                if K[i] is None:
                    K[i] = kind(i) if g == 'body' else 'Teeth' if 'teeth' in g else 'Eyes'
    used, fs, mats, plain = {}, [], [], []
    for g, f in faces:
        eye = g.startswith('helper') and 'eye' in g and 'lash' not in g
        if g != 'body' and not eye and not (g == 'helper-upper-teeth' and not only) or only and not only([region[i] for i in f]):
            continue
        if not only and all(('foot' in region[i] or 'toe' in region[i]) and rest[i][2] < bones['foot.L'][1][2] - .012 for i in f):
            continue                             # inside the shoe
        ks = [K[i] for i in f]
        mat = max(sorted(set(ks)), key=ks.count)
        if eye:                                  # dark iris on the front of the ball
            c = rest[f].mean(0)
            e = EYES.setdefault((sex, c[0] > 0), rest[[i for h, q in faces if h == g for i in q if (rest[i][0] > 0) == (c[0] > 0)]])
            front, mid = e[:, 1].min(), (e.min(0) + e.max(0)) / 2
            if c[1] < mid[1] and math.hypot(c[0] - mid[0], c[2] - mid[2]) < .0062:
                mat = 'Hair'
        # materials do not share vertices: hems stay straight and cloth can sit over cloth. Lips are part of the skin
        hold = mat
        if mat == wear['skin'] and any('oris' in region[i] or 'tongue' in region[i] for i in f):
            c = rest[f].mean(0)
            t = abs(c[0]) / .027
            if c[1] > lip + .0115 + .010 * t and t < .75 and abs(c[2] - mouth) < .010:
                mat = 'Hair'                     # inside of the mouth
            elif t < 1 and abs(c[2] - mouth - .0008) < .0072 * (1 - t ** 2.4):
                mat = 'Lips'
        for i in f:
            used.setdefault((i, hold), len(used))
        fs.append([used[i, hold] for i in f])
        plain.append(f)
        mats.append(mat)
    # close the step between two materials with a strip of the outer one
    rank = lambda m: (m == wear.get('hijab'), m == wear.get('cap'), m == wear.get('vest'), m == wear['top'], m == wear['bottom'], m == wear['shoes'], m == wear.get('hair'))
    edges = {}
    for f, m in zip(list(plain), list(mats)):
        for a, b in zip(f, f[1:] + f[:1]):
            o = edges.pop((b, a), None)
            if o is None:
                edges[a, b] = m
            elif o != m and (not {o, m} <= {wear['skin'], 'Lips', 'Hair'} or {o, m} == {wear['skin'], wear.get('hair')} and min(rest[a][2], rest[b][2]) > mouth + .03):
                outer = max(o, m, key=rank)
                q = [(b, m), (a, m), (a, o), (b, o)]
                fs.append([used[x] for x in q])
                plain.append([b, a, a, b])
                mats.append(outer)
    ids = np.array([i for i, _ in used])
    body, at = np.unique(ids, return_inverse=True)
    index = {b: k for k, b in enumerate(body)}
    faces2 = [[index[i] for i in f] for f in plain]
    p = v[body].copy()
    # cloth: relax the skin detail, push outward, add folds
    cloth = np.array([str(K[i]).startswith('Cloth') for i in body])
    shoe = np.array([K[i] == wear['shoes'] and ('foot' in region[i] or 'toe' in region[i]) for i in body])
    E = np.array(sorted({(min(a, b), max(a, b)) for f in faces2 for a, b in zip(f, f[1:] + f[:1]) if a != b}))
    deg = np.bincount(E.ravel(), minlength=len(body))[:, None]
    for n in range(26):
        q = np.zeros_like(p)
        np.add.at(q, E[:, 0], p[E[:, 1]])
        np.add.at(q, E[:, 1], p[E[:, 0]])
        q = p * .4 + q / np.maximum(deg, 1) * .6
        w = cloth if n < 9 else shoe
        p[w] = q[w]
    nor = np.zeros_like(p)
    for f in faces2:
        if len(set(f)) < len(f):
            continue
        n = np.cross(p[f[1]] - p[f[0]], p[f[2]] - p[f[0]]) if len(f) == 3 else np.cross(p[f[2]] - p[f[0]], p[f[3]] - p[f[1]])
        nor[f] += n
    nor /= np.maximum(np.linalg.norm(nor, axis=1), 1e-9)[:, None]
    from mathutils import noise
    out = np.zeros(len(ids))
    for k, (i, n) in enumerate(used):
        if n.startswith('Cloth'):
            z = rest[i]
            f = noise.noise(Vector((z[0] * 9, z[1] * 9, z[2] * 26))) + .5 * noise.noise(Vector((z[0] * 22 + 5, z[1] * 22, z[2] * 40)))
            low = 'leg' in region[i] and rest[i][2] < knee
            if n == wear.get('cap') and 'head' in region[i]:
                loose, f = .030, f * .4
            elif n == wear['shoes'] and ('foot' in region[i] or 'toe' in region[i] or low):
                loose, f = .019, 0
            elif n == wear.get('hijab') and ('neck' in region[i] or 'head' in region[i] or z[2] > bones['neck01'][1][2] - .06):
                loose, f = .030, f * .5
            elif n == wear['bottom']:
                loose = .021 + (.016 if low else 0)
            else:
                loose = .017 + .024 * min(1, max(0, (bones['spine03'][1][2] - z[2]) / .22)) * ('arm' not in region[i])     # shirts hang away from the hip
            out[k] = loose + .009 * f
        elif n == wear.get('hair') and 'head' in region[i]:
            out[k] = .012 + .004 * noise.noise(Vector(rest[i] * 60))
    p = p[at] + nor[at] * out[:, None]
    r = rest[ids]
    uv = np.stack([np.arctan2(r[:, 1], r[:, 0] - np.copysign(.12, r[:, 0]) * (r[:, 2] < .8)) * .6, r[:, 2] * 5], 1)
    if not only:
        hold, quads = brows(sex)
        strip = []
        for f, w in hold:
            q = v[f]
            m = np.cross(q[1] - q[0], q[-1] - q[0])
            strip.append(sum(a * b for a, b in zip(w, q)) + m / np.linalg.norm(m) * .0022)
        fs = fs + [[len(p) + i for i in q] for q in quads]
        mats = mats + ['Hair'] * len(quads)
        p, uv = np.concatenate([p, strip]), np.concatenate([uv, np.zeros((len(strip), 2))])
        if wear.get('moustache'):
            hold, quads = moustache(sex)
            q = []
            for f, w in hold:
                c = v[f]
                m = np.cross(c[1] - c[0], c[-1] - c[0])
                q.append(sum(a * b for a, b in zip(w, c)) + m / np.linalg.norm(m) * .0028)
            fs = fs + [[len(p) + i for i in f] for f in quads]
            mats = mats + ['Hair'] * len(quads)
            p, uv = np.concatenate([p, q]), np.concatenate([uv, np.zeros((len(q), 2))])
        for q, quads, names in worn(sex, wear, rest, region, H, R, bones):
            fs = fs + [[len(p) + i for i in f] for f in quads]
            mats = mats + names
            p, uv = np.concatenate([p, q]), np.concatenate([uv, np.full((len(q), 2), .5)])
        if wear.get('towel'):
            hold, m = towel(sex, wear)
            q = np.array([sum(a * b for a, b in zip(w, p[f])) for f, w in hold]).reshape(m, 3, 3)
            for _ in range(3):                   # cloth of its own: it bridges the small dents
                q[1:-1] = q[1:-1] * .4 + (q[:-2] + q[2:]) * .3
            along = np.gradient(q, axis=0)
            wide = q[:, 2] - q[:, 0]
            nn = np.cross(along, wide[:, None])
            nn /= np.maximum(np.linalg.norm(nn, axis=2), 1e-9)[:, :, None]
            chest = p[hold[4][0]].mean(0) - H['spine02']
            if np.dot(nn[1, 1], chest) < 0:
                nn = -nn
            ripple = .003 * np.sin(np.arange(m) * 1.7)[:, None, None]
            upper = q + nn * (.022 + ripple + np.array([-.006, .003, -.006])[None, :, None])
            # a closed ring for every row: three points above, two below
            ring = np.concatenate([upper, q[:, 2:3] + nn[:, 2:3] * .001, q[:, 0:1] + nn[:, 0:1] * .001], 1)
            quads = loft(list(ring))
            fs = fs + [[len(p) + i for i in f] for f in quads]
            mats = mats + [wear['towel']] * len(quads)
            t = np.repeat(np.arange(m) / m * 4, 5)
            p, uv = np.concatenate([p, ring.reshape(-1, 3)]), np.concatenate([uv, np.stack([t, np.tile(np.arange(5) / 5, m)], 1)])
    return p, fs, mats, uv


def loft(rings, close=True):
    """Quads between rings of the same length, laid out one after the other."""
    n = len(rings[0])
    return [[i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j] for i in range(len(rings) - 1) for j in range(n if close else n - 1)]


def outline(points, n):
    """Distance of the edge of a cloud of points around its middle, for n directions, smoothed."""
    mid = (points.min(0) + points.max(0)) / 2
    a = np.arange(n) / n * 2 * math.pi
    r = np.array([max((points - mid) @ (math.cos(q), math.sin(q))) for q in a])
    # the support function gives the hull: the corner in direction a is where two neighbouring supports meet
    step = 2 * math.pi / n
    d = (np.roll(r, -1) - np.roll(r, 1)) / (2 * math.sin(step))
    return mid + np.stack([r * np.cos(a) - d * np.sin(a), r * np.sin(a) + d * np.cos(a)], 1)


def worn(sex, wear, rest, region, H, R, bones):
    """Stiff things that follow one bone each: shoes, a collar, the peak of a cap. Yields points, faces, materials."""
    stick = lambda b, v: (np.array(v) - bones[b][1]) @ R[b].T + H[b]
    body = np.arange(len(rest)) < 13380
    for s in 'LR':
        b = 'foot.' + s
        ankle = bones[b][1]
        foot = np.array([rest[i] for i in np.nonzero(body)[0] if region[i].endswith('.' + s) and ('foot' in region[i] or 'toe' in region[i])])
        n = 28
        edge = outline(foot[foot[:, 2] < .05][:, :2], n)
        mid = (edge.min(0) + edge.max(0)) / 2
        away = (edge - mid) / np.linalg.norm(edge - mid, axis=1)[:, None]
        front, back = edge[:, 1].min(), edge[:, 1].max()
        long = (back - edge[:, 1]) / (back - front)              # 0 at the heel, 1 at the toes
        ring = lambda grow, z: np.concatenate([edge + away * grow, np.broadcast_to(z, n)[:, None]], 1)
        # the line on top of the foot, from the toes up to the ankle
        spine = np.stack([ankle[0] + (mid[0] - ankle[0]) * np.clip(long * 1.5, 0, 1), np.clip(edge[:, 1], front + .030, back - .030)], 1)
        top = np.interp(long, [0, .12, .38, .62, .86, 1], [.082, .098, .100, .074, .054, .044]) * (1 if sex == 'male' else .94)
        rings = [ring(.004, .002), ring(.011, .004), ring(.012, .024), ring(.008, .026)]
        for t, k in ((.30, .02), (.62, .16), (.86, .45), (1, .80)):
            q = (edge + away * .008 * (1 - t)) * (1 - k) + spine * k
            rings.append(np.concatenate([q, (.026 + (top - .026) * t)[:, None]], 1))
        rings.append(np.concatenate([spine, (top + .002)[:, None]], 1))
        faces = loft(rings)
        base_ = [list(range(n))[::-1]]
        yield stick(b, np.concatenate(rings)), faces + base_, [wear.get('sole', 'Rubber')] * (3 * n) + [wear['shoes']] * (len(faces) - 3 * n) + ['Rubber']
    if wear.get('collar'):
        z0 = bones['neck01'][1][2]
        neck = np.array([rest[i] for i in np.nonzero(body)[0] if ('neck' in region[i] or 'spine01' in region[i]) and z0 + .030 < rest[i][2] < z0 + .055 and abs(rest[i][0]) < .09])
        n = 36
        edge = outline(neck[:, :2], n)
        mid = edge.mean(0)
        away = (edge - mid) / np.linalg.norm(edge - mid, axis=1)[:, None]
        face = np.clip(-away[:, 1], 0, 1)                         # 1 in the middle of the front
        up = z0 + .052 - .050 * face ** 2
        out = lambda grow, drop: np.concatenate([edge + away * np.broadcast_to(grow, n)[:, None], (up - drop)[:, None]], 1)
        rings = [out(.006, .040), out(.007, .010), out(.012, 0), out(.018, .002), out(.030 + .012 * face, .026 + .030 * face ** 3), out(.024 + .010 * face, .028 + .030 * face ** 3)]
        # open in front: the two points of the collar
        order = np.argsort((np.arctan2(away[:, 1], away[:, 0]) - math.radians(-90)) % (2 * math.pi))
        order = order[1:]
        rings = [r[order] for r in rings]
        faces = loft(rings, False)
        yield stick('neck01', np.concatenate(rings)), faces, [wear['collar']] * len(faces)
    if wear.get('cap') and wear.get('peak'):
        skull = np.array([rest[i] for i in np.nonzero(body)[0] if region[i] == 'head'])
        crown = skull[:, 2].max()
        brow = skull[abs(skull[:, 2] - (crown - .062)) < .012]
        edge = outline(brow[:, :2], 48)
        edge = edge[edge[:, 1] < edge[:, 1].mean() - .028]
        edge = edge[np.argsort(edge[:, 0])]
        x = edge[:, 0] / np.abs(edge[:, 0]).max()
        z = crown - .060
        rings = []
        for t in (0, .5, 1):
            q = edge + (0, -.028) + np.stack([x * .006 * t, -.072 * t * np.sqrt(np.clip(1 - x * x, 0, 1))], 1)
            rings.append(np.concatenate([q, (z - .010 * t - .014 * x * x)[:, None]], 1))
        under = [r - (0, 0, .004) for r in rings[::-1]]
        faces = loft(rings + under, False)
        yield stick('head', np.concatenate(rings + under)), faces, [wear['cap']] * len(faces)


def person(name, sex, wear, poses, tris, only=None, offset=(0, 0, 0), alive=False):
    """poses: {key: spec}. The first becomes the basis. Decimates once and carries every pose over."""
    from mathutils.bvhtree import BVHTree
    from mathutils.interpolate import poly_3d_calc
    P0, fs, mats, uv = dressed(sex, dict(face=dict(open=.45, teeth=.4)), wear, only)           # arms away from the body and lips apart, so nothing merges
    me = bpy.data.meshes.new(name)
    me.from_pydata(P0.tolist(), [], fs)
    names = sorted(set(mats))
    for n in names:
        me.materials.append(material(n))
    me.polygons.foreach_set('material_index', [names.index(m) for m in mats])
    layer = me.uv_layers.new(name='UVMap')
    layer.data.foreach_set('uv', uv[[me.loops[i].vertex_index for i in range(len(me.loops))]].ravel())
    o = link(bpy.data.objects.new(name, me))
    n = sum(len(f) - 2 for f in fs)
    if n > tris:
        # faces and hands keep more detail than cloth
        bpy.context.view_layer.objects.active = o
        d = o.modifiers.new('d', 'DECIMATE')
        d.ratio = tris / n
        if not only:                             # the face shows feelings: it keeps nearly all of its shape
            g = o.vertex_groups.new(name='coarse')
            _, _, bones, _ = base(sex)
            chin, front = marks(bones)[0] - .05, P0[P0[:, 2] > marks(bones)[0]][:, 1].min()
            fine = {i for q in o.data.polygons if names[q.material_index] in (wear.get('towel'), 'Teeth') for i in q.vertices}
            for v in o.data.vertices:
                g.add([v.index], .02, 'REPLACE') if v.index in fine else g.add([v.index], .06 if v.co.z > chin and v.co.y < front + .055 and abs(v.co.x) < .08 else .30 if v.co.z > chin else 1, 'REPLACE')
            d.vertex_group = 'coarse'
        bpy.ops.object.modifier_apply(modifier='d')
    tree = BVHTree.FromPolygons([Vector(p) for p in P0], fs)
    bind = []
    for v in o.data.vertices:
        c, _, i, _ = tree.find_nearest(v.co)
        bind.append((fs[i], poly_3d_calc([Vector(P0[j]) for j in fs[i]], c)))
    first = next(iter(poses.values()))
    # faces on their own: added to any pose while the game runs
    moods = {} if not alive else {'Blink': dict(blink=1), 'Talk': dict(open=.32, teeth=.3), 'Smile': dict(smile=.75), 'Glum': dict(smile=-.6, frown=.45, worry=.3)}
    for k, (key, spec) in enumerate([*poses.items(), *((n, dict(first, face=f)) for n, f in moods.items())]):
        Q = dressed(sex, spec, wear, only)[0]
        co = [HALF @ (Vector(sum(w * Q[j] for j, w in zip(f, ws))) + Vector(offset)) for f, ws in bind]
        s = o.shape_key_add(name=key)
        s.data.foreach_set('co', [c for p in co for c in p])
        s.value = 0
        if k == 0:
            o.data.vertices.foreach_set('co', [c for p in co for c in p])
    o.data.polygons.foreach_set('use_smooth', [True] * len(o.data.polygons))
    o.data.update()
    return o


def badge(o, name, sign, width, z, back):
    """A flat sign on the chest or back that follows every pose of a finished person."""
    from mathutils.bvhtree import BVHTree
    from mathutils.interpolate import poly_3d_calc
    base = [v.co.copy() for v in o.data.shape_keys.key_blocks[0].data]
    polys = [tuple(p.vertices) for p in o.data.polygons]
    tree, side, n = BVHTree.FromPolygons(base, polys), -1 if back else 1, 6      # finished people face +Y
    u0, v0, u1, v1, aspect = SIGNS[sign]
    bind, uv = [], []
    for j in range(3):
        for i in range(n + 1):
            x = side * width * (.5 - i / n)
            hit, _, f, _ = tree.ray_cast(Vector((x, side, z + width / aspect * (j / 2 - .5))), Vector((0, -side, 0)))
            bind.append((polys[f], poly_3d_calc([base[k] for k in polys[f]], hit)))
            uv.append((u0 + (u1 - u0) * i / n, v0 + (v1 - v0) * j / 2))
    faces = [(j * (n + 1) + i, j * (n + 1) + i + 1, (j + 1) * (n + 1) + i + 1, (j + 1) * (n + 1) + i) for j in range(2) for i in range(n)]
    me = bpy.data.meshes.new(name)
    q = link(bpy.data.objects.new(name, me))
    for k, key in enumerate(o.data.shape_keys.key_blocks):
        P = [v.co for v in key.data]
        flat = []
        for f, w in bind:
            normal = (P[f[1]] - P[f[0]]).cross(P[f[2]] - P[f[0]]).normalized()
            flat.append(sum((P[j] * a for j, a in zip(f, w)), Vector()) + normal * .012)
        if k == 0:
            me.from_pydata(flat, [], faces)
            me.materials.append(material('Signs'))
            layer = me.uv_layers.new(name='UVMap')
            layer.data.foreach_set('uv', [c for l in me.loops for c in uv[l.vertex_index]])
        s = q.shape_key_add(name=key.name)
        s.data.foreach_set('co', [c for p in flat for c in p])
        s.value = 0
    return q


def reach(sex, z):
    """Root offset that puts the hip joints at height z above the origin."""
    h = base(sex)[2]['upperleg01.L'][1]
    return (0, -h[1], z - h[2])


def dress_poses(root, items, hub):
    """The driver's arms on the rim, one shape key for each wheel angle."""
    wear = dict(top='Cloth Maroon', bottom='Cloth Black', shoes='Cloth Black', skin='Skin 1', hair='Hair', sleeve='long')
    seat = Vector((hub.x, .66, .87))                          # hips, further forward than the body so the reach is easy
    T = lambda v: HALF.to_3x3() @ Vector(v)
    poses = {}
    for key, hands in items:
        h = {}
        for side, (rim, radial, tang, n) in hands.items():
            d = (-n * .86 + tang * .42).normalized()
            wrist = rim + radial * .030 - d * .082 + n * .012
            h[side] = (T(wrist - seat), T((.75 if side == 'R' else -.75, -.35, -.85)), T(d), T(-radial))
        poses[key] = dict(root=reach('male', 0), lean=10, hands=h, curl={'L': 58, 'R': 58})
    arm = lambda regions: all(r.startswith(('lowerarm', 'wrist', 'finger', 'metacarpal')) or r.startswith('upperarm02') for r in regions)
    o = person('ANGKOT_DriverArms', 'male', wear, poses, 7000, arm, T(seat))
    o.parent = root
    return o
