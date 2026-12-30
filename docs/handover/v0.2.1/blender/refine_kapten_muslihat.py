"""Original stylized Kapten Muslihat station district; scene coordinates are not GIS."""
import bpy,math,json,random
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[1];scene=bpy.context.scene
src=(root/'blender/base_bogor_helpers.py').read_text()
for a,b in [('def mat(', 'asphalt=mat('),('cache={}','world=empty('),('def label(', '# Fictional art block')]:exec(src[src.index(a):src.index(b)])
world=bpy.data.objects['ANGKOT_BogorPrototype'];bus=bpy.data.objects['ANGKOT_PlayerVehicle']
def delete(o):
 for d in list(o.children_recursive)[::-1]:bpy.data.objects.remove(d,do_unlink=True)
 bpy.data.objects.remove(o,do_unlink=True)
for o in list(world.children):
 if any(s in o.name.lower() for s in ('tugu','botani','colonnade','tepas','monument','mall')): print('Removing',o.name);delete(o)
# Replace late right-side commercial structures with an open urban square, near station.
for o in list(world.children):
 if o.name.startswith('Shop block') and o.location.x>0 and o.location.y>=10:delete(o)
cream=mat('Station plaster ivory',(.78,.75,.63),.72,noise=True,scale=12)
base=mat('Station stone grey',(.39,.38,.33),.85,noise=True)
roof=mat('Heritage terracotta tile',(.38,.15,.09),.78,noise=True,scale=23)
white=mat('Station lettering',(.93,.92,.82),.6)
dark=bpy.data.materials['Dark trim'];metal=bpy.data.materials['Brushed alloy']
glass=mat('Station recessed window',(.10,.16,.17),.45)
green=mat('Alun alun lawn',(.24,.37,.13),.9,noise=True)
navy=mat('Kapten Muslihat blue sign',(.025,.12,.30),.55)
p=empty('Kapten_Muslihat_heritage_station_inspired',(-4.6,44.2,0),world)
# Main railway facade is a recognizable heritage-inspired original. Station platform arrangement is fictional.
box('Station body',(0,0,2.25),(17.4,5.6,4.5),cream,p)
box('Stone plinth',(0,-.05,.44),(17.55,5.7,.88),base,p)
box('Facade cornice',(0,-2.86,4.40),(17.7,.30,.25),white,p)
box('Central pavilion',(0,-.28,3.35),(5.5,5.8,6.6),cream,p)
def gable(n,x,y,w,d,z,peak):
 v=[(-w/2,-d/2,z),(w/2,-d/2,z),(0,-d/2,peak),(-w/2,d/2,z),(w/2,d/2,z),(0,d/2,peak)]
 m=bpy.data.meshes.new(n);m.from_pydata(v,[],[(0,1,2),(3,5,4),(0,3,4,1),(0,2,5,3),(1,4,5,2)]);m.materials.append(roof);m.update()
 o=bpy.data.objects.new(n,m);scene.collection.objects.link(o);o.parent=p;o.location=(x,y,0)
gable('Central pitched tiled roof',0,-.1,6.2,6.6,6.55,8.0)
for x in (-5.85,5.85):gable('Wing pitched tile roof',x,0,6.4,6.1,4.48,5.65)
for x in (-7.7,-5.8,-3.9,3.9,5.8,7.7):
 box('Tall recessed station window',(x,-2.84,2.65),(1.23,.15,2.05),dark,p)
 box('Window glazing',(x,-2.94,2.65),(1.03,.05,1.85),glass,p)
 box('Window sill',(x,-3.01,1.56),(1.36,.24,.12),white,p)
 for z in (2.1,2.65,3.2):box('Window transom',(x,-2.99,z),(1.04,.04,.055),white,p)
for x in (-2.2,2.2):box('Pavilion pilaster',(x,-3.28,2.75),(.38,.4,4.85),white,p)
box('Central entrance',(0,-3.25,1.65),(2.75,.11,3.2),dark,p)
box('Entrance double glass',(0,-3.32,1.65),(2.43,.10,2.95),glass,p)
for x in (-.8,0,.8):box('Door frame',(x,-3.38,1.66),(.07,.08,3.0),white,p)
box('Station name panel',(0,-3.32,4.70),(4.87,.11,.65),navy,p)
label('Station sign','STASIUN BOGOR',(0,-3.39,4.70),.47,white,p)
cyl('Heritage clock bezel',(0,-3.28,5.73),(.73,.73,.15),dark,p,(math.pi/2,0,0))
cyl('Clock face',(0,-3.38,5.73),(.62,.62,.065),white,p,(math.pi/2,0,0))
rod('Clock hands',(0,-3.43,5.73),(.15,-3.43,5.86),.018,dark,p)
rod('Clock hands',(0,-3.43,5.73),(-.11,-3.43,5.53),.014,dark,p)
box('Station entrance canopy',(0,-4.05,3.40),(5.7,2.25,.15),dark,p)
for x in (-2.7,2.7):rod('Canopy posts',(x,-5.0,.13),(x,-5.0,3.36),.064,metal,p)
# Alun-alun park, paved path, low rail and flower beds, original lettering.
park=empty('Alun_alun_Bogor_inspired',(12.0,20.0,0),world)
box('Park lawn',(0,0,.09),(7.9,23.0,.18),green,park)
box('Park entry pavement',(-3.8,0,.14),(.85,22.8,.11),base,park)
for y in range(-11,12,2):
 rod('Park rail post',(-3.1,y,.2),(-3.1,y,1.05),.042,dark,park)
for z in (.45,.87):rod('Park rail',(-3.1,-11,z),(-3.1,11,z),.034,dark,park)
for y in (-8,-3,3,8):
 box('Park bench',(0,y,.48),(1.45,.48,.13),base,park)
 for x in (-.53,.53):box('Bench leg',(x,y,.27),(.12,.36,.42),dark,park)
box('Alun-alun gate sign',(-3.7,-9.7,2.15),(.22,3.3,.81),navy,park)
label('Alun-alun name','ALUN-ALUN BOGOR',(-3.84,-9.7,2.15),.27,white,park,(math.pi/2,0,-math.pi/2))
# Street signs, placed road-facing. 
for y in (-14,25):
 rod('Kapten Muslihat sign pole',(-6.6,y,0),(-6.6,y,3.28),.057,metal,world)
 box('Kapten Muslihat street name',(-6.6,y-.065,3.09),(2.16,.13,.42),navy,world)
 label('Kapten Muslihat street name','JL. KAPTEN MUSLIHAT',(-6.6,y-.145,3.09),.20,white,world)
# Route signage and seats.
for o in list(bus.children):
 if o.name.startswith(('Front destination_mesh','Rear route_mesh')):delete(o)
label('Front destination','KM-01  KAPTEN MUSLIHAT',(0,1.898,1.98),.075,white,bus,(math.pi/2,0,math.pi))
label('Rear route','KM-01',(0,-2.139,1.46),.087,navy,bus)
for i in range(2,11):
 y=(-1.66+(i-2)*.44) if i<=6 else (-1.66+(i-7)*.43)
 bpy.data.objects[f'ANGKOT_Passenger_{i:02d}'].location.y=y
 bpy.data.objects[f'PassengerSeat_{i:02d}'].location.y=y
for o in bus.children:
 if o.name.startswith(('Rear bench seat','Rear bench back')) and o.location.x>0:o.location.y=-.8;o.scale.y=2.15
light=bpy.data.lights.new('Cabin soft bounce','AREA');light.energy=40;light.shape='DISK';light.size=1.2
ob=bpy.data.objects.new('Cabin soft bounce',light);scene.collection.objects.link(ob);ob.parent=bus;ob.location=(0,-.55,1.92)
# map and world share footprint.
d=json.loads((root/'data/scene_map.json').read_text())
for key in ('mall','monument_center','monument_radius','colonnade','bay'):d.pop(key,None)
d['shops']=[s for s in d['shops'] if not(s[0][0]>0 and s[0][1]>=6.7)]
d['station']=[[-13.3,41.4],[4.1,41.4],[4.1,47],[-13.3,47]]
d['alun_alun']=[[8.05,8.5],[15.95,8.5],[15.95,31.5],[8.05,31.5]]
d['route_reference']='KM-01, koridor Kapten Muslihat, trayek latihan fiktif; peta scene bukan GIS.'
d['start']=[-3.18,-17];d['stop']=[-4.25,23]
(root/'data/scene_map.json').write_text(json.dumps(d,indent=2))
bpy.ops.wm.save_as_mainfile(filepath=str(root/'blender/ANGKOT-Bogor-City-Transit.blend'))
# FBX source asset, whole scene, no serialized HUD.
bpy.ops.export_scene.fbx(filepath=str(root/'unity/Assets/Angkot3D/Models/AngkotBogorBlock.fbx'),use_selection=False,object_types={'MESH','EMPTY'},add_leaf_bones=False,bake_anim=False)
