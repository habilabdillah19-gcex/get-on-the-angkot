"""Passengers, pedestrians and the driver. Shape keys: Basis (stand), WalkA..WalkD, Sit, Hail,
and the ways to sit that show a feeling: SitHappy, SitScared, SitAngry.
Blink, Talk, Smile and Glum move only the face and are added to any of them."""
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


# the same driver in the seat and on foot
DRIVER = dict(top=C('Maroon'), bottom=C('Denim'), shoes=C('Black'), sole=C('White'), skin='Skin 1', hair='Hair', cap=C('Black'), peak=True, collar=C('Maroon'), towel=C('White'), moustache=True)


def poses(sex):
    k = 1 if sex == M else .945
    side = lambda x: 1 if x == 'L' else -1
    foot = lambda s, y, z, toe=0: ((side(s) * .095, y * k, .085 + z), (0, -1, 0), (side(s) * .08, -1, toe))
    hand = lambda s, y, z: ((side(s) * .245 * k, y * k, z * k), (side(s) * .2, 1, 0), (0, -.35, -1), (-side(s), 0, 0))
    low = -.028
    walk = lambda a, b: dict(root=(0, 0, low - .018), lean=4, curl=dict(L=36, R=36), feet={a: foot(a, -.27, .012, .28), b: foot(b, .27, .055, -.55)}, hands={a: hand(a, .20, .86), b: hand(b, -.24, .90)})
    passing = lambda a, b: dict(root=(0, 0, low + .010), lean=4, curl=dict(L=36, R=36), feet={a: foot(a, 0, 0), b: foot(b, .06, .11, -.35)}, hands={a: hand(a, .0, .83), b: hand(b, -.04, .83)})
    thigh = lambda s: ((side(s) * .165, -.235, .175), (side(s), .5, 0), (-side(s) * .2, -1, -.18), (0, 0, -1))
    sit = dict(root=reach(sex, .095), lean=2, curl=dict(L=16, R=16), feet={s: ((side(s) * .12, -.44 * k, -.31), (side(s) * .15, -1, .5), (side(s) * .1, -1, 0)) for s in 'LR'}, hands={s: thigh(s) for s in 'LR'})
    grip = ((-.33, -.20, .80 * k), (-.8, .3, -.6), (-.1, -.25, 1), (0, -1, .2))                 # holds on to the window rail
    chest = ((.10, -.235, .47 * k), (1, .1, -.7), (-1, -.1, .35), (0, 1, 0))
    ask = ((-.27, -.43, .44 * k), (-.7, .4, -1), (-.25, -1, .25), (0, .25, 1))                   # open hand: come on!
    return {
        'Basis': dict(root=(0, 0, low), lean=1, curl=dict(L=34, R=34), feet={'L': foot('L', .02, 0), 'R': foot('R', -.03, 0)}, hands={'L': hand('L', -.01, .83), 'R': hand('R', -.03, .83)}),
        'WalkA': walk('L', 'R'), 'WalkB': passing('L', 'R'), 'WalkC': walk('R', 'L'), 'WalkD': passing('R', 'L'),
        'Sit': sit,
        'SitHappy': dict(sit, lean=0, nod=-4, face=dict(smile=1, raised=.3, teeth=.8, open=.12)),
        'SitScared': dict(sit, lean=-5, nod=6, curl=dict(L=30, R=70), hands=dict(L=chest, R=grip), face=dict(open=.75, raised=1, worry=1, smile=-.3)),
        'SitAngry': dict(sit, lean=10, nod=-3, curl=dict(L=16, R=10), hands=dict(L=thigh('L'), R=ask), face=dict(open=.4, frown=1, smile=-.8, teeth=.6)),
        'Hail': dict(root=(0, 0, low), lean=1, curl=dict(L=8, R=22), feet={'L': foot('L', .02, 0), 'R': foot('R', -.03, 0)}, hands={'L': ((.36 * k, -.30, 1.55 * k), (1, .4, -.5), (.12, -.35, 1), (0, -1, -.25)), 'R': hand('R', -.03, .83)}),
    }


if __name__ == '__main__':
    clear()
    roots = []
    for i, (name, (sex, wear)) in enumerate(CAST.items()):
        r = empty(name)
        o = person(name + '_Mesh', sex, wear, poses(sex), 6400, alive=True)
        o.parent = r
        if name == 'Officer':
            for back, z in ((0, 1.27), (1, 1.33)):
                badge(o, 'Badge_%d' % back, 'satpol', .27, z, back).parent = r
        export(name, [r])
        roots.append(r)
    # the driver, seated, without forearms: those belong to the cockpit
    r = empty('Driver')
    spec = dict(poses(M)['Sit'], lean=6)
    spec['hands'] = {s: ((q * .22, -.42, .34), (q, .2, -.8), (0, -1, 0), (0, 0, -1)) for s, q in (('L', 1), ('R', -1))}
    o = person('Driver_Mesh', M, {k: v for k, v in DRIVER.items() if k != 'towel'}, {'Basis': spec}, 3200, lambda R: not any(b.startswith(('lowerarm', 'wrist', 'finger', 'metacarpal')) for b in R))
    o.parent = r
    export('Driver', [r])
    # the same driver on foot: walks over to somebody and says sorry with both palms together
    r = empty('Driver_Foot')
    walk = {k: v for k, v in poses(M).items() if not k.startswith('Sit')}
    palms = {s: ((q * .030, -.27, 1.17), (q, .3, -.7), (0, -.25, 1), (-q, 0, 0)) for s, q in (('L', 1), ('R', -1))}
    walk['Sorry'] = dict(walk['Basis'], lean=9, nod=16, curl=dict(L=5, R=5), hands=palms, face=dict(raised=.3, worry=1, smile=-.35))
    o = person('Driver_Foot_Mesh', M, DRIVER, walk, 11600, alive=True)
    o.parent = r
    export('Driver_Foot', [r])
    # another driver who shouts: seated, leaning to the window on the right with the arm out
    r = empty('Scolder')
    wear = dict(top=C('White'), bottom=C('Denim'), shoes=C('Black'), skin='Skin 1', hair='Hair', sleeve='short')
    shout = {}
    for key, (y, z, tip) in {'Basis': (-.34, .70, -.25), 'Shake': (-.46, .56, -.80)}.items():
        spec = dict(poses(M)['Sit'], lean=9, yaw=-38)
        spec['hands'] = dict(spec['hands'], R=((-.62, y, z), (-.4, .3, -1), (-.55, tip, .8 + tip * .6), (0, -1, -.2)))
        shout[key] = spec
    shout['Basis']['face'], shout['Shake']['face'] = dict(open=.35, frown=1, smile=-.6, teeth=.6), dict(open=.9, frown=1, smile=-.5, teeth=.8)
    # and who listens: the arm rests on the window
    shout['Calm'] = dict(shout['Basis'], lean=6, face=dict(smile=.35, raised=.2), curl=dict(L=16, R=20), hands=dict(poses(M)['Sit']['hands'], R=((-.56, -.30, .46), (-.5, .5, -.4), (-.35, -1, -.15), (0, -.1, -1))))
    o = person('Scolder_Mesh', M, wear, shout, 4600)
    o.parent = r
    export('Scolder', [r])
    for i, r in enumerate(roots):
        r.location.x = i * .8 - 2.8
    bpy.ops.wm.save_as_mainfile(filepath='/tmp/people.blend')
