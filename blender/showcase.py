"""Renders the pictures of one cut of the reel with Cycles, from a trip recorded by tools/Showcase.

  python3 blender/showcase.py runs_dir out_dir shot [width height samples threads first step]
Finished pictures are kept, so a stopped render goes on where it was."""
import sys, os
HERE_DIR = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE_DIR, os.path.join(HERE_DIR, '../tools/Showcase')]
from preview import *
from mathutils import Quaternion
import plan

STRIDE = 1.35
# hips of the driver who shouts from the right front window, as in ProjectBuilder.cs
WINDOW = {'Car_Taxi': (.64, .05, .70), 'Car_Mpv': (.68, .10, .84), 'Car_Suv': (.70, .10, .94), 'Car_Angkot': (.54, .60, .96), 'Car_Angkot_02': (.54, .60, .96), 'Car_Truck': (.80, 1.75, 1.32)}
KIND = {'Sedan': 'Car_Taxi', 'Mpv': 'Car_Mpv', 'Suv': 'Car_Suv', 'Truck': 'Car_Truck'}
ROADS = json.loads((ROOT / 'Assets/Angkot3D/Resources/Angkot3D/Data/route_map.json').read_text())

LEAN = math.radians(24)


def ground(x, z):
    return 0 if any(r['minX'] <= x <= r['maxX'] and r['minZ'] <= z <= r['maxZ'] for k in ('roads', 'forecourts') for r in ROADS[k]) else .16


def lerp(a, b, f):
    return a + (b - a) * f


def between(log, t):
    """The two log entries around t and the share of the second."""
    i = min(range(len(log)), key=lambda k: abs(log[k]['t'] - t))
    i = i - 1 if log[i]['t'] > t and i else i
    j = min(i + 1, len(log) - 1)
    return log[i], log[j], min(1, max(0, (t - log[i]['t']) / max(1e-6, log[j]['t'] - log[i]['t'])))


class Player:
    def __init__(self, st, view):
        self.st = st
        self.r, self.parts, V = angkot(st, {'x': 0, 'z': 0, 'kmh': 50, 'fuel': .5}, [], view)   # needles and wheel at rest
        self.rest = {k: V(k) for k in self.parts}
        self.base = {k: o.matrix_basis.copy() for k, o in self.parts.items()}
        self.distance = 0

    def turn(self, name, R, about=None, shift=None):
        M = self.rest[name]
        c = M.translation if about is None else about
        T = Matrix.Translation(c + (shift or Vector())) @ R @ Matrix.Translation(-c)
        self.parts[name].matrix_basis = self.base[name] @ M.inverted() @ T @ M

    def pose(self, f, x, z, h, wheel, fuel, v, door):
        self.r.location, self.r.rotation_euler.z = (x, z, 0), -h
        P = self.parts
        left, right = (f['lit'] and f['signal'] == s for s in ('Left', 'Right'))
        for k, on in {'Lamp_Brake': f['braking'], 'Lamp_Reverse': f['reverse'], 'Lamp_Signal_Left': left, 'Lamp_Signal_Right': right, 'Tell_Signal_Left': left, 'Tell_Signal_Right': right}.items():
            P[k].hide_render = not on
        dents = dict(zip(('Front', 'Left', 'Right', 'Rear'), f['dents']))
        for k, o in P.items():
            if k.startswith('Damage'):
                o.hide_render = not dents[{'DamageSide_Left': 'Left', 'DamageSide_Right': 'Right', 'DamageRear_Scratch': 'Rear', 'DamageFront_Scratch': 'Front'}[k]]
            if o.type == 'MESH' and o.data.shape_keys:
                for side, much in dents.items():
                    q = o.data.shape_keys.key_blocks.get('Collision damage ' + side)
                    if q:
                        q.value = much
        rad = math.radians
        deg = max(-60, min(60, math.degrees(wheel) / 12 * 60))
        hub, ax = self.rest['ANGKOT_SteeringWheel'].translation, self.rest['SteeringAxis'].translation
        self.turn('ANGKOT_SteeringWheel', Matrix.Rotation(rad(-deg), 4, (ax - hub).normalized()))
        arm = P['ANGKOT_DriverArms'].data.shape_keys.key_blocks
        for side, s in (('SteerRight', 1), ('SteerLeft', -1)):
            a = max(0, deg * s)
            arm[side + '30'].value, arm[side + '60'].value = max(0, 1 - abs(a - 30) / 30), max(0, (a - 30) / 30)
        dial = Vector((0, -math.sin(rad(66)), math.cos(rad(66))))
        self.turn('Analog speed needle', Matrix.Rotation(rad(120 - 240 * min(1, abs(v) * 3.6 / 100)), 4, dial))
        self.turn('Analog fuel needle', Matrix.Rotation(rad(50 - 100 * fuel), 4, dial))
        roll = Matrix.Rotation(-(x + z) / .29, 4, 'X')
        for w in ('FL', 'FR', 'RL', 'RR'):
            if 'ANGKOT_Wheel_' + w in P:
                self.turn('ANGKOT_Wheel_' + w, (Matrix.Rotation(-wheel, 4, 'Z') if w[0] == 'F' else Matrix()) @ roll)
        self.turn('ANGKOT_SlidingDoor', Matrix(), shift=Vector((-.07 * min(1, door * 5), -.74 * door, 0)))

    def seat(self, i):
        yaw = 0 if i == 0 else math.radians(-90 if i <= 5 else 90)
        return Matrix.LocRotScale(Vector(self.r.location), self.r.rotation_euler, None) @ Matrix.Translation(self.rest['PassengerSeat_%02d' % (i + 1)].translation) @ Matrix.Rotation(math.pi - yaw, 4, 'Z')


class Crowd:
    """Cars and people of the log. Each one keeps its model for as long as the shot lasts."""
    def __init__(self, st):
        self.st, self.all, self.shout = st, {}, {}

    def get(self, key, model):
        if key not in self.all:
            o, _ = self.st.put(model, 0, 0)
            o.rotation_mode = 'XYZ'
            keys = []
            for c in self.st.deep(o):
                if c.type == 'MESH' and c.data.shape_keys:
                    c.data = c.data.copy()
                    keys.append(c.data.shape_keys.key_blocks)
            glow = []
            if key[0] == 'car':
                n, bike = .3 + .7 * self.st.night, model.startswith('Rider')
                frame = empty('frame')
                o.parent, o.rotation_euler.z = frame, math.pi
                for s in ((0,) if bike else (-.6, .6)):
                    L = 1.0 if bike else 2.35
                    self.st.light('SPOT', (s, L, .72), 170 * n, (1, .93, .82), .06, (0, 1, -.10), 60, .8, frame)
                    glow.append(self.st.light('POINT', (s, -L - .15, .85), 2.4 * n, (1, .04, .02), .05, parent=frame))
                o = frame
                if model in WINDOW:
                    d, _ = self.st.put('Scolder', *WINDOW[model][:2], height=WINDOW[model][2])
                    d.parent, d.rotation_euler = frame, (0, -LEAN, math.pi)      # out of the window, head in the open
                    self.shout[key] = d, [c.data.shape_keys.key_blocks for c in self.st.deep(d) if c.type == 'MESH']
            self.all[key] = o, keys, glow
        return self.all[key]

    def show(self, a, b, f, player):
        seen, lit, angry, feels = set(), set(), set(), {}
        later = {k: {q[0]: q for q in b[k]} for k in ('cars', 'walkers', 'riders')}
        for c in a['cars']:
            d = later['cars'].get(c[0], c)
            number = int(c[0][1:])
            key = 'car', c[0]
            o, _, glow = self.get(key, KIND.get(c[1]) or ('Car_Angkot' + ('_02' if number % 3 == 0 else '') if c[1] == 'Angkot' else 'Rider_' + 'ABC'[number % 3]))
            turn = (d[4] - c[4] + math.pi) % (2 * math.pi) - math.pi
            o.location, o.rotation_euler = (lerp(c[2], d[2], f), lerp(c[3], d[3], f), 0), (0, 0, -(c[4] + turn * f))
            far = math.hypot(c[2] - a['x'], c[3] - a['z'])
            for g in glow:
                if g.data.type == 'POINT':
                    g.data.energy = (7 if c[6] else 2.4) * (.3 + .7 * self.st.night)
                elif c[7] > 0:           # flashes the head lights while shouting
                    g.data.energy = (560 if c[7] % .5 > .25 else 90) * (.3 + .7 * self.st.night)
            # lamps of far cars light nothing that can be seen, but cost time
            (seen if far < 260 else set()).add(key)
            (lit if far < 75 else set()).add(key)
            talks = a.get('foot') and a['foot']['with'] == c[0] and not (a['foot']['moving'] and c[7] > 0)
            if (c[7] > 0 or talks) and key in self.shout:
                angry.add(key)
                for k in self.shout[key][1]: k['Shake'].value, k['Calm'].value = (.5 + .5 * math.sin(c[7] * 11), 0) if c[7] > 0 else (0, 1)
        for kind in ('walkers', 'riders'):
            for p in a[kind]:
                q = later[kind].get(p[0], p)
                key = kind, p[0]
                o, keys, _ = self.get(key, 'Person_%d' % (p[1] % 8 + 1))
                x, z = lerp(p[2], q[2], f), lerp(p[3], q[3], f)
                feels[key] = p[7] if len(p) > 7 else 'Calm'
                inside = kind == 'riders' and p[5] >= 0
                moving = math.hypot(q[2] - p[2], q[3] - p[3]) > .01 and not inside
                if inside:
                    o.matrix_basis = player.seat(p[5])
                else:
                    o.location, o.rotation_euler = (x, z, ground(x, z)), (0, 0, math.pi - p[4])
                phase = (abs(x) + abs(z)) / STRIDE % 1 * 4
                for k in keys:
                    for i, n in enumerate(('WalkA', 'WalkB', 'WalkC', 'WalkD')):
                        w = 1 - abs((phase - i + 2) % 4 - 2)
                        k[n].value = max(0, w) if moving else 0
                    k['Sit'].value = inside and feels[key] == 'Calm'
                    for n in ('Happy', 'Scared', 'Angry'):
                        k['Sit' + n].value = inside and feels[key] == n
                    k['Hail'].value = .85 if kind == 'walkers' and p[5] else .85 if kind == 'riders' and p[6] == 'Hailing' and not moving else 0
                seen.add(key)
        if a.get('foot'):
            p, q = a['foot'], b['foot'] or a['foot']
            o, keys, _ = self.get(('driver', 0), 'Driver_Foot')
            x, z = lerp(p['x'], q['x'], f), lerp(p['z'], q['z'], f)
            o.location, o.rotation_euler = (x, z, ground(x, z)), (0, 0, math.pi - p['h'])
            phase = (abs(x) + abs(z)) / STRIDE % 1 * 4
            for k in keys:
                for i, n in enumerate(('WalkA', 'WalkB', 'WalkC', 'WalkD')):
                    k[n].value = max(0, 1 - abs((phase - i + 2) % 4 - 2)) if p['moving'] else 0
                k['Sorry'].value = p['sorry']
            seen.add(('driver', 0))
        p, q = a['officer'], b['officer']
        o, keys, _ = self.get(('officer', 0), 'Officer')
        x, z = lerp(p[0], q[0], f), lerp(p[1], q[1], f)
        o.location, o.rotation_euler = (x, z, ground(x, z)), (0, 0, math.pi - p[2])
        phase = (abs(x) + abs(z)) / STRIDE % 1 * 4
        for k in keys:
            for i, n in enumerate(('WalkA', 'WalkB', 'WalkC', 'WalkD')):
                k[n].value = max(0, 1 - abs((phase - i + 2) % 4 - 2)) if p[4] else 0
            k['Hail'].value = .75 + .25 * math.sin(a['t'] * 7) if p[3] == 'Ordering' else 0
        seen.add(('officer', 0))
        for key, (o, _, _) in self.all.items():
            for c in self.st.deep(o):
                c.hide_render = key not in seen or c.type == 'LIGHT' and key not in lit
            if key in self.shout:
                for c in (self.shout[key][0], *self.st.deep(self.shout[key][0])):
                    c.hide_render = key not in angry


class Rig:
    """CameraRig.cs: the driver's eye, the camera behind the angkot and the glide between them."""
    def __init__(self, st, me):
        self.sc, self.eye = st.sc, me.rest['EyePoint'].translation
        cam = bpy.data.cameras.new('c')
        self.o = link(bpy.data.objects.new('c', cam))
        self.o.rotation_mode = 'QUATERNION'
        cam.sensor_fit, cam.clip_start, cam.clip_end = 'VERTICAL', .04, 400
        st.sc.camera = self.o
        self.base = st.sc.view_settings.exposure
        self.cabin = [c for c in me.r.children if c.type == 'LIGHT' and abs(c.location.z - 1.68) < .001]
        first = {c for c in st.deep(me.r)}
        self.driver = [c for c in first if c.type == 'MESH' and self.root(c, me.r).name.startswith('load Driver')]
        self.arms = me.parts['ANGKOT_DriverArms']
        assert self.cabin and self.driver

    @staticmethod
    def root(o, r):
        while o.parent != r:
            o = o.parent
        return o

    @staticmethod
    def look(yaw, down, roll):
        d = Vector((math.sin(yaw) * math.cos(down), math.cos(yaw) * math.cos(down), -math.sin(down)))
        return d.to_track_quat('-Z', 'Y') @ Quaternion((0, 0, 1), roll)

    def zoom(self):
        """CameraRig.SidewaysFov: a picture on its side needs less height."""
        return .74 if self.sc.render.resolution_x > self.sc.render.resolution_y else 1

    def talk(self, foot):
        """CameraRig.WatchTheTalk: both people from the front, the seat in the angkot is empty."""
        eye, look = Vector((*foot['eye'], 1.75)), Vector((*foot['look'], 1.2))
        self.o.location, self.o.rotation_quaternion, self.o.data.angle = eye, (look - eye).to_track_quat('-Z', 'Y'), math.radians(56) * self.zoom()
        for c in (*self.driver, *self.cabin, self.arms):
            c.hide_render = True
        self.sc.view_settings.exposure = self.base + .65

    def pose(self, g, t, x, z, h, wheel, v):
        self.arms.hide_render = False
        rad = math.radians
        b = g['blend'] * g['blend'] * (3 - 2 * g['blend'])
        q = lambda k: math.sin(t * 24 * 1.7 + k) * .6 + math.sin(t * 24 * 2.9 + 2 * k) * .4
        jolt = min(1, v * 3.6 / 45) * .0035 + g['shake'] * .045
        rattle = Vector((q(0) * jolt, 0, q(7) * jolt))
        car, behind = (Matrix.Rotation(-a, 3, 'Z') for a in (h, g['yaw']))
        here = Vector((x, z, 0))
        turned, turn = g.get('turned', 0), rad(g.get('round', 0))          # "Cek spion"
        head = g.get('head', 0) * (1 - turned)                              # the player turns the head
        aside = abs(head) / 105
        eye = here + car @ (self.eye + rattle + Vector((-.32, -.38, .10)) * turned + Vector((0, .10, .02)) * aside)
        back = here + behind @ (Vector((-1.3 * g['wide'], -6.3 - 3.4 * g['wide'] - min(1.2, v * 3.6 * .02), 2.75 + .8 * g['wide'])) + 2 * rattle)
        inside = self.look(h + (rad(-5.5 + g['glance']) + wheel * .25) * (1 - turned - aside) + rad(head) + turn, rad(lerp(6.5 + g["pitch"] + g.get('nod', 0), 6, turned)), rad(-g['roll']) * (1 - turned))
        outside = b > .25
        self.o.location = (here + behind @ Vector((0, -4.1, 2.35))).lerp(back, (b - .25) / .75) if outside else eye
        self.o.rotation_quaternion = self.look(g['yaw'] + turn, rad(lerp(9.4, 5, turned)), 0) if outside else inside
        self.o.data.angle = rad(56 if outside else lerp(72, 100, turned)) * self.zoom()      # wider when looking back, to see the faces on both benches
        for c in self.driver:
            c.hide_render = b <= .25
        for c in self.cabin:
            c.hide_render = outside
        self.sc.view_settings.exposure = self.base + (.65 if outside else .85)     # small phone pictures need a little more


def film(runs, out, name, W, H, spp, threads, first, step):
    # a cut of the reel, or run@second for one picture out of a recorded trip
    shot = dict(id=name, run=name.split('@')[0], t=float(name.split('@')[1]), sec=1 / plan.FPS) if '@' in name else next(s for s in plan.SHOTS if s['id'] == name)
    out.mkdir(parents=True, exist_ok=True)
    todo = [i for i in range(first, plan.frames(shot), step) if not (out / ('%s_%04d.png' % (name, i))).exists()]
    if not todo:
        return
    log = json.loads((runs / (shot['run'] + '.json')).read_text())['frames']
    middle = between(log, plan.moment(shot, plan.frames(shot) // 2))[0]
    Stage.main = middle['main']
    Stage.here = middle['x'], middle['z'], 125
    st = Stage(middle['night'])
    me, crowd = Player(st, 'play'), Crowd(st)
    ambient(st)
    if shot.get('rain'):
        for m in bpy.data.materials:
            if m.name.startswith(('Asphalt', 'Zebra', 'Pavers')) and m.use_nodes:
                for q in m.node_tree.nodes:
                    if q.type == 'MATH' and q.operation == 'MULTIPLY_ADD':
                        q.inputs[2].default_value, q.use_clamp = .52, True
    sc = st.sc
    settings(sc, 'play', W, H, spp)
    rig = Rig(st, me)
    sc.cycles.max_bounces, sc.cycles.glossy_bounces = 4, 2
    # half the time for a picture that looks the same: no light tree, and ambient light instead of the last bounces
    sc.cycles.use_light_tree, sc.cycles.transparent_max_bounces = False, 12
    sc.cycles.use_fast_gi, sc.cycles.fast_gi_method, sc.cycles.ao_bounces_render = True, 'REPLACE', 1
    sc.render.use_persistent_data = True
    sc.render.threads_mode, sc.render.threads = 'FIXED', threads
    for i in todo:
        t = plan.moment(shot, i)
        a, b, f = between(log, t)
        mid = lambda k: lerp(a[k], b[k], f)
        x, z, h, wheel, v = (mid(k) for k in ('x', 'z', 'h', 'wheel', 'v'))
        me.pose(a, x, z, h, wheel, mid('fuel') / a['tank'], v, mid('door'))
        crowd.show(a, b, f, me)
        rig.pose({k: lerp(a['rig'][k], b['rig'][k], f) for k in a['rig'] if k != 'rear'}, t, x, z, h, wheel, v)
        if a.get('foot'):
            rig.talk(a['foot'])
        part = out / ('%s_%04d.part.png' % (name, i))
        sc.render.filepath = str(part)
        bpy.ops.render.render(write_still=True)
        part.rename(part.with_name('%s_%04d.png' % (name, i)))


if __name__ == '__main__':
    a = sys.argv
    n = [int(v) for v in a[4:]] + [480, 1040, 6, 2, 0, 1][len(a) - 4:]
    film(Path(a[1]).resolve(), Path(a[2]).resolve(), a[3], *n)
