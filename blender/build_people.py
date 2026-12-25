"""Passengers, pedestrians and the driver. Shape keys: Basis (stand), WalkA..WalkD, Sit, Hail."""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
from common import *
from human import badge, person, reach

M, F = 'male', 'female'
C = lambda n: 'Cloth ' + n
CAST = {
    'Person_1': (M, dict(top=C('Batik'), bottom=C('Khaki'), shoes=C('Black'), skin='Skin 1', hair='Hair', sleeve='short')),
    'Person_2': (F, dict(top=C('Teal'), bottom=C('Black'), shoes=C('Maroon'), skin='Skin 0', hijab=C('Teal'), hair='Hair')),
    'Person_3': (M, dict(top=C('Blue'), bottom=C('Denim'), shoes=C('White'), skin='Skin 2', hair='Hair', sleeve='short')),
    'Person_4': (F, dict(top=C('White'), bottom=C('School'), shoes=C('Black'), skin='Skin 1', hijab=C('White'), hair='Hair')),
    'Person_5': (M, dict(top=C('Orange'), bottom=C('Black'), shoes=C('Black'), skin='Skin 0', hair='Hair')),
    'Person_6': (F, dict(top=C('Pink'), bottom=C('Denim'), shoes=C('White'), skin='Skin 1', hair='Hair')),
    'Person_7': (M, dict(top=C('White'), bottom=C('Grey'), shoes=C('Black'), skin='Skin 2', hair='Hair')),
    'Person_8': (F, dict(top=C('Maroon'), bottom=C('Khaki'), shoes=C('Black'), skin='Skin 2', hijab=C('Pink'), hair='Hair')),
    # Satpol PP officer: khaki uniform, black vest and cap, only the words on the vest, no emblem
    'Officer': (M, dict(top=C('Olive'), bottom=C('Olive'), shoes=C('Black'), skin='Skin 1', hair='Hair', cap=C('Black'), vest=C('Black'), sleeve='long')),
}


def poses(sex):
    k = 1 if sex == M else .945
    side = lambda x: 1 if x == 'L' else -1
    foot = lambda s, y, z, toe=0: ((side(s) * .095, y * k, .085 + z), (0, -1, 0), (side(s) * .08, -1, toe))
    hand = lambda s, y, z: ((side(s) * .275 * k, y * k, z * k), (side(s) * .3, 1, 0), (0, -.35, -1), (-side(s), 0, 0))
    low = -.028
    walk = lambda a, b: dict(root=(0, 0, low - .018), lean=4, curl=dict(L=26, R=26), feet={a: foot(a, -.27, .012, .28), b: foot(b, .27, .055, -.55)}, hands={a: hand(a, .20, .86), b: hand(b, -.24, .90)})
    passing = lambda a, b: dict(root=(0, 0, low + .010), lean=4, curl=dict(L=26, R=26), feet={a: foot(a, 0, 0), b: foot(b, .06, .11, -.35)}, hands={a: hand(a, .0, .83), b: hand(b, -.04, .83)})
    thigh = lambda s: ((side(s) * .165, -.235, .175), (side(s), .5, 0), (-side(s) * .2, -1, -.18), (0, 0, -1))
    return {
        'Basis': dict(root=(0, 0, low), lean=1, curl=dict(L=22, R=22), feet={'L': foot('L', .02, 0), 'R': foot('R', -.03, 0)}, hands={'L': hand('L', -.01, .83), 'R': hand('R', -.03, .83)}),
        'WalkA': walk('L', 'R'), 'WalkB': passing('L', 'R'), 'WalkC': walk('R', 'L'), 'WalkD': passing('R', 'L'),
        'Sit': dict(root=reach(sex, .095), lean=2, curl=dict(L=16, R=16), feet={s: ((side(s) * .12, -.44 * k, -.31), (side(s) * .15, -1, .5), (side(s) * .1, -1, 0)) for s in 'LR'}, hands={s: thigh(s) for s in 'LR'}),
        'Hail': dict(root=(0, 0, low), lean=1, curl=dict(L=8, R=22), feet={'L': foot('L', .02, 0), 'R': foot('R', -.03, 0)}, hands={'L': ((.36 * k, -.30, 1.55 * k), (1, .4, -.5), (.12, -.35, 1), (0, -1, -.25)), 'R': hand('R', -.03, .83)}),
    }


if __name__ == '__main__':
    clear()
    roots = []
    for i, (name, (sex, wear)) in enumerate(CAST.items()):
        r = empty(name)
        o = person(name + '_Mesh', sex, wear, poses(sex), 3600)
        o.parent = r
        if name == 'Officer':
            for back, z in ((0, 1.27), (1, 1.33)):
                badge(o, 'Badge_%d' % back, 'satpol', .27, z, back).parent = r
        export(name, [r])
        roots.append(r)
    # the driver, seated, without forearms: those belong to the cockpit
    r = empty('Driver')
    wear = dict(top=C('Maroon'), bottom=C('Black'), shoes=C('Black'), skin='Skin 1', hair='Hair')
    spec = dict(poses(M)['Sit'], lean=6)
    spec['hands'] = {s: ((q * .22, -.42, .34), (q, .2, -.8), (0, -1, 0), (0, 0, -1)) for s, q in (('L', 1), ('R', -1))}
    o = person('Driver_Mesh', M, wear, {'Basis': spec}, 3200, lambda R: not any(b.startswith(('lowerarm', 'wrist', 'finger', 'metacarpal')) for b in R))
    o.parent = r
    export('Driver', [r])
    # another driver who shouts: seated, leaning to the window on the right with the arm out
    r = empty('Scolder')
    wear = dict(top=C('White'), bottom=C('Denim'), shoes=C('Black'), skin='Skin 1', hair='Hair', sleeve='short')
    shout = {}
    for key, (y, z, tip) in {'Basis': (-.34, .70, -.25), 'Shake': (-.46, .56, -.80)}.items():
        spec = dict(poses(M)['Sit'], lean=9, yaw=-38)
        spec['hands'] = dict(spec['hands'], R=((-.62, y, z), (-.4, .3, -1), (-.55, tip, .8 + tip * .6), (0, -1, -.2)))
        shout[key] = spec
    o = person('Scolder_Mesh', M, wear, shout, 3400)
    o.parent = r
    export('Scolder', [r])
    for i, r in enumerate(roots):
        r.location.x = i * .8 - 2.8
    bpy.ops.wm.save_as_mainfile(filepath='/tmp/people.blend')
