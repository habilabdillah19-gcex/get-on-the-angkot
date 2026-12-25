"""Finer foliage for Tree.fbx: every large leaf card becomes several small ones, so a crown reads as leaves and not as blades.
Run once on a tree with large cards (the script stops when the cards are already small)."""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from common import *
import numpy as np
clear()
path = MODELS / 'Tree.fbx'
bpy.ops.import_scene.fbx(filepath=str(path))
old = next(o for o in bpy.context.scene.objects if o.type == 'MESH' and o.name.startswith('Leaves'))
trunk = next(o for o in bpy.context.scene.objects if o.type == 'MESH' and o.name.startswith('Trunk'))
bpy.context.view_layer.update()


def world(o):
    me = o.data
    v = np.array([o.matrix_world @ p.co for p in me.vertices])
    return v @ np.array(((-1, 0, 0), (0, -1, 0), (0, 0, 1)))                    # undoes the half turn of `export`


V = world(old)
polys = [list(p.vertices) for p in old.data.polygons][::2]
C = np.array([V[p].mean(0) for p in polys])
near = (np.linalg.norm(C[:, None] - C[None], axis=2) < 2.6).sum(1)
C, polys = C[near > 4], [q for q, k in zip(polys, near) if k > 4]                 # stray cards would float beside the crown
size = np.mean([np.linalg.norm(V[p][0] - V[p].mean(0)) for p in polys])
print(len(C), 'cards, half diagonal', round(float(size), 2))
assert size > 1.6, 'the cards are already small'
rng = np.random.default_rng(4)
mid = C.mean(0) - (0, 0, 1.2)
root = empty('Tree')
T = Mesh()
uv = trunk.data.uv_layers[0].data
tv = world(trunk)
for p in trunk.data.polygons:
    T.face([tuple(tv[i]) for i in p.vertices], 'Bark', [tuple(uv[k].uv) for k in p.loop_indices], True)
v, f, t, nor = [], [], [], []
for c in C:
    for _ in range(3):
        p = c + rng.normal(0, .62, 3)
        out = (p - mid) / np.linalg.norm(p - mid)
        n = out + rng.normal(0, .5, 3)
        n /= np.linalg.norm(n)
        a = np.cross(n, rng.normal(0, 1, 3))
        a /= np.linalg.norm(a)
        b, s, k = np.cross(n, a), rng.uniform(.72, 1.12), len(v)
        v += [p + (-a - b) * s, p + (a - b) * s, p + (a + b) * s, p + (-a + b) * s] * 2
        f += [(k, k + 1, k + 2, k + 3), (k + 7, k + 6, k + 5, k + 4)]
        t += [(0, 0), (1, 0), (1, 1), (0, 1), (0, 1), (1, 1), (1, 0), (0, 0)]
        up = out * .6 + np.array((0, 0, .7))
        nor += [up / np.linalg.norm(up)] * 8
for o in list(bpy.context.scene.objects):
    if o is not root:
        bpy.data.objects.remove(o)
T.object('Trunk', root)
me = bpy.data.meshes.new('Leaves')
me.from_pydata([tuple(x) for x in v], [], f)
me.materials.append(material('Leaves'))
l = me.uv_layers.new(name='UVMap')
l.data.foreach_set('uv', [q for x in t for q in x])
me.polygons.foreach_set('use_smooth', [True] * len(f))
me.normals_split_custom_set([tuple(n) for n in nor])
link(bpy.data.objects.new('Leaves', me)).parent = root
export('Tree', [root])
