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


def expression(v, bones, W, open=0, smile=0, raised=0, frown=0):
    """How far every vertex of the face moves. All values 0 to 1, smile also down to -1. The jaw itself turns in `pose`."""
    out = np.zeros_like(v)
    if not (open or smile or raised or frown):
        return out
    mouth, brow, eye = marks(bones)
    head = np.zeros(len(v), bool)
    for b in W:
        if not any(q in b for q in ('neck', 'spine', 'arm', 'clavicle', 'shoulder', 'breast')):
            head[[p[0] for p in W[b]]] = True
    head &= (v[:, 1] < bones['jaw'][1][1] - .03) & (v[:, 2] > mouth - .06)
    x, z, s = np.abs(v[:, 0]), v[:, 2], np.sign(v[:, 0])
    near = lambda cx, cz, rx, rz: np.exp(-((x - cx) / rx) ** 2 - ((z - cz) / rz) ** 2) * head
    corner = near(.029, mouth, .013, .012)
    out[:, 2] += corner * smile * .011
    out[:, 0] += corner * s * (max(0, smile) * .006 - open * .004)
    out[:, 1] += corner * max(0, smile) * .004
    out[:, 2] += near(.040, mouth + .036, .020, .014) * max(0, smile) * .005          # cheeks
    band, inner = near(eye, brow, .024, .011), near(.012, brow - .002, .013, .011)
    out[:, 2] += band * raised * .010 + inner * raised * .005 - inner * frown * .010 + near(.046, brow, .014, .010) * frown * .003
    out[:, 0] -= inner * s * frown * .004
    out[:, 2] += near(eye, bones['eye.L'][1][2] + .007, .014, .005) * (raised * .0035 - frown * .002)
    return out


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


def pose(sex, spec):
    """spec: root (offset), lean, hands {L:(wrist, pole, dir, palm)}, feet {L:(ankle, pole, dir)}, head pitch/yaw, curl, face (see `expression`)."""
    v, faces, bones, W = base(sex)
    rest = v
    v = v + expression(v, bones, W, **spec.get('face', {}))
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
        if b == 'jaw':
            r = r @ rot('X', 15 * spec.get('face', {}).get('open', 0))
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
        if g == 'body' or g.startswith('helper') and 'eye' in g and 'lash' not in g:
            for i in f:
                if K[i] is None:
                    K[i] = kind(i) if g == 'body' else 'Eyes'
    used, fs, mats, plain = {}, [], [], []
    for g, f in faces:
        eye = g.startswith('helper') and 'eye' in g and 'lash' not in g
        if g != 'body' and not eye or only and not only([region[i] for i in f]):
            continue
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
            elif o != m and not {o, m} <= {wear['skin'], 'Lips', 'Hair'}:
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
                loose = .016 + (.012 if low else 0)
            else:
                loose = .024 + .020 * min(1, max(0, (bones['spine03'][1][2] - z[2]) / .22)) * ('arm' not in region[i])     # shirts hang away from the hip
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
    return p, fs, mats, uv


def person(name, sex, wear, poses, tris, only=None, offset=(0, 0, 0)):
    """poses: {key: spec}. The first becomes the basis. Decimates once and carries every pose over."""
    from mathutils.bvhtree import BVHTree
    from mathutils.interpolate import poly_3d_calc
    P0, fs, mats, uv = dressed(sex, {}, wear, only)           # arms away from the body, so nothing merges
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
            for v in o.data.vertices:
                g.add([v.index], .06 if v.co.z > chin and v.co.y < front + .055 and abs(v.co.x) < .08 else .30 if v.co.z > chin else 1, 'REPLACE')
            d.vertex_group = 'coarse'
        bpy.ops.object.modifier_apply(modifier='d')
    tree = BVHTree.FromPolygons([Vector(p) for p in P0], fs)
    bind = []
    for v in o.data.vertices:
        c, _, i, _ = tree.find_nearest(v.co)
        bind.append((fs[i], poly_3d_calc([Vector(P0[j]) for j in fs[i]], c)))
    for k, (key, spec) in enumerate(poses.items()):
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
