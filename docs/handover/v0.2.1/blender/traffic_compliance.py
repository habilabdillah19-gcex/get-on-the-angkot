import bpy,math,json
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[1];scene=bpy.context.scene
src=(root/'blender/base_bogor_helpers.py').read_text()
for a,b in [('def mat(', 'asphalt=mat('),('cache={}','world=empty('),('def label(', '# Fictional art block')]:exec(src[src.index(a):src.index(b)])
bus=bpy.data.objects['ANGKOT_PlayerVehicle'];world=bpy.data.objects['ANGKOT_BogorPrototype']
dark=bpy.data.materials['Dark trim'];metal=bpy.data.materials['Brushed alloy'];ivory=bpy.data.materials['Road marking ivory']
def emissive(name,co,power):
 m=mat(name,co,.35);b=m.node_tree.nodes.get('Principled BSDF');b.inputs['Emission Color'].default_value=(*co,1);b.inputs['Emission Strength'].default_value=power;return m
on=emissive('Indicator amber ON',(1,.38,.025),3);off=mat('Indicator amber OFF',(.29,.13,.018),.4)
r=emissive('Traffic red ACTIVE',(1,.018,.008),4);g=emissive('Traffic green ACTIVE',(.04,1,.15),3);inactive=mat('Signal lens inactive',(.06,.07,.055),.55)
for side,sideid in [(-1,'left'),(1,'right')]:
 box('RearTurn_'+sideid,(side*.72,-2.12,1.36),(.18,.065,.10),off,bus)
 box('SideTurn_'+sideid,(side*.909,1.64,1.12),(.028,.12,.065),off,bus)
# Intersection training signal is at left side, facing approach. Its stop line is before zebra stripe.
for x in (-5.95,5.95):
 p=empty('TrainingTrafficSignal',(x,26.1,0),world)
 rod('Signal pole',(0,0,0),(0,0,4.18),.07,metal,p)
 box('Traffic light housing',(0,-.08,3.43),(.37,.26,1.12),dark,p)
 for name,z,m in [('red',3.76,r),('yellow',3.43,inactive),('green',3.10,inactive)]:
  cyl('ComplianceSignal_'+name,(0,-.24,z),(.245,.245,.075),m,p,(math.pi/2,0,0))
  box('Lens visor',(0,-.31,z+.12),(.31,.14,.06),dark,p)
box('Stop line before zebra',(-2.65,24.95,.044),(5.2,.18,.025),ivory,world)
d=json.loads((root/'data/scene_map.json').read_text());d['stop_line']=[[-5.25,24.95],[-.05,24.95]];d['traffic_signal']=[-5.95,26.1]
d['stops'][2]['xy']=[-4.25,21.8];d['stop']=[-3.15,27.6]
(root/'data/scene_map.json').write_text(json.dumps(d,indent=2))
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
bpy.ops.export_scene.fbx(filepath=str(root/'unity/Assets/Angkot3D/Models/AngkotBogorBlock.fbx'),use_selection=False,object_types={'MESH','EMPTY'},add_leaf_bones=False,bake_anim=False)
