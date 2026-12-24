import bpy,math
from mathutils import Vector
from pathlib import Path
root=Path(__file__).resolve().parents[1];scene=bpy.context.scene
src=(root/'blender'/'base_bogor_helpers.py').read_text()
for a,b in [('def mat(', 'asphalt=mat('),('cache={}','world=empty('),('def label(', '# Fictional art block')]:exec(src[src.index(a):src.index(b)])
bus=bpy.data.objects['ANGKOT_PlayerVehicle'];driver=bpy.data.objects['ANGKOT_Driver']
dark=bpy.data.materials['Dark trim'];metal=bpy.data.materials['Brushed alloy'];cream=bpy.data.materials['Road marking ivory']
# More readable cockpit: the real modeled local ceiling/visor is culled for the wide FP camera only.
for o in bus.children:
 if o.name.startswith(('Green roof','Interior headliner','Front destination panel','Front destination_mesh')):o.hide_render=True
steer=bpy.data.objects['ANGKOT_SteeringWheel'];steer.location.y=1.17;steer.location.z=1.25
for o in driver.children:
 if o.name.startswith(('Driver forearm','Driver hand')):o.location.y+=.12
# physical dual gauge cluster and dashboard trims
dial=mat('Instrument gauge face',(.035,.08,.09),.52)
dialaccent=mat('Gauge cyan tick',(.31,.83,.87),.4)
bs=dialaccent.node_tree.nodes.get('Principled BSDF');bs.inputs['Emission Color'].default_value=(.32,.85,.91,1);bs.inputs['Emission Strength'].default_value=.20
for x in (.34,.54):
 cyl('Gauge bezel',(x,1.147,1.375),(.198,.198,.026),metal,bus,(math.pi/2,0,0))
 cyl('Gauge dark dial',(x,1.13,1.375),(.166,.166,.015),dial,bus,(math.pi/2,0,0))
 for j in range(8):
    ang=math.radians(205-j*30);xx=x+.068*math.cos(ang);zz=1.375+.068*math.sin(ang)
    rod('Gauge tick',(xx,1.119,zz),(x+.054*math.cos(ang),1.119,1.375+.054*math.sin(ang)),.003,dialaccent,bus)
 rod('Gauge needle',(x,1.112,1.375),(x-.035,1.112,1.413),.006,dialaccent,bus)
# horizontal cabin accent and mirror, distinguish actual body structure
box('Dashboard edge trim',(0,1.235,1.23),(1.53,.035,.033),metal,bus)
box('Rear mirror casing',(0,1.38,1.96),(.37,.105,.13),dark,bus)
mirror=mat('Rear mirror reflective',(.35,.45,.48),.14,.8)
box('Rear mirror face',(0,1.319,1.96),(.33,.017,.097),mirror,bus)
d=bpy.data.lights.new('Cabin soft bounce','AREA');d.energy=55;d.color=(.84,.91,1);d.shape='DISK';d.size=1.2
o=bpy.data.objects.new('Cabin soft bounce',d);scene.collection.objects.link(o);o.parent=bus;o.location=(0,.43,1.93);o.rotation_euler=(Vector((0,1.4,1.15))-o.location).to_track_quat('-Z','Y').to_euler()
cam=bpy.data.objects['ANGKOT_POVCamera'];cam.location=bus.location+Vector((.43,.61,1.65));look=bus.location+Vector((.19,7.0,.75))
cam.rotation_euler=(look-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.lens=13.5;cam.data.sensor_fit='VERTICAL';cam.data.sensor_height=24
scene.camera=cam;scene.render.filepath=str(root/'previews'/'ANGKOT-POV-Refined.png');scene.render.engine='CYCLES';scene.cycles.samples=4;scene.cycles.max_bounces=3
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
bpy.ops.render.render(write_still=True)
