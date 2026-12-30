"""Puts Bogor number plates (F, random digits) on the cars and motorcycles of the traffic.

Works on the exported FBX files, because these models have no build script of their own. Safe to run again."""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from preview import *

# plate of the sign atlas, width, then (y, bottom) of the front and rear plate; +Y is the front
PLATES = {
    'Car_Taxi': ('plat_sedan', .44, (2.221, .365), (-2.244, .615)),
    'Car_Mpv': ('plat_mpv', .44, (2.146, .405), (-2.170, .654)),
    'Car_Suv': ('plat_suv', .44, (2.246, .465), (-2.270, .714)),
    'Rider_A': ('plat_motor_a', .24, None, (-.906, .480)),
    'Rider_B': ('plat_motor_b', .24, None, (-.906, .480)),
    'Rider_C': ('plat_motor_c', .24, None, (-.906, .480)),
}

if __name__ == '__main__':
    for name, (plate, w, front, rear) in PLATES.items():
        clear()
        holder, parts = load(name, None)
        root = parts[name]
        root.parent = None
        bpy.data.objects.remove(holder)
        old = ('Plates',) + (('Text',) if name in ('Car_Mpv', 'Car_Suv') else ())          # the old lettering
        for o in list(root.children):
            if o.name.split('.')[0] in old:
                bpy.data.objects.remove(o)
        for o in (root, *root.children_recursive):       # back to the frame of the build scripts: `export` turns it again
            o.matrix_basis = HALF @ o.matrix_basis @ HALF
            if o.type == 'MESH':
                o.data.transform(HALF, shape_keys=True)
        m = Mesh()
        for side, at in ((1, front), (-1, rear)):
            if at:
                y, z = at[0] + side * .004, at[1]
                x = -side * w / 2
                m.sign([(-x, y, z), (x, y, z), (x, y, z + w / 3), (-x, y, z + w / 3)], plate)
        m.object('Plates', root)
        export(name, [root])
