"""Original Bogor-inspired transit prototype built from permitted prior KOLING model.
Not a georeferenced real route or measured vehicle specification."""
import bpy,math,random,json
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[1];scene=bpy.context.scene;R=random.Random(44)
src=(root/'blender'/'base_bogor_helpers.py').read_text()
for a,b in [('def mat(', 'asphalt=mat('),('cache={}','world=empty('),('def label(', '# Fictional art block')]:exec(src[src.index(a):src.index(b)])
world=bpy.data.objects['KOLING_Prototype_Block'];world.name='ANGKOT_BogorPrototype'
def delete_tree(o):
    for c in list(o.children_recursive)[::-1]:bpy.data.objects.remove(c,do_unlink=True)
    bpy.data.objects.remove(o,do_unlink=True)
for name in ('KOLING_PlayerBike','KOLING_CustomerActor','Fixture_Standby_Bay','RideStartMarker','StandbyMarker','CustomerStartMarker','CustomerServiceMarker'):
    if name in bpy.data.objects:delete_tree(bpy.data.objects[name])
for o in list(world.children):
    if o.name.startswith(('Standby sign','Standby printed')):delete_tree(o)
# Materials. Authentic-inspired but no claim of exact livery.
green=mat('Angkot emerald lacquer',(.068,.32,.15),.34,.10)
green2=mat('Angkot lower petrol',(.045,.19,.16),.38,.12)
yellow=mat('Angkot route stripe',(.88,.66,.12),.5)
cream=bpy.data.materials['Road marking ivory'];dark=bpy.data.materials['Dark trim'];metal=bpy.data.materials['Brushed alloy'];rubber=bpy.data.materials['Rubber tire']
panel=mat('Dashboard charcoal',(.052,.068,.071),.67)
vinyl=mat('Seat vinyl slate',(.11,.17,.19),.86)
fabric=mat('Seat cloth accent',(.24,.35,.27),.89)
glass=bpy.data.materials['Tinted glass'];white=mat('Transit warm white',(.86,.85,.75),.58)
red=mat('Angkot brake red',(.70,.025,.024),.35)
sky=mat('Transit sign blue',(.05,.27,.42),.65)
amber=mat('Turn signal amber',(.92,.39,.022),.28)
bs=amber.node_tree.nodes.get('Principled BSDF');bs.inputs['Emission Color'].default_value=(1,.33,.01,1);bs.inputs['Emission Strength'].default_value=.28
def bevel(o,w=.04,s=3):
    if o.type=='MESH':
        m=o.modifiers.new('Satin edges','BEVEL');m.width=w;m.segments=s
    return o
# Vehicle local forward +Y, right-hand steering (+X). 10 configured example passenger seats, not real certified capacity.
bus=empty('ANGKOT_PlayerVehicle',(-3.2,-17,0),world)
# Floor, underframe, four wheels; actual interior geometry and separate door.
bevel(box('Lower chassis',(0,0,.45),(1.58,4.18,.31),dark,bus),.055)
bevel(box('Passenger floor',(0,-.32,.63),(1.62,3.47,.095),panel,bus),.025)
def tire(p,x,y):
    w=empty('Wheel',(x,y,.36),p)
    torus('Black radial tire',(0,0,0),(.70,.70,.32),rubber,w,(0,math.pi/2,0))
    cyl('Silver rim',(0,0,0),(.48,.48,.12),metal,w,(0,math.pi/2,0))
    cyl('Hub',(0,0,0),(.15,.15,.16),dark,w,(0,math.pi/2,0))
    for a in range(6):
       th=a*math.tau/6;rod('Rim spoke',(0,0,0),(0,.23*math.cos(th),.23*math.sin(th)),.019,metal,w)
    return w
for x in (-.83,.83):
 for y in (-1.35,1.38):tire(bus,x,y)
# Side panels; left sliding door opening y=-.05 .. .83.
for x in (-.85,.85):
    if x>0:
        bevel(box('Right lower green panel',(x,0,.86),(.10,3.92,.72),green,bus),.03)
        box('Right mid stripe',(x+.056,0,1.03),(.018,3.89,.11),yellow,bus)
    else:
        for ya,yb in [(-2.0,-.05),(.85,1.95)]:
            bevel(box('Left lower green panel',(x,(ya+yb)/2,.86),(.10,yb-ya,.72),green,bus),.03)
            box('Left mid stripe',(x-.056,(ya+yb)/2,1.03),(.018,yb-ya,.11),yellow,bus)
# Roof and upper longitudinal rails.
bevel(box('Green roof',(0,0,2.16),(1.79,4.14,.16),green,bus),.08)
box('Interior headliner',(0,0,2.065),(1.66,3.95,.055),cream,bus)
for x in (-.84,.84):
    box('Upper window rail',(x,0,2.03),(.10,3.99,.12),green,bus)
    for y in (-1.97,-1.06,-.08,.88,1.9):
        if x<0 and -.03<y<.84:continue
        box('Window pillar',(x,y,1.60),(.10,.09,.85),green,bus)
# Windshield opening with believable windshield frames, not opaque glass.
bevel(box('Front lower nose',(0,1.98,.92),(1.76,.17,.68),green,bus),.065)
box('Front bumper',(0,2.08,.55),(1.78,.19,.19),green2,bus)
box('Rear lower hatch',(0,-2.04,.96),(1.76,.12,.86),green,bus)
box('Rear bumper',(0,-2.10,.55),(1.76,.14,.19),green2,bus)
for x in (-.82,.82):
    rod('Windscreen pillar',(x,1.98,1.17),(x,1.83,2.05),.048,dark,bus)
    box('Headlamp',(x*.76,2.075,1.05),(.29,.07,.19),white,bus)
    box('Turn signal',(x*.96,2.079,.91),(.13,.06,.12),amber,bus)
    box('Rear lamp',(x*.92,-2.116,1.14),(.17,.06,.24),red,bus)
box('Windshield lower frame',(0,1.95,1.22),(1.65,.085,.095),dark,bus)
box('Windshield upper frame',(0,1.82,2.04),(1.65,.11,.12),dark,bus)
# Thin clear blue tint via mixed transparent shader for select side/rear windows.
clear=bpy.data.materials.new('Clear window tint');clear.diffuse_color=(.15,.22,.24,.12);clear.use_nodes=True
n=clear.node_tree.nodes;links=clear.node_tree.links;n.clear();out=n.new('ShaderNodeOutputMaterial');tr=n.new('ShaderNodeBsdfTransparent');tr.inputs[0].default_value=(.93,.96,.98,1);links.new(tr.outputs[0],out.inputs['Surface'])
for y in (-1.49,-.55,.43,1.38):
 box('Right clear glazing',(.873,y,1.62),(.018,.79,.68),clear,bus)
for y in (-1.49,-.55,1.40):box('Left clear glazing',(-.873,y,1.62),(.018,.79,.68),clear,bus)
box('Rear clear glazing',(0,-2.03,1.70),(1.55,.025,.57),clear,bus)
# Front route placard, rear route board. Use textual reference only.
box('Front destination panel',(0,1.86,1.98),(1.32,.06,.20),dark,bus)
label('Front destination','21  BARANANGSIANG - CIAWI',(0,1.898,1.98),.076,yellow,bus,(math.pi/2,0,math.pi))
box('Rear route number',(0,-2.11,1.46),(.64,.04,.20),cream,bus)
label('Rear route','21 • ANGKOT',(0,-2.139,1.46),.087,green2,bus)
box('Fictional plate',(0,-2.13,.69),(.44,.04,.12),yellow,bus);label('Vehicle plate','DEMO 01',(0,-2.155,.69),.065,dark,bus)
for x in (-.905,.905):
    rod('Wing mirror arm',(x,1.60,1.53),(x*1.22,1.60,1.63),.024,metal,bus)
    bevel(box('Mirror casing',(x*1.23,1.60,1.67),(.16,.12,.24),dark,bus),.03)
    box('Mirror face',(x*1.23,1.529,1.67),(.137,.012,.20),metal,bus)
# Dashboard, gauge cluster, steering wheel, stick, pedals.
bevel(box('Dashboard top',(0,1.52,1.16),(1.64,.56,.25),panel,bus),.055)
bevel(box('Instrument binnacle',(.43,1.34,1.35),(.50,.28,.20),dark,bus),.035)
box('Instrument face',(.43,1.18,1.38),(.41,.025,.14),panel,bus,(math.radians(10),0,0))
label('Instrument label','ANGKOT',(.43,1.158,1.401),.056,cream,bus)
for x in (-.19,.03):
    box('Air vent',(x,1.20,1.24),(.16,.03,.07),dark,bus)
    for k in range(4):box('Vent slat',(x,1.176,1.22+k*.016),(.13,.011,.006),metal,bus)
box('Radio face',(-.10,1.18,1.10),(.22,.04,.10),dark,bus)
label('Radio display','FM',(-.1,1.153,1.10),.052,cream,bus)
wheelroot=empty('ANGKOT_SteeringWheel',(.43,1.03,1.27),bus);wheelroot.rotation_euler.x=math.radians(63)
torus('Steering wheel tire',(0,0,0),(.43,.43,.34),dark,wheelroot)
cyl('Steering hub',(0,0,0),(.16,.16,.05),panel,wheelroot)
for a in (-math.pi/2,math.pi/6,5*math.pi/6):
 rod('Steering spoke',(0,0,0),(.15*math.cos(a),.15*math.sin(a),0),.024,metal,wheelroot)
rod('Wheel steering column',(.43,1.14,1.22),(.43,1.43,1.01),.036,metal,bus)
rod('Gear stick',(.03,.90,.73),(.03,1.07,1.05),.018,metal,bus);ball('Gear knob',(.03,1.07,1.05),(.09,.08,.08),dark,bus)
# Functional moving left door (panel root has its own local position).
door=empty('ANGKOT_SlidingDoor',(-.89,.40,0),bus)
bevel(box('Sliding green door',(0,0,.87),(.085,.86,.70),green,door),.04)
box('Sliding yellow stripe',(-.048,0,1.03),(.018,.85,.11),yellow,door)
for y in (-.40,.40):box('Door vertical rail',(0,y,1.61),(.08,.09,.83),green,door)
box('Door upper rail',(0,0,2.03),(.08,.85,.09),green,door)
box('Door glazing',(0,0,1.63),(.018,.70,.67),clear,door)
box('Door pull handle',(-.063,.22,1.10),(.026,.15,.037),metal,door)
# Seat geometry. driver at right, front passenger left. Rear bench seating 5 + 4.
for x in (-.43,.43):
    bevel(box('Front seat cushion',(x,.54,.88),(.56,.54,.16),vinyl,bus),.05)
    back=bevel(box('Front seatback',(x,.26,1.17),(.56,.14,.53),vinyl,bus),.04)
    ball('Headrest',(x,.23,1.51),(.25,.17,.23),vinyl,bus)
for x,y,length in [(.62,-1.0,2.60),(-.62,-1.02,1.95)]:
    bevel(box('Rear bench seat',(x,y,.91),(.47,length,.13),vinyl,bus),.035)
    bevel(box('Rear bench back',(x+(.19 if x>0 else -.19),y,1.21),(.11,length,.51),fabric,bus),.04)
for x in (-.74,.74):
 rod('Handrail',(x,-1.84,1.88),(x,.07,1.88),.027,metal,bus)
# Passenger-seat markers: 9 rear plus front = 10; driver separately.
seats=[(-.43,.55,1.0)] # frontal passenger
seats +=[(.58,-2.0+i*.43,1.0) for i in range(5)]
seats +=[(-.58,-1.85+i*.43,1.0) for i in range(4)]
for i,pos in enumerate(seats):empty('PassengerSeat_%02d'%(i+1),pos,bus)
# Original stylized human meshes with simple facial details (not real persons).
skins=[mat('Passenger skin A',(.50,.31,.20),.78),mat('Passenger skin B',(.68,.45,.30),.75),mat('Passenger skin C',(.40,.24,.14),.78)]
cloth=[mat('Passenger shirt '+str(i),c,.85) for i,c in enumerate([(.18,.36,.55),(.63,.18,.08),(.28,.48,.37),(.68,.49,.25),(.35,.26,.46),(.53,.55,.42),(.75,.65,.49),(.19,.32,.33),(.49,.20,.25),(.18,.22,.35)])]
trousers=mat('Passenger trousers',(.12,.16,.19),.88)
def face(p,sk,offset=(0,0,0)):
    # Person local front +Y. Head shaped rather than featureless sphere.
    x,y,z=offset
    ball('Head',(x,y,z+1.61),(.23,.23,.29),sk,p)
    ball('Hair',(x,y-.015,z+1.72),(.24,.24,.11),dark,p)
    for side in (-1,1):
        ball('Eye',(x+side*.045,y+.112,z+1.64),(.023,.014,.017),dark,p)
        ball('Ear',(x+side*.115,y,z+1.61),(.043,.07,.08),sk,p)
    ball('Nose',(x,y+.125,z+1.60),(.042,.05,.052),sk,p)
    rod('Mouth',(x-.037,y+.113,z+1.55),(x+.037,y+.113,z+1.55),.009,dark,p)
def human(name,pos,rot,shirt,sk,seated=False,parent=world):
    p=empty(name,pos,parent);p.rotation_euler.z=rot
    offset=-.40 if seated else 0
    ball('Torso',(0,0,1.16+offset),(.41,.29,.62),shirt,p)
    rod('Neck',(0,0,1.42+offset),(0,0,1.54+offset),.070,sk,p)
    face(p,sk,(0,0,offset))
    for side in (-1,1):
        if seated:
            hip=(side*.10,0,.51);knee=(side*.12,.29,.49);ankle=(side*.13,.31,.12)
            rod('Thigh',hip,knee,.083,trousers,p);rod('Shin',knee,ankle,.067,trousers,p)
            ball('Shoe',(side*.13,.35,.09),(.16,.27,.12),dark,p)
            rod('UpperArm',(side*.19,0,1.30+offset),(side*.23,.04,.91+offset),.065,shirt,p)
            rod('Forearm',(side*.23,.04,.91+offset),(side*.18,.25,.58),.052,sk,p)
            ball('Hand',(side*.18,.27,.56),(.105,.13,.085),sk,p)
        else:
            rod('Sleeve',(side*.19,0,1.34),(side*.26,.02,.93),.065,shirt,p)
            ball('Hand',(side*.26,.02,.88),(.10,.11,.13),sk,p)
            rod('Trouser',(side*.11,0,.89),(side*.12,0,.13),.083,trousers,p)
            ball('Shoe',(side*.12,.06,.08),(.16,.27,.12),dark,p)
    return p
# Rider seat poses are relative to floor. Hidden in local POV, shown in exterior.
driver=human('ANGKOT_Driver',(.43,.52,.62),0,cloth[0],skins[1],True,bus)
# Position driver arms for wheel; adjust individual local geometry.
for o in driver.children:
 if o.name.startswith(('UpperArm','Forearm','Hand')):
    o.hide_render=True
for side in (-1,1):
 rod('Driver upper arm',(side*.18,0,.92),(side*.21,.22,.81),.065,cloth[0],driver)
 rod('Driver forearm',(side*.21,.22,.81),(side*.17,.46,.70),.05,skins[1],driver)
 ball('Driver hand',(side*.17,.46,.69),(.13,.13,.10),skins[1],driver)
# Seated NPCs on bench orientation facing aisle. Position body base at floor .62.
passengers=[]
for i,(x,y,z) in enumerate(seats):
    rot=0 if i==0 else math.pi/2 if x>0 else -math.pi/2
    p=human('ANGKOT_Passenger_%02d'%(i+1),(x,y,.62),rot,cloth[i%len(cloth)],skins[i%3],True,bus);passengers.append(p)
# Standing NPC at training boarding and drop stages.
board=human('ANGKOT_WaitingPassenger',(-6.40,-5.9,0),-math.pi/2,cloth[9],skins[1],False)
queue=human('ANGKOT_WaitingQueue',(-6.45,-7.1,0),-math.pi/2,cloth[1],skins[0],False)
exit1=human('ANGKOT_AlightingA',(-6.4,9.4,0),math.pi/2,cloth[4],skins[1],False)
exit2=human('ANGKOT_AlightingB',(-6.4,8.6,0),math.pi/2,cloth[6],skins[0],False)
officer=human('ANGKOT_DishubOfficer',(-6.36,17.8,0),-math.pi/2,mat('Dishub uniform',(.36,.48,.69),.83),skins[0],False)
box('Officer cap',(0,0,1.78),(.27,.25,.08),dark,officer)
box('Officer badge',(0,.16,1.25),(.26,.03,.12),dark,officer)
label('Officer badge text','DISHUB',(0,.183,1.25),.066,white,officer,(math.pi/2,0,math.pi))
# Clearly marked stop fixtures (not actual legally designated real-world sites).
stops=[('A',-5.8,'HALTE LATIHAN A'),('B',8.8,'HALTE LATIHAN B'),('C',23.0,'BBM LATIHAN')]
for sid,y,name in stops:
  p=empty('Stop_'+sid,(-4.25,y,0),world)
  for x in (-.88,.88):box('Bay side',(x,0,.045),(.08,4.7,.018),sky,p)
  for yy in (-2.35,2.35):box('Bay edge',(0,yy,.045),(1.81,.08,.018),sky,p)
  rod('Stop sign pole',(-6.18,y,0),(-6.18,y,2.35),.033,metal,world)
  box('Stop sign',(-6.18,y-.03,2.17),(.82,.07,.42),sky,world)
  label('Stop label',name,(-6.18,y-.075,2.17),.084,white,world)
# Restricted fixture recorded in same map, avoid suggesting actual real geofence.
p=empty('Stop_RestrictedFixture',(-3.6,16.6,0),world)
for x in (-.9,.9):box('Restricted side',(x,0,.048),(.08,3.8,.019),red,p)
for y in (-1.9,1.9):box('Restricted edge',(0,y,.048),(1.8,.08,.019),red,p)
rod('No stop sign pole',(-6.20,16.6,0),(-6.20,16.6,2.3),.033,metal,world)
box('No stop sign',(-6.20,16.57,2.12),(.79,.07,.45),red,world)
label('No stop text','DILARANG NGETEM',(-6.20,16.525,2.12),.078,white,world)
# Small fictional refuel bay with original unbranded dispenser/canopy.
fuel=empty('ANGKOT_FuelFixture',(-6.9,23.0,0),world)
box('Pump island',(0,0,.12),(1.52,2.45,.24),panel,fuel)
bevel(box('Fuel pump',(0,-.15,.96),(.62,.57,1.55),white,fuel),.04)
box('Fuel pump trim',(0,-.15,1.54),(.65,.60,.28),sky,fuel)
label('Fuel pump name','BBM',(0,-.454,1.54),.14,white,fuel)
box('Fuel display',(0,-.45,1.23),(.41,.032,.22),dark,fuel)
label('Fuel display text','SIMULASI',(0,-.473,1.23),.064,cream,fuel)
rod('Canopy pillar',(0,.95,0),(0,.95,3.4),.10,metal,fuel)
box('Canopy',(0,.10,3.45),(2.5,3.65,.22),sky,fuel)
# extra trailing car duplicate from existing ambient ordinary traffic and its visible mesh.
from mathutils import Matrix
def clone_tree(old,name,loc):
    mapping={}
    for ob in [old,*old.children_recursive]:
        copy=ob.copy();copy.data=ob.data;scene.collection.objects.link(copy);mapping[ob]=copy
        if ob==old:copy.name=name;copy.parent=world;copy.location=loc
        else:copy.parent=mapping.get(ob.parent,world)
    return mapping[old]
if 'AmbientSedan' in bpy.data.objects:clone_tree(bpy.data.objects['AmbientSedan'],'ANGKOT_TrailingCar',(-3.15,-24,0))
# map data from same actual meshes and local markers.
bpy.context.view_layer.update()
def point(n):
 o=bpy.data.objects[n];return [round(o.matrix_world.translation.x,3),round(o.matrix_world.translation.y,3)]
base=json.loads((root/'data'/'scene_minimap_base.json').read_text())
base['stops']=[{'id':s,'label':n,'xy':point('Stop_'+s),'status':'SIM_FIXTURE'} for s,y,n in stops]
base['restricted']={'xy':point('Stop_RestrictedFixture'),'status':'SIM_RESTRICTED'}
base['route_reference']='Trayek 21 Baranangsiang–Ciawi (Pemkot Bogor 14 July 2026); simplified local art block NOT verified alignment'
base['seat_count']=10
(root/'data'/'scene_map.json').write_text(json.dumps(base,indent=2))
# Hide scenario-specific actors until animation, but keep visible source passenger count at initial 9 seated.
def visi(p,val):
 for o in [p,*p.children_recursive]:o.hide_render=not val
for i,p in enumerate(passengers):visi(p,i<9)
for p in (exit1,exit2,officer):visi(p,False)
# Camera default from right-hand driver eye. Hide head only in local POV.
cam=bpy.data.objects['PreviewRide'];cam.name='ANGKOT_POVCamera';scene.camera=cam
cam.location=bus.location+Vector((.43,.65,1.75));look=bus.location+Vector((.20,8.0,1.05))
cam.rotation_euler=(look-cam.location).to_track_quat('-Z','Y').to_euler()
cam.data.sensor_fit='VERTICAL';cam.data.sensor_height=24;cam.data.lens=15;cam.data.clip_start=.025
for o in driver.children:
 if o.name.startswith(('Head','Hair','Eye','Ear','Nose','Mouth','Torso','Neck')):o.hide_render=True
scene.render.resolution_x=1080;scene.render.resolution_y=1920;scene.render.resolution_percentage=100
scene.render.engine='CYCLES';scene.cycles.samples=4;scene.cycles.use_denoising=False;scene.cycles.max_bounces=3;scene.cycles.diffuse_bounces=1
scene.render.threads_mode='FIXED';scene.render.threads=8
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'blender'/'ANGKOT-Bogor-City-Transit.blend'))
# Export original full scene; scene local data, actor markers and seat anchors retained.
bpy.ops.object.select_all(action='DESELECT')
for o in [world,*world.children_recursive]:o.select_set(True)
bpy.context.view_layer.objects.active=world
bpy.ops.export_scene.fbx(filepath=str(root/'unity'/'Assets'/'Angkot3D'/'Models'/'AngkotBogorBlock.fbx'),use_selection=True,object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,add_leaf_bones=False,bake_anim=False,mesh_smooth_type='FACE')
print('ANGKOT_MODEL_READY',len(bpy.data.objects),'objects',flush=True)
scene.render.filepath=str(root/'previews'/'ANGKOT-POV-Raw.png');bpy.ops.render.render(write_still=True)
