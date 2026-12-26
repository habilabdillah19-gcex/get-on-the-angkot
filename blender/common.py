"""Shared helpers for every model.

Models are written in the vehicle and map frame: X right, Y forward (+Z in the rules), Z up, metres.
`export` turns them half a turn, so that the front of a model looks along -Z in Godot.
Materials come from materials.json, which the game reads too."""
import bpy, json, math, os
from pathlib import Path
from mathutils import Matrix, Vector

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
ART = ROOT / 'godot/art'
TEXTURES, MODELS = ART / 'textures', ART / 'models'
SPECS = {m['name']: m for m in json.loads((ART / 'materials.json').read_text())['materials']}
SIGNS = {**json.loads((HERE / 'signs.json').read_text()), **json.loads((HERE / 'signs_route.json').read_text())}
ROUTE = os.environ.get('ROUTE', '03')        # which route build_route.py makes
if ROUTE != '03':
    SIGNS.update(json.loads((HERE / f'signs_route_{ROUTE}.json').read_text()))
NIGHT = 0.0      # previews set this between 0 (dusk) and 1 (night)
# metres covered by one repeat of a texture
TILE = {'Asphalt': 7, 'Zebra': 7, 'Pavers': 2.0, 'Plaza': 3.0, 'Concrete': 2.5, 'Shutter': 2.4, 'Shutter green': 2.4, 'Shutter worn': 2.6, 'Roof tile': 2.6, 'Roof tile old': 3.0,
        'Corrugated': 1.6, 'Grass': 3, 'Hedge': 1.6, 'Dash': .30, 'Dash light': .30, 'Vinyl': .35, 'Vinyl accent': .35, 'Wheel rim leather': .2, 'Headliner': .4, 'Floor mat': .4}


def tile(name):
    return TILE.get(name, 3.0 if name.startswith('Wall') else .5 if name.startswith(('Awning', 'Cloth')) else 1.0)


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def material(name):
    m = bpy.data.materials.get(name)
    if m and m.get('angkot'):
        return m
    if m:
        m.name = 'imported ' + name   # FBX import made an empty material with our name
    s = SPECS[name]
    m = bpy.data.materials.new(name)
    m['angkot'] = True
    m.use_nodes = True
    t = m.node_tree
    n, l = t.nodes, t.links
    b = n['Principled BSDF']
    c = s['color']
    b.inputs['Base Color'].default_value = (*c[:3], 1)
    b.inputs['Roughness'].default_value = 1 - min(.985, s['smoothness'])
    b.inputs['Metallic'].default_value = s.get('metallic', 0)
    glow = s.get('emission', 0) * (1 - NIGHT) + s.get('night', s.get('emission', 0)) * NIGHT
    if glow:
        b.inputs['Emission Color'].default_value = (*c[:3], 1)
        b.inputs['Emission Strength'].default_value = glow

    def image(file, data=False):
        im = n.new('ShaderNodeTexImage')
        im.image = bpy.data.images.load(str(TEXTURES / file), check_existing=True)
        im.image.colorspace_settings.name = 'Non-Color' if data else 'sRGB'
        return im
    if s.get('albedo'):
        im = image(s['albedo'])
        mix = n.new('ShaderNodeMix')
        mix.data_type, mix.blend_type = 'RGBA', 'MULTIPLY'
        mix.inputs[0].default_value = 1
        mix.inputs[7].default_value = (*c[:3], 1)
        l.new(im.outputs['Color'], mix.inputs[6])
        l.new(mix.outputs[2], b.inputs['Base Color'])
        if glow:
            l.new(mix.outputs[2], b.inputs['Emission Color'])
        if s.get('cutout') or s.get('alpha'):
            k = n.new('ShaderNodeMath')
            k.operation = 'MULTIPLY'
            k.inputs[1].default_value = s.get('alpha', 1) if not s.get('nightOnly') else s['alpha'] * NIGHT
            l.new(im.outputs['Alpha'], k.inputs[0])
            l.new(k.outputs[0], b.inputs['Alpha'])
    elif s.get('alpha'):
        b.inputs['Alpha'].default_value = s['alpha']
    if s.get('roughness'):
        im = image(s['roughness'], True)
        inv = n.new('ShaderNodeMath')
        inv.operation = 'MULTIPLY_ADD'                     # 1 - smoothness * (1 - roughness)
        inv.inputs[1].default_value, inv.inputs[2].default_value = s['smoothness'], 1 - s['smoothness']
        l.new(im.outputs['Color'], inv.inputs[0])
        l.new(inv.outputs[0], b.inputs['Roughness'])
    if s.get('normal'):
        q = n.new('ShaderNodeNormalMap')
        l.new(image(s['normal'], True).outputs['Color'], q.inputs['Color'])
        l.new(q.outputs['Normal'], b.inputs['Normal'])
    return m


def link(o):
    bpy.context.scene.collection.objects.link(o)
    return o


def empty(name, loc=(0, 0, 0), parent=None):
    o = link(bpy.data.objects.new(name, None))
    o.location = loc
    o.parent = parent
    return o


class Mesh:
    """Collects faces with UVs and materials, then becomes one object."""

    def __init__(self):
        self.v, self.f, self.uv, self.m, self.smooth, self.mats = [], [], [], [], [], []

    def slot(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def project(self, pts, mat):
        """Box projection in metres, so every surface gets the same texel size."""
        p = [Vector(q) for q in pts]
        n = (p[1] - p[0]).cross(p[2] - p[0]) if len(p) < 4 else (p[2] - p[0]).cross(p[3] - p[1])
        k, a = tile(mat), max(range(3), key=lambda i: abs(n[i]))
        return [((q.y, q.z) if a == 0 else (q.x, q.z) if a == 1 else (q.x, q.y)) for q in (r / k for r in p)]

    def sign(self, pts, id):
        """pts: bottom left, bottom right, top right, top left as seen by the reader."""
        a, b, c, d, _, *atlas = SIGNS[id]
        self.face(pts, atlas[0] if atlas else 'Signs', [(a, b), (c, b), (c, d), (a, d)])

    def face(self, pts, mat, uv=None, smooth=False):
        n = len(self.v)
        self.v.extend(tuple(p) for p in pts)
        self.f.append(tuple(range(n, n + len(pts))))
        self.uv.extend(uv or self.project(pts, mat))
        self.m.append(self.slot(mat))
        self.smooth.append(smooth)

    def grid(self, rows, mat, close=False, smooth=True, uv=None, flip=False):
        """rows: list of equal-length point lists. mat may be a function (i, j) -> name or None to skip."""
        base = len(self.v)
        w = len(rows[0])
        for r in rows:
            self.v.extend(tuple(p) for p in r)
        for i in range(len(rows) - 1):
            for j in range(w if close else w - 1):
                k = (j + 1) % w
                name = mat(i, j) if callable(mat) else mat
                if name is None:
                    continue
                q = [(i, j), (i, k), (i + 1, k), (i + 1, j)]
                if flip:
                    q.reverse()
                self.f.append(tuple(base + a * w + b for a, b in q))
                self.uv.extend([uv(a, b) for a, b in q] if uv else self.project([rows[a][b] for a, b in q], name))
                self.m.append(self.slot(name))
                self.smooth.append(smooth)

    def box(self, c, s, mat, rot=None):
        c = Vector(c)
        h = Vector(s) / 2
        R = rot or Matrix.Identity(3)
        P = lambda x, y, z: c + R @ Vector((x * h.x, y * h.y, z * h.z))
        for a, b, d in (((1, 0, 0), (0, 1, 0), (0, 0, 1)), ((-1, 0, 0), (0, 0, 1), (0, 1, 0)), ((0, 1, 0), (0, 0, 1), (1, 0, 0)),
                        ((0, -1, 0), (1, 0, 0), (0, 0, 1)), ((0, 0, 1), (1, 0, 0), (0, 1, 0)), ((0, 0, -1), (0, 1, 0), (1, 0, 0))):
            a, b, d = map(Vector, (a, b, d))
            self.face([P(*(a - b - d)), P(*(a + b - d)), P(*(a + b + d)), P(*(a - b + d))], mat)

    def tube(self, path, radius, mat, n=8, caps=True):
        path = [Vector(p) for p in path]
        rad = radius if hasattr(radius, '__len__') else [radius] * len(path)
        rows = []
        up = None
        for i, p in enumerate(path):
            t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            if up is None:
                up = t.orthogonal().normalized()
            up = (up - t * up.dot(t)).normalized()
            s = t.cross(up)
            rows.append([p + (up * math.cos(a) + s * math.sin(a)) * rad[i] for a in (2 * math.pi * k / n for k in range(n))])
        self.grid(rows, mat, close=True)
        if caps:
            self.face(list(reversed(rows[0])), mat)
            self.face(rows[-1], mat)

    def lathe(self, c, axis, profile, mat, n=24, smooth=True):
        """profile: list of (offset along axis, radius[, material])."""
        c, axis = Vector(c), Vector(axis).normalized()
        u = axis.orthogonal().normalized()
        w = axis.cross(u)
        rows = [[c + axis * p[0] + (u * math.cos(a) + w * math.sin(a)) * p[1] for a in (2 * math.pi * k / n for k in range(n))] for p in profile]
        self.grid(rows, lambda i, j: profile[i][2] if len(profile[i]) > 2 else mat, close=True, smooth=smooth)

    def ellipsoid(self, c, r, mat, n=16, m=10, rot=None, zmin=-1.0):
        R = rot or Matrix.Identity(3)
        rows = []
        for i in range(m + 1):
            a = -math.pi / 2 + math.pi * i / m
            z = max(zmin, math.sin(a))
            q = math.sqrt(max(0, 1 - z * z))
            rows.append([Vector(c) + R @ Vector((r[0] * q * math.cos(b), r[1] * q * math.sin(b), r[2] * z)) for b in (2 * math.pi * k / n for k in range(n))])
        self.grid(rows, mat, close=True)

    def add(self, other, M):
        """Copies another mesh in, moved by M."""
        n = len(self.v)
        self.v.extend(tuple(M @ Vector(p)) for p in other.v)
        self.f.extend(tuple(n + i for i in f) for f in other.f)
        self.uv.extend(other.uv)
        slots = [self.slot(x) for x in other.mats]
        self.m.extend(slots[i] for i in other.m)
        self.smooth.extend(other.smooth)

    def object(self, name, parent=None, weld=True, loc=(0, 0, 0)):
        import bmesh
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        for m in self.mats:
            me.materials.append(material(m))
        me.polygons.foreach_set('material_index', self.m)
        me.polygons.foreach_set('use_smooth', self.smooth)
        layer = me.uv_layers.new(name='UVMap')
        layer.data.foreach_set('uv', [c for uv in self.uv for c in uv])
        if weld:
            bm = bmesh.new()
            bm.from_mesh(me)
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0004)
            bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=0.0002)
            bm.to_mesh(me)
            bm.free()
        me.validate()
        o = link(bpy.data.objects.new(name, me))
        o.parent = parent
        o.location = loc
        return o


def fix_normals(o):
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(o.data)
    bm.free()


def text(body, loc, size, mat, rot, parent=None, name='Text', depth=0):
    cu = bpy.data.curves.new('t', 'FONT')
    cu.font = bpy.data.fonts.load(str(ROOT / 'godot/art/fonts/Manrope-ExtraBold.ttf'), check_existing=True)
    cu.body, cu.size, cu.align_x, cu.align_y, cu.resolution_u, cu.extrude = body, size, 'CENTER', 'CENTER', 2, depth
    o = link(bpy.data.objects.new('t', cu))
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(o)
    me.materials.clear()
    me.materials.append(material(mat))
    if not me.uv_layers:
        me.uv_layers.new(name='UVMap')
    q = link(bpy.data.objects.new(name, me))
    q.location, q.rotation_euler, q.parent = loc, rot, parent
    return q


def join(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    objs[0].name = name
    return objs[0]


def bevel(o, width, segments=2, angle=40):
    d = o.modifiers.new('b', 'BEVEL')
    d.width, d.segments, d.limit_method, d.angle_limit, d.harden_normals = width, segments, 'ANGLE', math.radians(angle), False
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_apply(modifier='b')
    soft(o)


def soft(o, angle=35):
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle))


HALF = Matrix.Rotation(math.pi, 4, 'Z')


def export(name, roots):
    """Half a turn on every node keeps the hierarchy and pivots, then FBX."""
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action='DESELECT')
    objs = [o for r in roots for o in (r, *r.children_recursive)]
    old, done = [(o, o.matrix_basis.copy()) for o in objs], set()

    def turn():
        done.clear()
        for o in objs:
            if o.type == 'MESH' and o.data.name not in done:
                done.add(o.data.name)
                o.data.transform(HALF, shape_keys=True)
    for o, m in old:
        o.matrix_basis = HALF @ m @ HALF
        o.select_set(True)
    turn()
    bpy.ops.export_scene.fbx(filepath=str(MODELS / (name + '.fbx')), use_selection=True, object_types={'MESH', 'EMPTY'},
                             axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, bake_anim=False,
                             mesh_smooth_type='FACE', use_mesh_modifiers=False, path_mode='STRIP')
    turn()
    for o, m in old:
        o.matrix_basis = m
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs if o.type == 'MESH')
    print('EXPORTED', name, len(objs), 'objects', tris, 'triangles', flush=True)
