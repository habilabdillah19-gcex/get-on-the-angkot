"""Second visual pass: realistic-inspired compact right-hand-drive minibus cockpit."""
import bpy,math
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[1];scene=bpy.context.scene
src=(root/'blender/base_bogor_helpers.py').read_text()
for a,b in [('def mat(', 'asphalt=mat('),('cache={}','world=empty('),('def label(', '# Fictional art block')]:exec(src[src.index(a):src.index(b)])
bus=bpy.data.objects['ANGKOT_PlayerVehicle'];steer=bpy.data.objects['ANGKOT_SteeringWheel']
dark=mat('Dash graphite ABS',(.028,.031,.034),.76,noise=True,scale=90)
grain=mat('Dash charcoal grained plastic',(.052,.055,.058),.64,noise=True,scale=110)
dial=mat('Matte black dial',(.014,.018,.020),.88);white=mat('Dial off-white',(.86,.89,.86),.5);red=mat('Needle vermilion',(.86,.065,.038),.42)
metal=mat('Satin instrument trim',(.11,.12,.13),.45,.25);rubber=mat('Steering wheel textured black rubber',(.024,.025,.026),.87,noise=True,scale=65)
lcd=mat('Radio LCD dark',(.09,.14,.095),.48)
em=mat('LCD numeral',(.52,.77,.24),.55);bs=em.node_tree.nodes.get('Principled BSDF');bs.inputs['Emission Color'].default_value=(.47,.73,.2,1);bs.inputs['Emission Strength'].default_value=.35
def bevel(o,w=.025):
 m=o.modifiers.new('Molded edge','BEVEL');m.width=w;m.segments=4
 return o
def remove(o):bpy.data.objects.remove(o,do_unlink=True)
for o in list(bus.children):
 if o.name.startswith(('Dashboard','Instrument','Gauge','Air vent','Vent slat','Radio','Windscreen pillar','Windshield upper frame','Rear mirror')):
  remove(o)
for o in list(steer.children):remove(o)
# Molded horizontal top, narrow fascia, instrument hood above the steering column.
bevel(box('Dashboard top molding',(0,1.57,1.15),(1.64,.64,.19),grain,bus),.06)
bevel(box('Dashboard fascia',(0,1.265,1.00),(1.62,.12,.27),dark,bus),.04)
bevel(box('Instrument binnacle hood',(.43,1.35,1.25),(.50,.43,.23),dark,bus),.055)
bevel(box('Instrument recess',(.43,1.11,1.26),(.455,.045,.185),dial,bus),.025)
# Cluster of two unequal dials integrated in one recessed housing. Numbers and needle colored in natural analog style.
for x,rad,mode in ((.396,.078,'speed'),(.55,.056,'aux')):
 z=1.265
 cyl('Dial rim',(x,1.082,z),(2*rad,2*rad,.012),metal,bus,(math.pi/2,0,0))
 cyl('Dial black surface',(x,1.073,z),(1.85*rad,1.85*rad,.01),dial,bus,(math.pi/2,0,0))
 for j in range(21 if mode=='speed' else 9):
  n=20 if mode=='speed' else 8;ang=math.radians(225-270*j/n)
  r1=rad*.86;r2=rad*(.69 if j%5==0 else .78)
  rod('Fine tick',(x+r1*math.cos(ang),1.065,z+r1*math.sin(ang)),(x+r2*math.cos(ang),1.065,z+r2*math.sin(ang)),.0014,white,bus)
  if j%5==0 and mode=='speed':
   label('Speed numeral',str(j*6),(x+rad*.53*math.cos(ang),1.061,z+rad*.53*math.sin(ang)),.012,white,bus)
 needle=empty('Analog speed needle' if mode=='speed' else 'Analog fuel needle',(x,1.061,z),bus)
 rod('Needle',(0,0,0),(-rad*.59,0,-rad*.34),.0026,red,needle);cyl('Needle pivot',(0,-.003,0),(.012,.012,.006),white,needle,(math.pi/2,0,0))
 label('Dial units','km/h' if mode=='speed' else 'FUEL', (x,1.059,z-.029),.012,white,bus)
# odometer, small switch indicators, center fascia, HVAC, radio, glove compartment.
box('Odometer LCD',(.396,1.063,1.214),(.072,.007,.017),lcd,bus);label('Odometer digits','143620',(.396,1.057,1.214),.010,white,bus)
for x in (-.19,.015):
 bevel(box('Center air vent',(x,1.245,1.159),(.175,.035,.065),dark,bus),.008)
 for k in range(5):box('Vent blade',(x,1.222,1.138+k*.01),(.147,.013,.005),metal,bus)
 box('Vent slider',(x,1.212,1.159),(.018,.015,.033),metal,bus)
bevel(box('Single DIN radio',(-.085,1.249,1.074),(.38,.041,.067),dark,bus),.008)
box('Radio display',(-.063,1.222,1.079),(.20,.006,.028),lcd,bus)
label('Radio display digits','FM  98.6',(-.064,1.218,1.079),.019,em,bus)
cyl('Radio knob',(-.232,1.216,1.073),(.041,.041,.032),metal,bus,(math.pi/2,0,0))
for j in range(5):box('Radio key',(.069+j*.022,1.216,1.059),(.016,.01,.014),metal,bus)
for x in (-.19,-.075,.04):
 cyl('HVAC control knob',(x,1.219,.985),(.067,.067,.035),rubber,bus,(math.pi/2,0,0))
 rod('HVAC indicator',(x,1.197,.986),(x,1.197,1.01),.0023,white,bus)
bevel(box('Glove box cover',(-.51,1.247,.995),(.47,.035,.14),grain,bus),.018)
box('Glove box handle',(-.51,1.223,1.022),(.11,.018,.027),dark,bus)
# steering wheel with true circular rim, three spokes, raised center horn pad.
steer.location=(.43,1.11,1.17);steer.rotation_euler.x=math.radians(57)
# helper torus nonuniform z was visually tubular; use actual torus mesh major/minor radius.
bpy.ops.mesh.primitive_torus_add(major_segments=64,minor_segments=12,major_radius=.182,minor_radius=.017)
o=bpy.context.object;o.name='Steering wheel molded ring';o.parent=steer;o.location=(0,0,0);o.data.materials.append(rubber)
for f in o.data.polygons:f.use_smooth=True
for a in (-math.pi/2,math.pi/6,5*math.pi/6):
 rod('Three spoke',(0,0,0),(.17*math.cos(a),.17*math.sin(a),0),.024,dark,steer)
bevel(box('Horn pad',(0,0,.018),(.157,.105,.047),dark,steer),.029)
label('Horn badge','ANGKOT',(0,.010,.044),.019,white,steer,(0,0,0))
# Narrow realistic pillars and edge, upper frame not occupying primary windshield.
for x in (-.82,.82):
 rod('Narrow windscreen pillar',(x,1.98,1.15),(x,1.83,2.12),.028,dark,bus)
box('Windshield upper frame',(0,1.82,2.095),(1.65,.07,.062),dark,bus)
# rear mirror narrow, near top.
bevel(box('Rear mirror casing',(0,1.67,1.98),(.30,.07,.095),dark,bus),.013)
box('Rear mirror reflectance',(0,1.623,1.98),(.27,.014,.072),metal,bus)
# remove oversized/duplicate cabin fill and reduce noise by lighting the cockpit naturally.
for o in list(bus.children):
 if o.name.startswith('Cabin soft bounce'):remove(o)
l=bpy.data.lights.new('Cockpit soft fill','AREA');l.energy=75;l.size=1.3
o=bpy.data.objects.new('Cockpit soft fill',l);scene.collection.objects.link(o);o.parent=bus;o.location=(0,.13,1.93);o.rotation_euler=(Vector((0,1.25,1.05))-o.location).to_track_quat('-Z','Y').to_euler()
# driver hands smaller and place grasp on steering.
driver=bpy.data.objects['ANGKOT_Driver']
for o in driver.children:
 if o.name.startswith('Driver hand'):
  o.scale*=.82
  o.location.y-=.06;o.location.z-=.065
 elif o.name.startswith('Driver forearm'):o.location.y-=.04
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
bpy.ops.export_scene.fbx(filepath=str(root/'unity/Assets/Angkot3D/Models/AngkotBogorBlock.fbx'),use_selection=False,object_types={'MESH','EMPTY'},add_leaf_bones=False,bake_anim=False)
