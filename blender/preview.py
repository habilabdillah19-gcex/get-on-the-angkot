"""Preview renders of the exported FBX files with Cycles. These are renders, not gameplay.

  python3 blender/preview.py shot.json out.png [width height samples]
shot: {night 0..1, view, player {...}, cars [...], people [...], seated [...]}"""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
import common
from common import *


def load(name, root):
    old = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(MODELS / (name + '.fbx')))
    new = [o for o in bpy.data.objects if o not in old]
    tops = [o for o in new if o.parent is None]
    holder = empty('load ' + name, parent=root)
    for o in tops:
        o.parent = holder
    for o in new:
        for s in o.material_slots:
            s.material = material(s.material.name.split('.')[0].replace('imported ', ''))
    return holder, {o.name.split('.')[0]: o for o in new}


def clone(h):
    q = h.copy()
    link(q)
    for c in h.children:
        k = clone(c)
        k.parent = q
    return q


MAP = json.loads((ROOT / 'Assets/Angkot3D/Resources/Angkot3D/Data/route_map.json').read_text())


class Stage:
    here = None      # (x, z, reach): lamps further away than reach are left out, which saves time and noise

    def near(self, z0, z1):
        return not self.here or z0 < self.here[1] + 340 and z1 > self.here[1] - 130

    def lit(self, x, z):
        return not self.here or math.hypot(x - self.here[0], z - self.here[1]) < self.here[2]

    def __init__(self, night):
        clear()
        common.NIGHT = night
        self.night = night
        self.turn = empty('Unity frame')
        self.turn.rotation_euler.z = math.pi             # undoes the half turn of `export`
        self.lib = {}
        sc = self.sc = bpy.context.scene
        w = sc.world = bpy.data.worlds.new('w')
        w.use_nodes = True
        n, l = w.node_tree.nodes, w.node_tree.links
        bg = n['Background']
        mix = n.new('ShaderNodeMix')
        mix.data_type = 'RGBA'
        mix.inputs[0].default_value = night
        co, mp = n.new('ShaderNodeTexCoord'), n.new('ShaderNodeMapping')
        mp.inputs['Rotation'].default_value[2] = 0
        l.new(co.outputs['Generated'], mp.inputs[0])
        for i, f in ((6, 'SkyDusk.hdr'), (7, 'SkyNight.hdr')):
            t = n.new('ShaderNodeTexEnvironment')
            t.image = bpy.data.images.load(str(TEXTURES / f))
            l.new(mp.outputs[0], t.inputs[0])
            l.new(t.outputs[0], mix.inputs[i])
        l.new(mix.outputs[2], bg.inputs[0])
        bg.inputs[1].default_value = .85 + .5 * night
        for name in ('Route_Ground', 'Route_Places', 'Kapten_Muslihat'):
            if name == 'Kapten_Muslihat' and not self.near(2331, 2880):
                continue
            _, parts = load(name, self.turn)
            bpy.context.view_layer.update()
            for o in parts.values():                     # as in the game: only the stretch round the angkot
                y = [(o.matrix_world @ Vector(c)).y for c in o.bound_box]
                if not self.near(min(y), max(y)):
                    bpy.data.objects.remove(o)
        for p in json.loads((ROOT / 'Assets/Angkot3D/Resources/Angkot3D/Data/props.json').read_text())['props']:
            if not self.near(p['z'], p['z']):
                continue
            o, parts = self.put(p['model'], p['x'], p['z'], p['yaw'], p['scale'])
            if 'stretch' in p:
                o.scale = (p['stretch'], p['deep'], 1)
            if p['model'] == 'StreetLamp' and self.lit(p['x'], p['z']):
                self.lamp(o)
            if p.get('signal'):
                show = 'Red' if p.get('cross') else getattr(self, 'main', 'Green')
                for c in self.deep(o):
                    if c.name.startswith('Signal_') and 'Mesh' not in c.name:
                        c.hide_render = show not in c.name

    def deep(self, o):
        return [x for c in o.children for x in (c, *self.deep(c))]

    def put(self, model, x, y, yaw=0, scale=1.0, height=0.0):
        if model not in self.lib:
            h, parts = load(model, None)
            self.lib[model] = h
            for o in (h, *self.deep(h)):
                o.hide_render = True
        o = clone(self.lib[model])
        for c in (o, *self.deep(o)):
            c.hide_render = False
        o.parent = None
        o.location = (x, y, height)
        o.rotation_euler = (0, 0, math.pi - math.radians(yaw))
        o.scale = (scale,) * 3
        return o, None

    def light(self, kind, loc, power, color, size=.1, aim=None, angle=130, blend=.6, parent=None):
        d = bpy.data.lights.new('l', kind)
        d.energy, d.color = power, color
        d.shadow_soft_size = size
        if kind == 'SPOT':
            d.spot_size, d.spot_blend = math.radians(angle), blend
        o = link(bpy.data.objects.new('l', d))
        o.location = loc
        o.rotation_euler = (Vector(aim or (0, 0, -1))).to_track_quat('-Z', 'Y').to_euler()
        o.parent = parent
        return o

    def lamp(self, o):
        for c in self.deep(o):
            if c.name.startswith('LampHead'):
                bpy.context.view_layer.update()
                p = c.matrix_world.translation
                self.light('SPOT', (p.x, p.y, 7.5), 120 + 1500 * self.night, (1, .72, .42), .12, angle=150)


def angkot(st, p, seated, view):
    h, parts = load('Angkot', None)
    r = empty('player')
    h.parent = r
    h.rotation_euler.z = math.pi
    r.location = (p['x'], p['z'], 0)
    r.rotation_euler.z = -math.radians(p.get('yaw', 0))
    on = {'Lamp_Head': True, 'Lamp_Tail': True, 'Lamp_Brake': p.get('brake'), 'Lamp_Reverse': False, 'Lamp_Signal_Left': p.get('signal') == 'left', 'Lamp_Signal_Right': p.get('signal') == 'right',
          'Tell_Signal_Left': p.get('signal') == 'left', 'Tell_Signal_Right': p.get('signal') == 'right'}
    for k, v in on.items():
        parts[k].hide_render = not v
    dents = p.get('dents', {})
    for k, o in parts.items():
        if k.startswith('Damage'):
            o.hide_render = not dents.get({'DamageSide_Left': 'Left', 'DamageSide_Right': 'Right', 'DamageRear_Scratch': 'Rear', 'DamageFront_Scratch': 'Front'}[k])
        if o.type == 'MESH' and o.data.shape_keys:
            for z, v in dents.items():
                q = o.data.shape_keys.key_blocks.get('Collision damage ' + z)
                if q:
                    q.value = v
    bpy.context.view_layer.update()
    V = lambda n: r.matrix_world.inverted() @ parts[n].matrix_world

    def spin(name, axis, deg):
        o = parts[name]
        M = V(name)
        R3 = Matrix.Translation(M.translation) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-M.translation)
        o.matrix_world = r.matrix_world @ R3 @ M
    hub, ax = V('ANGKOT_SteeringWheel').translation, V('SteeringAxis').translation
    deg = p.get('steer', 0) * 60
    spin('ANGKOT_SteeringWheel', (ax - hub).normalized(), -deg)
    arm = parts['ANGKOT_DriverArms'].data.shape_keys.key_blocks
    side = 'SteerRight' if deg > 0 else 'SteerLeft'
    a = abs(deg)
    arm[side + '30'].value = max(0, 1 - abs(a - 30) / 30)
    arm[side + '60'].value = max(0, (a - 30) / 30)
    dial = Vector((0, -math.sin(math.radians(66)), math.cos(math.radians(66))))
    spin('Analog speed needle', dial, 120 - 240 * min(1, p.get('kmh', 0) / 100))
    spin('Analog fuel needle', dial, 50 - 100 * p.get('fuel', .6))
    for w in ('FL', 'FR'):
        spin('ANGKOT_Wheel_' + w, 'Z', -p.get('steer', 0) * 28)
    if p.get('door'):
        o = parts['ANGKOT_SlidingDoor']
        t = p['door']
        o.matrix_world = r.matrix_world @ Matrix.Translation((-.07 * min(1, t * 5), -.74 * t, 0)) @ V('ANGKOT_SlidingDoor')
    exterior = view != 'pov'
    for i, who in enumerate(seated):
        if who:
            person(st, who, 'Sit', V('PassengerSeat_%02d' % (i + 1)), r)
    if exterior:
        d, _ = load('Driver', None)
        d.parent = r
        M = V('DriverSeat')
        d.matrix_basis = M @ Matrix.Rotation(math.pi, 4, 'Z') if False else Matrix.Translation(M.translation) @ Matrix.Rotation(math.pi, 4, 'Z')
    # light from the car
    n = .25 + .75 * st.night
    for s in (-1, 1):
        st.light('SPOT', (s * .60, 2.22, .74), 260 * n, (1, .90, .74), .06, (0, 1, -.10), 62, .8, r)
    if view in ('pov', 'play'):
        st.light('POINT', (.05, .55, 1.68), 2.2, (1, .74, .62), .25, parent=r)
    st.light('POINT', (0, -.75, 1.74), 1.5 + 5 * st.night, (1, .84, .62), .06, parent=r)
    return r, parts, V


def person(st, who, pose, M=None, parent=None, walk=None):
    h, parts = load(who, None)
    for o in parts.values():
        if o.type == 'MESH':
            k = o.data.shape_keys.key_blocks
            if walk is not None:
                keys = ('WalkA', 'WalkB', 'WalkC', 'WalkD')
                t = walk % 1 * 4
                i = int(t)
                f = t - i
                k[keys[i]].value, k[keys[(i + 1) % 4]].value = 1 - f, f
            elif pose != 'Basis':
                k[pose].value = 1
    if M is not None:
        # seat anchors carry the half turn of the export, as in Unity
        h.parent = parent
        x = M.to_3x3() @ Vector((0, -1, 0))
        yaw = math.atan2(-x.x, x.y)
        h.matrix_basis = Matrix.Translation(M.translation) @ Matrix.Rotation(yaw + math.pi, 4, 'Z')
    return h


def ambient(st):
    # shop fronts, station, square and pumps spill light at night
    n = st.night
    spill = lambda x, y, z, power, color, size: st.light('POINT', (x, y, z), power, color, size) if st.lit(x, y) else None
    for p in json.loads((ROOT / 'Assets/Angkot3D/Resources/Angkot3D/Data/props.json').read_text())['props']:
        if p['model'].startswith(('Kit_Shop', 'Kit_Row')) and round(p['z']) % 3 == 0:
            spill(p['x'] - math.copysign(1.3, p['x']), p['z'], 2.7, 25 + 80 * n, (1, .78, .52), .5)
    for q in json.loads((ROOT / 'Assets/Angkot3D/Resources/Angkot3D/Data/props.json').read_text())['floods']:
        spill(q['x'], q['z'], q['y'], 60 + 260 * n, (.88, .95, 1) if q['cool'] else (1, .84, .6), .4)
    for x in (-3, 3):
        spill(x, MAP['footbridgeZ'], 7.3, 20 + 60 * n, (1, .85, .62), .4)
        spill(x, MAP['footbridgeZ'] + 2.2, 4.6, 10 + 30 * n, (1, .92, .8), .3)
    sun = bpy.data.lights.new('sun', 'SUN')
    sun.energy, sun.color, sun.angle = 1.5 * (1 - n) ** 2 + .04, (1, .62, .42) if n < .6 else (.5, .6, 1), .06
    o = link(bpy.data.objects.new('sun', sun))
    a = math.radians(-41)
    o.rotation_euler = Vector((-math.sin(a), -math.cos(a), -.22)).to_track_quat('-Z', 'Y').to_euler()


def settings(sc, view, W, H, spp):
    sc.render.engine = 'CYCLES'
    sc.cycles.samples, sc.cycles.use_denoising, sc.cycles.adaptive_threshold = spp, True, .03
    sc.cycles.max_bounces, sc.cycles.diffuse_bounces, sc.cycles.glossy_bounces, sc.cycles.transparent_max_bounces = 6, 2, 3, 24
    sc.cycles.sample_clamp_indirect, sc.cycles.caustics_reflective, sc.cycles.caustics_refractive = 4, False, False
    sc.view_settings.view_transform = 'AgX'
    sc.view_settings.look = 'AgX - Medium High Contrast'
    sc.view_settings.exposure = .85 + (.35 if view == 'pov' else 0)
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = W, H, 100


def shoot(shot, out, W, H, spp):
    Stage.main = shot.get('light', 'Green')
    Stage.here = shot['player']['x'], shot['player']['z'], 110
    st = Stage(shot['night'])
    view = shot['view']
    p = shot['player']
    r, parts, V = angkot(st, p, shot.get('seated', []), view)
    for c in shot.get('cars', []):
        o, _ = st.put(c['model'], c['x'], c['z'], c['yaw'])
        n = .3 + .7 * st.night
        f = Vector((math.sin(math.radians(c['yaw'])), math.cos(math.radians(c['yaw'])), 0))
        bike = c['model'].startswith('Rider')
        q = Vector((c['x'], c['z'], 0))
        side = Vector((f.y, -f.x, 0))
        for s in ((0,) if bike else (-.6, .6)):
            L = 1.0 if bike else 2.35
            st.light('SPOT', q + f * L + side * s + Vector((0, 0, .72)), 170 * n, (1, .93, .82), .06, f + Vector((0, 0, -.10)), 60, .8)
            st.light('POINT', q - f * (L + .15) + side * s + Vector((0, 0, .85)), 2.4 * n, (1, .04, .02), .05)
    for c in shot.get('people', []):
        h = person(st, c['model'], c.get('pose', 'Basis'), walk=c.get('walk'))
        h.location = (c['x'], c['z'], c.get('y', .16))
        h.rotation_euler.z = math.pi - math.radians(c['yaw'])
    bpy.context.view_layer.update()
    ambient(st)
    cam = bpy.data.cameras.new('c')
    c = link(bpy.data.objects.new('c', cam))
    c.parent = r if view in ('pov', 'rear') else None
    if view == 'pov':
        e, t, fov = V('EyePoint').translation, Vector((-.10, 1, -.115)), 72
        if p.get('look'):                                # turned round, as CameraRig does for "Cek spion"
            a = math.radians(p['look'])
            e, t = e + Vector((-.32, -.38, .10)), Vector((math.sin(a), math.cos(a), -math.tan(math.radians(6))))
    elif view == 'rear':
        e, t, fov = Vector((0, -6.3, 2.75)), Vector((0, 1, -.165)), 56
    else:
        e, t, fov = Vector(shot['eye']), Vector(shot['at']) - Vector(shot['eye']), shot.get('fov', 50)
    c.location, c.rotation_euler = e, t.to_track_quat('-Z', 'Y').to_euler()
    cam.sensor_fit, cam.angle, cam.clip_start, cam.clip_end = 'VERTICAL', math.radians(fov), .03, 400
    sc = st.sc
    sc.camera = c
    settings(sc, view, W, H, spp)
    sc.render.filepath = str(out)
    bpy.ops.render.render(write_still=True)


if __name__ == '__main__':
    a = sys.argv
    W, H, S = (int(v) for v in a[3:6]) if len(a) > 5 else (1080, 1920, 96)
    shoot(json.loads(Path(a[1]).read_text()), Path(a[2]).resolve(), W, H, S)
