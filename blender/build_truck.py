"""Small box truck for the traffic, no brand. Same frame as every model: X right, Y forward."""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from common import *

if __name__ == '__main__':
    clear()
    root = empty('Car_Truck')
    m = Mesh()
    W = .93
    # cab: side outline from the bumper over the windscreen to the back wall
    side = [(2.72, .42), (2.78, .62), (2.78, 1.02), (2.70, 1.24), (2.36, 2.02), (2.24, 2.12), (1.30, 2.14), (1.22, 2.06), (1.22, .42)]
    rows = []
    for x, k in ((-W, .965), (-W + .05, 1), (0, 1.012), (W - .05, 1), (W, .965)):
        c = Vector((0, 1.9, 1.25))
        rows.append([Vector((x, c.y + (y - c.y) * k, c.z + (z - c.z) * k)) for y, z in side])
    m.grid(rows, 'Paint Yellow', close=True, flip=True)
    m.face(rows[0], 'Paint Yellow')
    m.face(rows[-1][::-1], 'Paint Yellow')
    f = lambda z: 2.78 + .006 if z < 1.02 else 2.78 - .08 * (z - 1.02) / .22 if z < 1.24 else 2.70 - .34 * (z - 1.24) / .78
    scr = [[Vector((x, f(z) + .018, z)) for x in (-.80, -.4, 0, .4, .80)] for z in (1.30, 1.5, 1.75, 1.96)]
    m.grid(scr, 'Car glass', flip=False)
    m.grid(scr, 'Car glass', flip=True)
    for s in (-1, 1):
        x = s * (W + .008)
        q = [Vector((x, 2.50, 1.30)), Vector((x, 1.50, 1.30)), Vector((x, 1.50, 1.95)), Vector((x, 2.26, 1.95))]
        m.face(q if s < 0 else q[::-1], 'Car glass')
        for y0, y1, z0, z1 in ((2.58, 1.42, .60, .612), (1.42, 1.408, .60, 2.0)):
            m.box((x, (y0 + y1) / 2, (z0 + z1) / 2), (.008, abs(y0 - y1), z1 - z0), 'Trim')
        m.box((x, 1.56, 1.12), (.03, .16, .035), 'Black plastic')
        m.tube([(s * .92, 2.62, 1.36), (s * 1.08, 2.68, 1.40), (s * 1.10, 2.68, 1.72)], .014, 'Black plastic', 6)
        m.box((s * 1.10, 2.69, 1.62), (.17, .05, .32), 'Black plastic')
        m.box((s * .70, 2.80, .80), (.30, .03, .17), 'Head lamp')
        m.box((s * .87, 2.79, .80), (.05, .05, .17), 'Indicator lamp')
        m.box((s * .70, -2.80, .72), (.32, .05, .13), 'Tail lamp')
        m.box((s * .46, -2.80, .72), (.14, .05, .13), 'Indicator lamp')
        m.box((s * .40, -.75, .52), (.09, 3.9, .16), 'Dark steel')
        m.box((s * .86, -.10, .52), (.05, 1.1, .34), 'Trim')
        for y, r in ((1.95, .37), (-1.62, .37)):
            w = .11 if y > 0 else .19
            m.lathe((s * (.90 - w), y, r), (s, 0, 0), [(-w, r * .6), (-w, r * .95), (-w * .8, r), (w * .8, r), (w, r * .95), (w, r * .62), (w * .5, r * .56), (w * .4, r * .2), (w * .7, 0)], 'Rubber', 28)
            m.lathe((s * (.90 - w), y, r), (s, 0, 0), [(w * 1.01, r * .60), (w * .55, r * .54), (w * .45, r * .25), (w * .8, r * .2), (w * .8, 0)], 'Alloy', 24)
        a = [Vector((s * (W + .012), 1.95 + .47 * math.cos(t), .37 + .47 * math.sin(t))) for t in (math.pi * i / 14 for i in range(15))]
        m.face(a if s > 0 else a[::-1], 'Trim')
    m.box((0, 2.80, .50), (1.84, .14, .22), 'Dash light')
    m.box((0, 2.795, .82), (1.02, .02, .16), 'Black plastic')
    m.sign([Vector((.20, 2.875, .44)), Vector((-.20, 2.875, .44)), Vector((-.20, 2.875, .56)), Vector((.20, 2.875, .56))], 'plat_truk')
    # cargo box with frame, ribs and rear doors
    m.box((0, -.88, 1.72), (1.88, 3.84, 1.96), 'Paint White')
    for s in (-1, 1):
        for i in range(13):
            m.box((s * .945, -2.70 + .305 * i, 1.72), (.018, .035, 1.90), 'Paint Silver')
        for z in (.77, 2.68):
            m.box((s * .945, -.88, z), (.04, 3.88, .07), 'Alloy')
        m.box((s * .92, -2.81, 1.72), (.07, .05, 1.96), 'Alloy')
        m.tube([(s * .30, -2.835, .82), (s * .30, -2.835, 2.6)], .014, 'Steel', 6)
        m.box((s * .47, -2.81, 1.72), (.82, .02, 1.80), 'Paint Silver')
    m.box((0, -2.80, .55), (1.80, .10, .10), 'Dark steel')
    m.sign([Vector((-.20, -2.856, .49)), Vector((.20, -2.856, .49)), Vector((.20, -2.856, .61)), Vector((-.20, -2.856, .61))], 'plat_truk')
    o = m.object('Car_Truck_Mesh', root)
    soft(o, 32)
    export('Car_Truck', [root])
