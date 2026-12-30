"""Extend the original 3D art block for trayek 03, evening lighting and non-graphic vehicle damage."""
import bpy,math,bmesh,random
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[1];scene=bpy.context.scene
src=(root/'blender/base_bogor_helpers.py').read_text()
for a,b in [('def mat(', 'asphalt=mat('),('cache={}','world=empty('),('def label(', '# Fictional art block')]:exec(src[src.index(a):src.index(b)])
world=bpy.data.objects['ANGKOT_BogorPrototype'];bus=bpy.data.objects['ANGKOT_PlayerVehicle']
# Replace only route-specific placards with 03. Local artist geometry is not a surveyed network.
for o in list(bus.children):
 if o.name.startswith(('Front destination_mesh','Rear route_mesh')):bpy.data.objects.remove(o,do_unlink=True)
cream=bpy.data.materials['Road marking ivory']
dark=bpy.data.materials['Dark trim']
blue=mat('Trayek 03 blue lower trim',(.035,.18,.42),.53,noise=True,scale=45)
# Blue lower accent associated with green-blue minibus livery, not official registration.
for o in bus.children:
 if o.name.startswith(('Right mid stripe','Left mid stripe')):o.material_slots[0].link='OBJECT';o.material_slots[0].material=blue
label('Front destination','03  BUBULAK - BARANANGSIANG',(0,1.898,1.98),.068,cream,bus,(math.pi/2,0,math.pi))
label('Rear route','03',(0,-2.139,1.46),.15,dark,bus)
# Additional lower blue stripe panels.
box('Blue rear skirt',(0,-2.101,.46),(1.70,.025,.13),blue,bus)
# Atmospheric skydome uses shaded direction + procedural clouds; two color ramps animated by render script.
w=scene.world;w.use_nodes=True;n=w.node_tree.nodes;l=w.node_tree.links;n.clear()
out=n.new('ShaderNodeOutputWorld');b=n.new('ShaderNodeBackground');b.name='Evening Ambient';b.inputs[1].default_value=.45
tc=n.new('ShaderNodeTexCoord');sep=n.new('ShaderNodeSeparateXYZ');l.new(tc.outputs['Normal'],sep.inputs[0])
ramp=n.new('ShaderNodeValToRGB');ramp.name='Evening Horizon'
# World normal points toward incoming rays, high image sky corresponds negative Z in Blender. 
mp=n.new('ShaderNodeMath');mp.operation='MULTIPLY';mp.inputs[1].default_value=-2.7;l.new(sep.outputs['Z'],mp.inputs[0]);l.new(mp.outputs[0],ramp.inputs[0])
ramp.color_ramp.elements[0].position=0.0;ramp.color_ramp.elements[0].color=(1.0,.35,.16,1)
ramp.color_ramp.elements[1].position=.85;ramp.color_ramp.elements[1].color=(.055,.09,.22,1)
mid=ramp.color_ramp.elements.new(.30);mid.color=(.56,.28,.27,1)
noise=n.new('ShaderNodeTexNoise');noise.inputs['Scale'].default_value=4;noise.inputs['Detail'].default_value=3;l.new(tc.outputs['Normal'],noise.inputs['Vector'])
cloud=n.new('ShaderNodeValToRGB');cloud.color_ramp.elements[0].position=.35;cloud.color_ramp.elements[0].color=(.28,.22,.25,1);cloud.color_ramp.elements[1].position=.67;cloud.color_ramp.elements[1].color=(.92,.65,.50,1)
l.new(noise.outputs['Fac'],cloud.inputs[0])
mix=n.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=.42;l.new(ramp.outputs[0],mix.inputs[1]);l.new(cloud.outputs[0],mix.inputs[2]);l.new(mix.outputs[0],b.inputs[0]);l.new(b.outputs[0],out.inputs[0])
sun=bpy.data.objects['Warm Bogor morning'];sun.data.color=(1,.55,.30);sun.data.energy=1.8;sun.rotation_euler=Vector((.65,.25,-.20)).to_track_quat('-Z','Y').to_euler()
fill=bpy.data.objects['Soft sky bounce'];fill.data.color=(.60,.72,1);fill.data.energy=1300
scene.view_settings.exposure=.35
# Streetlamp bulbs + pools, head and tail lamps. 
def emit(name,color,p):
 m=mat(name,color,.35);s=m.node_tree.nodes.get('Principled BSDF');s.inputs['Emission Color'].default_value=(*color,1);s.inputs['Emission Strength'].default_value=p;return m
warm=emit('Evening streetlamp lens',(1,.64,.27),5);white=emit('Evening headlight lens',(1,.87,.58),4);red=emit('Evening taillight lens',(1,.035,.014),3)
def light(name,parent,local,kind,power,color,radius=1):
 l=bpy.data.lights.new(name,kind);l.energy=power;l.color=color
 if kind=='POINT':l.shadow_soft_size=radius
 if kind=='SPOT':l.spot_size=math.radians(72);l.spot_blend=.6;l.shadow_soft_size=radius
 o=bpy.data.objects.new(name,l);scene.collection.objects.link(o);o.parent=parent;o.location=local;return o
for ob in list(bpy.data.objects):
 if ob.type=='EMPTY' and ob.name.startswith('Street lamp'):
  side=1 if ob.location.x>0 else -1;loc=(-side*1.03,0,5.71)
  box('Lit streetlamp lens',loc,(.36,.16,.045),warm,ob)
  light('Evening street light',ob,(-side*1.03,0,5.60),'POINT',220,(1,.63,.30),.4)
for p in [bus,bpy.data.objects['AmbientSedan'],bpy.data.objects['AmbientAngkot'],bpy.data.objects['ANGKOT_TrailingCar']]:
 for o in p.children:
  if o.type!='MESH':continue
  if o.name.startswith(('Headlamp','Lamp.')) and not o.name.startswith('Tail'):
   o.material_slots[0].link='OBJECT';o.material_slots[0].material=white
  if o.name.startswith(('Rear lamp','Tail lamp')):
   o.material_slots[0].link='OBJECT';o.material_slots[0].material=red
 for x in (-.57,.57):
  zz=1.0 if p==bus else .76;yy=2.10 if p==bus else 1.94
  ob=light('Vehicle head beam',p,(x,yy,zz),'SPOT',70,(1,.89,.65),.14);ob.rotation_euler=Vector((0,1,-.15)).to_track_quat('-Z','Y').to_euler()
# Warm shop windows with subtle emission; avoid over-lighting every facade.
for m in bpy.data.materials:
 if m.name.startswith('Window ') and m.use_nodes:
  s=m.node_tree.nodes.get('Principled BSDF')
  if s:
   s.inputs['Emission Color'].default_value=(.58,.35,.12,1);s.inputs['Emission Strength'].default_value=.24
# Asphalt dark, subtly reflective at dusk.
m=bpy.data.materials.get('Rain-season asphalt')
if m:m.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=.34
# Geometry deformation: subdivided single-user body panel and bumper shape keys.
def dent(name,axis,center,width,strength,direction):
 ob=bpy.data.objects.get(name)
 if not ob:return
 # Mesh local dimensions applied, avoiding shared asset deformation.
 ob.data=ob.data.copy()
 for v in ob.data.vertices:
  for j in range(3):v.co[j]*=ob.scale[j]
 ob.scale=(1,1,1)
 bm=bmesh.new();bm.from_mesh(ob.data);bmesh.ops.subdivide_edges(bm,edges=list(bm.edges),cuts=10,use_grid_fill=True);bm.to_mesh(ob.data);bm.free()
 basis=ob.shape_key_add(name='Basis');dam=ob.shape_key_add(name='Collision damage')
 for i,v in enumerate(dam.data):
  p=v.co;weight=math.exp(-sum(((p[j]-center[j])/width[j])**2 for j in range(3) if j!=axis))
  # Outer face retreats; small asymmetry leaves an obvious crease.
  p[axis]+=direction*strength*weight
 ob['damage_zone']='side' if name.startswith('Right') else 'rear'
 # Reduce bevel after scaling mesh to actual size.
 for mod in ob.modifiers:
  if mod.type=='BEVEL':mod.width=min(mod.width,.03)
dent('Right lower green panel',0,(0,.65,.03),(.1,.65,.24),.10,-1)
dent('Right mid stripe',0,(0,.65,0),(.1,.65,.15),.10,-1)
dent('Rear bumper',1,(.25,0,0),(.50,.1,.18),.21,1)
dent('Rear lower hatch',1,(.25,0,-.20),(.55,.1,.28),.16,1)
scr=mat('Scuffed metal',(.30,.27,.22),.78);black=mat('Rubbed rubber paint',(.035,.035,.035),.83)
# Actual visible scratch strokes that appear only after the corresponding collision.
R=random.Random(33)
for k in range(9):
 y=.27+k*.10;z=.89+R.uniform(-.10,.10)
 o=rod('DamageSide_stripe',(0.904,y,z),(0.905,y+.14,z+.035),.012,scr if k%3 else black,bus);o.hide_render=True
for k in range(10):
 x=-.15+k*.085;z=.73+R.uniform(-.07,.09)
 o=rod('DamageRear_scrape',(x,-2.117,z),(x+.065,-2.112,z+.07),.013,scr if k%3 else black,bus);o.hide_render=True
# Break one rear light lens; toggle in animation via visibility.
box('DamageRear_brokenlens',(.64,-2.12,1.14),(.10,.05,.08),black,bus).hide_render=True
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
bpy.ops.export_scene.fbx(filepath=str(root/'unity/Assets/Angkot3D/Models/AngkotBogorBlock.fbx'),use_selection=False,object_types={'MESH','EMPTY'},add_leaf_bones=False,bake_anim=False)
