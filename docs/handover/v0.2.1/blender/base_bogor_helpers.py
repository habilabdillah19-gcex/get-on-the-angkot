"""Original procedural KOLING neighborhood: fictional art block inspired by Bogor. Not a geographic map."""
import bpy, math, random, os
from mathutils import Vector
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
R=random.Random(43221)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=44
scene.cycles.use_denoising=False
scene.render.resolution_x=1280
scene.render.resolution_y=720
scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.render.threads_mode='FIXED'
scene.render.threads=8
scene.view_settings.view_transform='AgX'
scene.view_settings.exposure=.18
scene.world=bpy.data.worlds.new('Soft morning sky')
scene.world.use_nodes=True
back=scene.world.node_tree.nodes.get('Background')
back.inputs[0].default_value=(.56,.69,.80,1)
back.inputs[1].default_value=.52
# Materials: procedural Blender surface detail; Unity FBX exports base colors, not procedural shaders.
def mat(name,col,rough=.68,metal=0,noise=False,scale=65):
    m=bpy.data.materials.new(name);m.diffuse_color=(*col,1);m.use_nodes=True
    n=m.node_tree.nodes;ln=m.node_tree.links;bs=n.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=(*col,1);bs.inputs['Roughness'].default_value=rough;bs.inputs['Metallic'].default_value=metal
    if noise:
        tex=n.new('ShaderNodeTexNoise');tex.inputs['Scale'].default_value=scale;tex.inputs['Detail'].default_value=3
        coord=n.new('ShaderNodeTexCoord'); ln.new(coord.outputs['Object'],tex.inputs['Vector'])
        ramp=n.new('ShaderNodeValToRGB')
        ramp.color_ramp.elements[0].position=.18;ramp.color_ramp.elements[0].color=tuple(max(0,v*.68) for v in col)+(1,)
        ramp.color_ramp.elements[1].position=.82;ramp.color_ramp.elements[1].color=tuple(min(1,v*1.27) for v in col)+(1,)
        ln.new(tex.outputs['Fac'],ramp.inputs[0]);ln.new(ramp.outputs[0],bs.inputs['Base Color'])
        bump=n.new('ShaderNodeBump');bump.inputs['Strength'].default_value=.20;bump.inputs['Distance'].default_value=.034
        ln.new(tex.outputs['Fac'],bump.inputs['Height']);ln.new(bump.outputs[0],bs.inputs['Normal'])
    return m
asphalt=mat('Rain-season asphalt',(0.095,.115,.112),.56,noise=True,scale=19)
sidewalk=mat('Concrete paving',(.39,.39,.34),.88,noise=True,scale=9)
curb=mat('Curb concrete',(.58,.57,.53),.76,noise=True,scale=11)
dark=mat('Dark trim',(.045,.064,.059),.5)
rubber=mat('Rubber tire',(.022,.025,.024),.96)
metal=mat('Brushed alloy',(.41,.46,.45),.39,.75)
chrome=mat('Satin metal',(.20,.24,.22),.34,.65)
glass=mat('Tinted glass',(.085,.17,.21),.22,.45)
roof=mat('Metal roofing',(.18,.23,.22),.64,noise=True,scale=24)
cream=mat('Road marking ivory',(.86,.84,.68),.8)
white=mat('Off white',(.74,.74,.65),.6)
red=mat('Tail lamp red',(.57,.044,.025),.35)
light_red=mat('Traffic red signal',(.8,.024,.011),.2)
bs=light_red.node_tree.nodes.get('Principled BSDF');bs.inputs['Emission Color'].default_value=(1,.018,.004,1);bs.inputs['Emission Strength'].default_value=2.3
amber=mat('Signal inactive amber',(.23,.16,.048),.6)
green=mat('Signal inactive green',(.07,.22,.10),.65)
trunk=mat('Tree bark',(.16,.103,.067),.88,noise=True,scale=12)
leaves=[mat('Leaf canopy '+str(i),c,.88) for i,c in enumerate([(.12,.23,.095),(.19,.31,.115),(.24,.35,.14),(.12,.28,.14),(.28,.38,.17)])]
plaster=[mat('Plaster '+str(i),c,.77,noise=True,scale=7) for i,c in enumerate([(.51,.49,.41),(.62,.59,.49),(.43,.48,.43),(.57,.60,.57),(.41,.38,.35),(.68,.62,.52)])]
window_m=[mat('Window '+str(i),c,.25,.25) for i,c in enumerate([(.07,.14,.17),(.17,.25,.27),(.31,.34,.29),(.09,.14,.13)])]
skin=[mat('Skin '+str(i),c,.58) for i,c in enumerate([(.48,.30,.18),(.67,.45,.29),(.37,.24,.17),(.57,.37,.23)])]
jackets=[mat('Jacket '+str(i),c,.91) for i,c in enumerate([(.13,.26,.29),(.21,.27,.16),(.35,.16,.10),(.26,.24,.19),(.33,.36,.32),(.49,.42,.23),(.14,.15,.18),(.53,.52,.43)])]
pants=[mat('Trouser '+str(i),c,.85) for i,c in enumerate([(.057,.077,.078),(.14,.19,.21),(.19,.17,.14),(.12,.14,.13)])]
paints=[mat('Vehicle paint '+str(i),c,.32,.11) for i,c in enumerate([(.14,.26,.21),(.49,.43,.21),(.37,.40,.38),(.15,.21,.24),(.65,.66,.61),(.29,.17,.12)])]
# Reusable primitive meshes per material, for source scene sharing and performance.
cache={}
def primitive(kind,material):
    key=(kind,material.name)
    if key in cache:return cache[key]
    if kind=='box':bpy.ops.mesh.primitive_cube_add(size=1)
    elif kind=='ball':bpy.ops.mesh.primitive_uv_sphere_add(segments=12,ring_count=8,radius=.5)
    elif kind=='ico':bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2,radius=.5)
    elif kind=='cyl':bpy.ops.mesh.primitive_cylinder_add(vertices=12,radius=.5,depth=1)
    elif kind=='torus':bpy.ops.mesh.primitive_torus_add(major_segments=16,minor_segments=8,major_radius=.4,minor_radius=.10)
    else:raise ValueError(kind)
    ob=bpy.context.object;mesh=ob.data;mesh.materials.append(material);mesh.name=kind+'_'+material.name
    if kind!='box':
        for poly in mesh.polygons:poly.use_smooth=True
    bpy.data.objects.remove(ob,do_unlink=True);cache[key]=mesh;return mesh
def obj(name,k,loc,scale,m,parent=None,rot=None):
    ob=bpy.data.objects.new(name,primitive(k,m));scene.collection.objects.link(ob);ob.parent=parent;ob.location=loc;ob.scale=scale
    if rot:ob.rotation_euler=rot
    return ob
def box(n,l,s,m,p=None,r=None):return obj(n,'box',l,s,m,p,r)
def ball(n,l,s,m,p=None,r=None):return obj(n,'ball',l,s,m,p,r)
def cyl(n,l,s,m,p=None,r=None):return obj(n,'cyl',l,s,m,p,r)
def torus(n,l,s,m,p=None,r=None):return obj(n,'torus',l,s,m,p,r)
def empty(n,l=(0,0,0),p=None):
    o=bpy.data.objects.new(n,None);scene.collection.objects.link(o);o.parent=p;o.location=l;return o
def rod(n,a,b,r,m,p=None):
    a,b=Vector(a),Vector(b);o=cyl(n,(a+b)/2,(2*r,2*r,(b-a).length),m,p)
    o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();return o
world=empty('KOLING_Prototype_Block')
forest=mat('KOLING forest paint',(.07,.24,.15),.39,.19)
espresso=mat('KOLING espresso',(.17,.10,.058),.64)
gold=mat('Brass accent',(.72,.43,.14),.34,.55)
canvasm=mat('Cream canvas',(.84,.77,.59),.9)
redbrick=mat('Warm brick',(.53,.25,.15),.83,noise=True,scale=14)
greenery=mat('Grass verge',(.19,.31,.12),.88,noise=True,scale=24)
drink=mat('Coffee',(.22,.095,.045),.39)
grey=mat('Stone paving',(.41,.42,.39),.82,noise=True,scale=17)
sunlight=mat('Shop warm interior',(.75,.53,.28),.65)
sunlight.node_tree.nodes.get('Principled BSDF').inputs['Emission Color'].default_value=(1,.65,.28,1)
sunlight.node_tree.nodes.get('Principled BSDF').inputs['Emission Strength'].default_value=.45

def label(name,txt,loc,size,material,parent,rot=(math.pi/2,0,0)):
    curve=bpy.data.curves.new(name,'FONT');curve.body=txt;curve.align_x='CENTER';curve.align_y='CENTER';curve.size=size;curve.extrude=.0007;curve.resolution_u=4
    ob=bpy.data.objects.new(name,curve);scene.collection.objects.link(ob);ob.parent=parent;ob.location=loc;ob.rotation_euler=rot;curve.materials.append(material)
    bpy.context.view_layer.update()
    ev=ob.evaluated_get(bpy.context.evaluated_depsgraph_get());me=bpy.data.meshes.new_from_object(ev)
    # Convert letters into mesh so FBX contains real original signage.
    mo=bpy.data.objects.new(name+'_mesh',me);scene.collection.objects.link(mo);mo.parent=parent;mo.location=loc;mo.rotation_euler=rot
    bpy.data.objects.remove(ob,do_unlink=True);return mo

# Fictional art block; no real coordinates or claims of legal vending.
box('Ground',(0,9,-.34),(75,89,.50),greenery,world)
box('Boulevard',(0,7,-.045),(10.8,67,.14),asphalt,world)
box('Junction apron',(0,36,-.048),(37,10,.14),asphalt,world)
for x in (-6.7,6.7):
    box('Pavement',(x,4,.035),(2.5,59,.15),grey,world)
    box('Curb',(x+(-1 if x>0 else 1)*1.23,4,.07),(.18,59,.19),curb,world)
    for y in range(-25,34,2):
        box('Paving seam',(x,y,.115),(2.35,.025,.012),dark,world)
    box('Verge',(x*1.22,4,.02),(1.0,56,.10),greenery,world)
for y in range(-24,30,4):
    box('Lane marking',(0,y,.035),(.10,1.65,.014),cream,world)
for x in [-5.1,-4.35,-3.6,-2.85,-2.1,-1.35,-.6,.15,.9,1.65,2.4,3.15,3.9,4.65]:
    box('Crossing stripe',(x,26,.035),(.36,1.8,.012),cream,world)
# A clearly fictional designated service bay beside sidewalk, not a real vendor zone.
bay=empty('Fixture_Standby_Bay',(-4.35,8,0),world)
box('Training bay outline',(0,0,.033),(1.55,3.3,.016),green, bay)
box('Bay inlay',(0,0,.047),(1.35,3.08,.012),asphalt,bay)
# Corner training sign
rod('Standby signpost',(-6.05,8,0),(-6.05,8,2.05),.033,metal,world)
box('Standby sign',(-6.05,7.95,1.92),(.68,.06,.43),forest,world)
label('Standby printed','KOLING',(-6.05,7.912,1.98),.105,cream,world)
label('Standby printed small','ZONA LATIHAN',(-6.05,7.91,1.84),.060,cream,world)

# Landmark inspired by the idea of Tugu Kujang, original stylized approximation (not measured reconstruction).
def taper(name,z1,z2,w1,w2,material,parent):
    v=[(-w1/2,-w1/2,z1),(w1/2,-w1/2,z1),(w1/2,w1/2,z1),(-w1/2,w1/2,z1),(-w2/2,-w2/2,z2),(w2/2,-w2/2,z2),(w2/2,w2/2,z2),(-w2/2,w2/2,z2)]
    f=[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
    me=bpy.data.meshes.new(name);me.from_pydata(v,[],f);me.materials.append(material);me.update();o=bpy.data.objects.new(name,me);scene.collection.objects.link(o);o.parent=parent;return o
mark=empty('Bogor_inspired_monument', (0,35,0),world)
cyl('Island',(0,0,.11),(7.0,7.0,.22),greenery,mark)
cyl('Stone island rim',(0,0,.10),(7.4,7.4,.16),curb,mark)
box('Plinth steps',(0,0,.35),(4.35,4.35,.32),grey,mark)
box('Plinth upper',(0,0,.65),(3.65,3.65,.33),redbrick,mark)
taper('Monument base',.8,2.0,3.0,1.9,redbrick,mark)
taper('Monument shaft',2.0,12.9,1.7,.74,white,mark)
box('Burgundy ribbon',(0,-.83,5.1),(.36,.12,6.5),redbrick,mark)
taper('Crown cap',12.9,13.2,.86,.7,gold,mark)
# Original abstract curved crest resembling local heritage shape; not exact sculptural reproduction.
pts=[(-.08,0,13.1),(.72,0,13.2),(1.07,0,13.65),(.84,0,14.12),(.35,0,14.40),(.52,0,15.3),(.02,0,14.61),(-.30,0,14.1)]
verts=[(x,y+off,z) for off in (-.11,.11) for x,y,z in pts]
n=len(pts);faces=[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
mesh=bpy.data.meshes.new('Crest original');mesh.from_pydata(verts,[],faces);mesh.materials.append(gold);mesh.update()
crest=bpy.data.objects.new('Original crest',mesh);scene.collection.objects.link(crest);crest.parent=mark
for x in [-2.0,2.0]:
 for y in [-2.0,2.0]:
    ball('Plinth shrub',(x,y,.56),(.7,.8,.65),R.choice(leaves),mark)

# More intimate neighborhood scale: independent shops, recessed storefronts, signage and awnings.
def shop(n,x,y,w,d,h,side,title):
    p=empty(n,(x,y,0),world);m=R.choice(plaster)
    box('Masonry volume',(0,0,h*.5),(w,d,h),m,p)
    box('Roof fascia',(0,0,h+.09),(w+.20,d+.20,.24),roof,p)
    floors=max(2,round(h/2.7));span=d
    for floor in range(1,floors):
      zh=(floor+.57)*h/floors
      for col in range(3):
        u=-d/2+(col+.5)*d/3
        box('Upper frame',(side*(w/2+.035),u,zh),(.10,1.19,1.31),dark,p)
        box('Glazing',(side*(w/2+.10),u,zh),(.06,1.02,1.13),R.choice(window_m),p)
        box('Mullion',(side*(w/2+.145),u,zh),(.04,.045,1.1),metal,p)
        box('Sill',(side*(w/2+.15),u,zh-.64),(.24,1.29,.082),curb,p)
      box('Floor band',(side*(w/2+.04),0,floor*h/floors),(.12,d,.11),R.choice(plaster),p)
    # Storefront with door, display, and shallow awning.
    for u in (-1.5,0,1.5):
       box('Shop glass',(side*(w/2+.08),u,1.06),(.09,1.34,2.03),glass if u==0 else window_m[1],p)
       box('Shop frame',(side*(w/2+.12),u-0.66,1.06),(.08,.06,2.03),dark,p)
    signmat=forest if title=='WARUNG' else R.choice(paints)
    box('Sign fascia',(side*(w/2+.15),0,2.65),(.13,d*.87,.55),signmat,p)
    # Text faces towards road from each side.
    rot=(math.pi/2,0,math.pi/2 if side>0 else -math.pi/2)
    label('Shop name',title,(side*(w/2+.23),0,2.66),.30,cream,p,rot)
    box('Canopy',(side*(w/2+.65),0,2.24),(1.20,d*.88,.14),canvasm,p)
    for u in (-d*.36,d*.36):rod('Canopy support',(side*(w/2+.2),u,2.16),(side*(w/2+1.16),u,2.16),.022,metal,p)
    box('Entry step',(side*(w/2+.35),0,.17),(.67,3.7,.24),curb,p)
shop_titles=['WARUNG','TOKO HARIAN','KEDAI','ROTI','BENGKEL','TOKO BUNGA','PASAR MINI','KIOS']
for side in (-1,1):
 for i,y in enumerate(range(-18,25,7)):
    shop('Shop block',side*(12.2+R.uniform(0,.6)),y,7.4,6.6,R.choice([5.8,7.6,9.5]),-side,shop_titles[(i+(0 if side<0 else 4))%len(shop_titles)])
# Higher buildings behind boulevard, simplified distance silhouette.
for i,x in enumerate(range(-24,25,8)):
    p=empty('Background block',(x,46+R.uniform(0,2),0),world);h=R.uniform(8,15)
    box('Building',(0,0,h/2),(7.5,7,h),R.choice(plaster),p)
    for z in range(2,int(h)-1,3):box('Window band',(0,-3.53,z),(5.8,.07,.82),window_m[i%4],p)
# tropical foliage with layered, clustered leaf volumes
def tree(x,y,scale):
 p=empty('Rain tree',(x,y,0),world);rod('Trunk',(0,0,0),(0,0,3.3*scale),.16*scale,trunk,p)
 for i in range(9):
    a=R.uniform(0,math.tau);d=R.uniform(.3,1.5)*scale
    end=(math.cos(a)*d,math.sin(a)*d,R.uniform(2.8,4.5)*scale)
    rod('Branch',(0,0,2.1*scale),end,.043*scale,trunk,p)
    obj('Foliage cluster','ico',end,(R.uniform(1.8,3.0)*scale,R.uniform(1.8,2.9)*scale,R.uniform(1.6,2.8)*scale),R.choice(leaves),p)
    for j in range(4):
     q=(end[0]+R.uniform(-.8,.8)*scale,end[1]+R.uniform(-.8,.8)*scale,end[2]+R.uniform(-.55,.7)*scale)
     obj('Canopy detail','ico',q,(R.uniform(.7,1.4)*scale,R.uniform(.7,1.4)*scale,R.uniform(.6,1.3)*scale),R.choice(leaves),p)
for side in (-1,1):
 for y in (-20,-7,4,16,28):tree(side*8.1,y,R.uniform(.95,1.25))
# street lights + planter benches
for side in (-1,1):
 for y in (-20,-8,6,20,29):
    p=empty('Street lamp',(side*5.92,y,.0),world)
    rod('Pole',(0,0,0),(0,0,5.7),.055,metal,p)
    rod('Arm',(0,0,5.7),(-side*.95,0,5.85),.035,metal,p)
    box('Fixture',(-side*1.03,0,5.8),(.44,.21,.13),dark,p)
for y in (-1,13):
    p=empty('Street planter',(-7.3,y,.11),world)
    box('Planter',(0,0,.27),(.80,1.3,.55),grey,p)
    for j in range(5):ball('Plant',(R.uniform(-.25,.25),R.uniform(-.5,.5),.75),(.45,.55,.72),R.choice(leaves),p)
# fictional traffic, parked ordinary vehicles and one angkot-style generic minivan
def car(n,x,y,kind,pnt,heading=0):
 p=empty(n,(x,y,0),world);p.rotation_euler[2]=heading
 L,W,H={'sedan':(3.8,1.65,1.31),'minivan':(3.9,1.72,1.74)}[kind]
 o=box('Lower body',(0,0,.61),(W,L,.72),pnt,p);mod=o.modifiers.new('Rounded body','BEVEL');mod.width=.11;mod.segments=3
 cabin=box('Cabin',(0,-.10,(H+.95)/2),(W*.82,L*(.62 if kind=='sedan' else .84),H-.95),glass,p);mod=cabin.modifiers.new('Cabin edges','BEVEL');mod.width=.08
 box('Roof',(0,-.10,H),(W*.85,L*(.63 if kind=='sedan' else .84),.12),pnt,p)
 for yy in (-L*.28,L*.28):
  for xx in (-W*.50,W*.50):
   torus('Tire',(xx,yy,.32),(.60,.60,.9),rubber,p,(0,math.pi/2,0))
   cyl('Wheel rim',(xx,yy,.32),(.42,.42,.19),metal,p,(0,math.pi/2,0))
 for xx in (-W*.33,W*.33):
   box('Lamp',(xx,L*.5,.76),(.23,.06,.13),cream,p)
   box('Tail lamp',(xx,-L*.5,.76),(.21,.06,.13),red,p)
 if kind=='minivan':
   # Neutral angkot-like color scheme without real route/company markings.
   box('Trim stripe',(W*.5+.015,0,.85),(.03,L*.88,.11),cream,p)
 return p
car('AmbientAngkot',2.8,13,'minivan',paints[0],math.pi)
car('AmbientSedan',-2.85,20,'sedan',paints[4],0)
car('ParkedCar',4.3,-7,'sedan',paints[3],0)
# Original bicycle, rather than motorcycle. Front points +Y.
bike=empty('KOLING_PlayerBike',(-3.65,-13,0),world)
def wheel(p,name,y):
    w=empty(name,(0,y,.39),p)
    torus('Rubber tire',(0,0,0),(.78,.78,.31),rubber,w,(0,math.pi/2,0))
    torus('Alloy rim',(0,0,0),(.70,.70,.19),metal,w,(0,math.pi/2,0))
    cyl('Hub',(0,0,0),(.09,.09,.14),chrome,w,(0,math.pi/2,0))
    for i in range(14):
      a=i*math.tau/14
      rod('Spoke',(0,0,0),(0,.335*math.cos(a),.335*math.sin(a)),.0055,metal,w)
    return w
wheel(bike,'WheelRear',-.80);wheel(bike,'WheelFront',.83)
# frame triangulation, crank and handlebar
for a,b,r in [
 ((0,-.80,.39),(0,-.22,.94),.025),((0,-.22,.94),(0,.58,.96),.027),
 ((0,.58,.96),(0,.02,.43),.030),((0,.02,.43),(0,-.22,.94),.027),
 ((0,.02,.43),(0,-.80,.39),.027),((0,.83,.39),(0,.58,.96),.028)]:
    rod('Bike tubing',a,b,r,forest,bike)
rod('Seat post',(0,-.22,.82),(0,-.24,1.11),.024,metal,bike)
ball('Saddle',(0,-.27,1.11),(.24,.37,.095),dark,bike)
rod('Bar stem',(0,.58,.96),(0,.54,1.27),.035,metal,bike)
rod('Handlebar',(-.35,.57,1.29),(.35,.57,1.29),.027,metal,bike)
for side in (-1,1):rod('Grip',(side*.25,.57,1.29),(side*.40,.57,1.29),.040,dark,bike)
cyl('Crank ring',(0,.02,.43),(.26,.26,.045),metal,bike,(0,math.pi/2,0))
for side in (-1,1):
    rod('Crank arm',(side*.03,.02,.43),(side*.16,.02+.16*side,.43),.018,chrome,bike)
    box('Pedal',(side*.20,.02+.16*side,.43),(.13,.24,.035),dark,bike)
# Rear cargo rack, branded original coffee box and thermos/cups.
for side in (-1,1):
    rod('Rack strut',(side*.16,-.80,.39),(side*.24,-.65,1.1),.022,metal,bike)
box('Rack platform',(0,-.77,1.10),(.73,.77,.06),metal,bike)
cargo=empty('KOLING_Cargo',(0,-.86,1.12),bike)
cargo.scale=(.92,.92,.80)
cargobody=box('Coffee cargo box',(0,0,.32),(.76,.80,.62),forest,cargo)
be=cargobody.modifiers.new('Rounded corners','BEVEL');be.width=.045;be.segments=3
box('Cream rear panel',(0,-.409,.31),(.64,.035,.46),canvasm,cargo)
label('Rear brand','KOLING',(0,-.436,.36),.166,forest,cargo)
label('Rear tagline','BOGOR STREET COFFEE',(0,-.44,.19),.039,espresso,cargo)
box('Lid',(0,0,.66),(.80,.84,.075),espresso,cargo)
box('Left display panel',(-.39,0,.31),(.045,.64,.46),canvasm,cargo)
label('Side brand','KOLING',(-.418,0,.36),.13,forest,cargo,(math.pi/2,0,-math.pi/2))
for i,x in enumerate((-.22,0,.22)):
    cyl('Vacuum flask',(x,.10,.91),(.14,.14,.43),metal if i!=1 else cream,cargo)
    cyl('Flask lid',(x,.10,1.14),(.15,.15,.055),espresso,cargo)
    cyl('Flask foot',(x,.10,.69),(.15,.15,.035),dark,cargo)
# Short paper cup stack with colored sleeves.
for i in range(4):
    cyl('Paper cup stack',(.22,-.22,.76+i*.053),(.103,.103,.11),cream,cargo)
cyl('Sample drink',(-.19,-.22,.765),(.14,.14,.14),cream,cargo)
cyl('Drink sleeve',(-.19,-.22,.77),(.145,.145,.075),forest,cargo)
# Rider pose: seated, forward lean, arms on bar and legs placed at pedal/crank.
rider=empty('KOLING_Vendor', (0,0,0),bike)
vendor_cloth=mat('Vendor moss work shirt',(.22,.32,.19),.84);vendor_pants=mat('Vendor denim',(.12,.16,.18),.92)
ball('Hips',(0,-.26,1.18),(.37,.29,.28),vendor_pants,rider)
ball('Torso',(0,-.06,1.43),(.43,.36,.63),vendor_cloth,rider,(-.31,0,0))
rod('Neck',(0,.045,1.69),(0,.10,1.78),.064,skin[1],rider)
ball('Head',(0,.11,1.87),(.235,.25,.29),skin[1],rider)
ball('Hair',(0,.095,1.97),(.25,.26,.15),dark,rider)
ball('Cap',(0,.13,1.99),(.255,.26,.10),forest,rider)
box('Cap brim',(0,.29,1.985),(.23,.16,.025),forest,rider)
for side in (-1,1):
    rod('Upper arm',(side*.19,.075,1.61),(side*.27,.31,1.48),.063,vendor_cloth,rider)
    rod('Forearm',(side*.27,.31,1.48),(side*.34,.56,1.29),.052,skin[1],rider)
    ball('Hand',(side*.34,.57,1.29),(.11,.09,.08),skin[1],rider)
    rod('Thigh',(side*.14,-.24,1.17),(side*.20,.20,.86),.078,vendor_pants,rider)
    rod('Calf',(side*.20,.20,.86),(side*.20,.02+.16*side,.48),.059,vendor_pants,rider)
    ball('Shoe',(side*.20,.07+.16*side,.46),(.13,.26,.10),dark,rider)
# Anonymous pedestrian/customer and modular sidewalk life.
def pedestrian(name,x,y,rot=0,shirtmat=None):
 p=empty(name,(x,y,0),world);p.rotation_euler[2]=rot;j=shirtmat or R.choice(jackets);sk=R.choice(skin);tr=R.choice(pants)
 ball('Torso',(0,0,1.16),(.40,.28,.60),j,p)
 rod('Neck',(0,0,1.42),(0,0,1.54),.073,sk,p)
 ball('Head',(0,0,1.62),(.235,.25,.28),sk,p)
 ball('Hair',(0,-.013,1.70),(.245,.25,.13),dark,p)
 for side in (-1,1):
    rod('Sleeve',(side*.19,0,1.34),(side*.26,.02,.93),.065,j,p)
    ball('Hand',(side*.26,.02,.88),(.10,.11,.13),sk,p)
    rod('Trouser',(side*.11,0,.89),(side*.12,0,.13),.083,tr,p)
    ball('Shoe',(side*.12,.06,.08),(.16,.27,.12),dark,p)
 return p
for side in (-1,1):
 for i in range(8):
    pedestrian('Resident',side*R.uniform(6.45,7.42),R.uniform(-18,28),R.uniform(-math.pi,math.pi))
customer=pedestrian('KOLING_CustomerActor',-6.4,10.8,math.pi*.5,mat('Customer light jacket',(.49,.36,.22),.85))
# Marker empties are preserved in FBX; prototype coordinates only.
startpos=Vector((-3.65,-13,0));stoppos=Vector((-4.34,8,0))
custstart=Vector((-6.4,10.8,0));custservice=Vector((-5.55,9.6,0))
markers={'RideStartMarker':startpos,'StandbyMarker':stoppos,'CustomerStartMarker':custstart,'CustomerServiceMarker':custservice}
for name,pos in markers.items():empty(name,pos,world)
# Lighting with soft late morning warm sunlight and skylight.
def light(n,kind,loc,energy,size,look=None):
 d=bpy.data.lights.new(n,kind);d.energy=energy
 if kind=='AREA':d.shape='DISK';d.size=size
 if kind=='SUN':d.angle=.12
 ob=bpy.data.objects.new(n,d);scene.collection.objects.link(ob);ob.location=loc
 if look:ob.rotation_euler=(Vector(look)-ob.location).to_track_quat('-Z','Y').to_euler()
 return ob
sun=light('Warm Bogor morning','SUN',(-14,-16,24),2.1,1,(0,0,0));sun.data.color=(1,.88,.74)
fill=light('Soft sky bounce','AREA',(5,-1,18),2400,22,(0,0,0));fill.data.color=(.78,.89,1)
# Preview camera follows the vendor from behind, then a separate 3/4 selling angle.
def cam(name,pos,look,lens=33):
 data=bpy.data.cameras.new(name);ob=bpy.data.objects.new(name,data);scene.collection.objects.link(ob)
 ob.location=pos;ob.rotation_euler=(Vector(look)-ob.location).to_track_quat('-Z','Y').to_euler()
 data.lens=lens;data.sensor_fit='HORIZONTAL';data.sensor_width=36;data.clip_end=130
 return ob
ride=cam('PreviewRide',(-5.0,-20.5,3.3),(-2.7,-5.6,1.85),28)
sell=cam('PreviewStandby',(-.12,3.1,2.9),(-4.8,8.9,1.45),35)
scene.camera=ride
# Source scene opens in driving state.
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'blender'/'KOLING-Bogor-Inspired-Block.blend'))
bpy.ops.object.select_all(action='DESELECT')
for o in [world,*world.children_recursive]:o.select_set(True)
bpy.context.view_layer.objects.active=world
bpy.ops.export_scene.fbx(filepath=str(ROOT/'unity'/'Assets'/'Koling3D'/'Models'/'KolingBlock.fbx'),use_selection=True,object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,add_leaf_bones=False,bake_anim=False,mesh_smooth_type='FACE')
# Render genuine landscape camera takes with original geometry and light.
scene.camera=ride;scene.render.filepath=str(ROOT/'previews'/'KOLING-3D-Driving.png');bpy.ops.render.render(write_still=True)
bike.location=stoppos;customer.location=custservice;customer.rotation_euler[2]=-math.pi/2
scene.camera=sell;scene.render.filepath=str(ROOT/'previews'/'KOLING-3D-Standby.png');bpy.ops.render.render(write_still=True)
print('KOLING_SCENE_GENERATED',len(bpy.data.objects),'objects')
