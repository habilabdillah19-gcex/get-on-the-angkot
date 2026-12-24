"""40s native Full HD cinematic ANKGOT game prototype. Local art coordinates only."""
import bpy,math,os
from mathutils import Vector
from pathlib import Path
root=Path(__file__).resolve().parent;scene=bpy.context.scene
def active_material(name,co,power):
 m=bpy.data.materials.get(name)
 if m is None:
  m=bpy.data.materials.new(name);m.diffuse_color=(*co,1);m.use_nodes=True;b=m.node_tree.nodes.get('Principled BSDF');b.inputs['Base Color'].default_value=(*co,1);b.inputs['Emission Color'].default_value=(*co,1);b.inputs['Emission Strength'].default_value=power
 return m
active_material('Indicator amber ON',(1,.38,.025),3);active_material('Traffic green ACTIVE',(.04,1,.15),3)
bus=bpy.data.objects['ANGKOT_PlayerVehicle'];door=bpy.data.objects['ANGKOT_SlidingDoor'];driver=bpy.data.objects['ANGKOT_Driver']
steer=bpy.data.objects['ANGKOT_SteeringWheel'];officer=bpy.data.objects['ANGKOT_DishubOfficer']
board=bpy.data.objects['ANGKOT_WaitingPassenger'];queue=bpy.data.objects['ANGKOT_WaitingQueue'];exit1=bpy.data.objects['ANGKOT_AlightingA'];exit2=bpy.data.objects['ANGKOT_AlightingB']
passengers=[bpy.data.objects['ANGKOT_Passenger_%02d'%i] for i in range(1,11)]
cam=bpy.data.objects['ANGKOT_POVCamera'];scene.camera=cam
traffic=bpy.data.objects['AmbientAngkot'];lead=bpy.data.objects['AmbientSedan'];trailing=bpy.data.objects['ANGKOT_TrailingCar']
traffic0=traffic.location.copy();lead0=lead.location.copy()
wheels=[o for o in bus.children if o.name.startswith('Wheel')]
door0=door.location.copy();steer0=steer.rotation_euler.copy()
roof=[o for o in bus.children if o.name.startswith(('Green roof','Interior headliner','Front destination panel','Front destination_mesh'))]
head=[o for o in driver.children if o.name.startswith(('Head','Hair','Eye','Ear','Nose','Mouth','Torso','Neck'))]
def vis(p,v):
 for o in [p,*p.children_recursive]:o.hide_render=not v
def clamp(v):return min(1,max(0,v))
def ease(v):v=clamp(v);return v*v*(3-2*v)
def lerp(a,b,q):return Vector(a).lerp(Vector(b),ease(q))
def setrod(o,a,b):
 a,b=Vector(a),Vector(b);o.location=(a+b)/2;o.scale.z=(b-a).length;o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler()
def actor_walk(p,t,active):
 stride=.08*math.sin(t*12) if active else 0
 for o in p.children:
  if o.name.startswith('Trouser'):
   side=1 if o.location.x>0 else -1;k=side*stride
   setrod(o,(side*.11,0,.89),(side*.12,k,.13+.04*abs(k)/.08))
  if o.name.startswith('Shoe'):
   side=1 if o.location.x>0 else -1;k=side*stride;o.location=(side*.12,.06+k,.08+.04*abs(k)/.08)
def gesture(p,t,start,end,seated=False):
 q=ease((t-start)/.35)*(1-ease((t-end)/.35))
 for o in p.children:
  if o.name.startswith('Sleeve') and o.location.x>0:
   setrod(o,(.19,0,1.34),Vector((.26,.02,.93)).lerp(Vector((.35,.24,1.43)),q))
  if o.name.startswith('Hand') and o.location.x>0:
   o.location=Vector((.26,.02,.88)).lerp(Vector((.35,.24,1.40)),q)
  if seated:
   # seated upper/forearm rises gently during complaint.
   if o.name.startswith('Forearm') and o.location.x>0:
    setrod(o,(.23,.04,.51),Vector((.18,.25,.58)).lerp(Vector((.25,.30,1.10)),q))
   if o.name.startswith('Hand') and o.location.x>0:
    o.location=Vector((.18,.27,.56)).lerp(Vector((.25,.30,1.09)),q)
# Consistent local positions between script and HUD, scene map points.
pC=Vector((-2.77,-1.5,0));p0=Vector((-3.18,-17,0));pA=Vector((-4.25,-5.8,0));pB=Vector((-4.25,8.8,0));pR=Vector((-3.60,16.60,0));pF=Vector((-4.25,21.8,0));pL=Vector((-3.15,22.6,0));pG=Vector((-3.15,28.4,0))
def locate(t):
 if t<4.8:return lerp(p0,pA,t/4.8)
 if t<12:return pA.copy()
 if t<13.2:return lerp(pA,pC,(t-12)/1.2)
 if t<14.4:return pC.copy()+Vector((-.10*ease((t-13.2)/.25),0,0))
 if t<16.2:return lerp(pC+Vector((-.10,0,0)),pB,(t-14.4)/1.8)
 if t<19:return pB.copy()
 if t<21.05:return lerp(pB,pR,(t-19)/2.05)
 if t<22:return pR.copy()+Vector((0,.10*ease((t-21.5)/.20),0))
 if t<27.8:return pR.copy()
 if t<30.7:return lerp(pR,pF,(t-27.8)/2.9)
 if t<34:return pF.copy()
 if t<36:return lerp(pF,pL,(t-34)/2)
 if t<39:return pL.copy()
 if t<41:return lerp(pL,pG,(t-39)/2)
 return pG.copy()
def pos_motion(t):
 if t<4.8:return (pA-p0).length*ease(t/4.8)
 if t<12:return (pA-p0).length
 if t<13.2:return (pA-p0).length+(pC-pA).length*ease((t-12)/1.2)
 if t<14.4:return (pA-p0).length+(pC-pA).length
 if t<16.2:return (pA-p0).length+(pC-pA).length+(pB-pC).length*ease((t-14.4)/1.8)
 if t<19:return (pA-p0).length+(pB-pA).length
 if t<22:return (pA-p0).length+(pB-pA).length+(pR-pB).length*ease((t-19)/2.05)
 if t<27.8:return (pA-p0).length+(pB-pA).length+(pR-pB).length
 base=(pA-p0).length+(pB-pA).length+(pR-pB).length+(pF-pR).length*ease((t-27.8)/2.9)
 return base+(pL-pF).length*ease((t-34)/2)+(pG-pL).length*ease((t-39)/2)
# Scene uses genuinely native 1080p frames; source motion sample intervals variable, UI later at 24fps.
scene.render.engine='CYCLES';scene.cycles.samples=4;scene.cycles.use_denoising=False;scene.cycles.sample_clamp_direct=4.0;scene.cycles.sample_clamp_indirect=1.5;scene.cycles.max_bounces=3;scene.cycles.diffuse_bounces=1;scene.cycles.glossy_bounces=1
scene.render.resolution_x=1080;scene.render.resolution_y=1920;scene.render.resolution_percentage=100
scene.render.threads_mode='FIXED';scene.render.threads=8;scene.render.use_persistent_data=True
scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGB';scene.render.image_settings.compression=0
# Exact 40s timeline, index is timestamp in 24fps units; sample more when moving.
ranges=[(0,116,7),(116,192,12),(192,288,16),(288,347,4),(347,389,6),(389,456,10),(456,528,5),(528,667,20),(667,737,8),(737,816,25),(816,864,8),(864,936,22),(936,984,8),(984,1080,48)]
frames=sorted(set(i for a,b,s in ranges for i in range(a,b,s)))
# Ensure camera/transaction state boundaries captured.
frames=sorted(set(frames+[0,116,142,188,192,240,287,288,312,317,320,324,337,346,389,420,451,456,505,511,515,520,528,590,642,667,737,768,816,864,900,935,936,984,1079]))
test=os.environ.get('TEST')=='1'
if test:frames=[48,320,515,900];scene.cycles.samples=8
if os.environ.get('EXTRA_FRAMES'):frames=[int(i) for i in os.environ['EXTRA_FRAMES'].split(',')]
if os.environ.get('START'):
 frames=[i for i in frames if i>=int(os.environ['START'])]
for i in frames:
 if not test and not os.environ.get('EXTRA_FRAMES') and (root/'frames'/f'{i:04d}.png').exists() and (root/'frames'/f'{i:04d}.png').stat().st_size > 1000000:continue
 t=i/24.;bus.location=locate(t)
 # Two distinct low-speed contacts; damage persists. No injury, no reward.
 side_damage=t>=13.2;rear_damage=t>=21.45
 for o in bus.children:
  if o.type=='MESH' and o.data.shape_keys and 'Collision damage' in o.data.shape_keys.key_blocks:
   o.data.shape_keys.key_blocks['Collision damage'].value=float(side_damage if o.get('damage_zone')=='side' else rear_damage)
  if o.name.startswith('DamageSide_'):o.hide_render=not side_damage
  if o.name.startswith('DamageRear_'):o.hide_render=not rear_damage
 qhit=(math.exp(-abs(t-13.23)*11)*.028 + math.exp(-abs(t-21.46)*10)*.035)
 bus.rotation_euler.z=qhit*math.sin(t*36)
 # Compressed in-game evening transition. Lighting remains physical in the 3D render.
 night=ease((t-20)/13)
 worldn=scene.world.node_tree.nodes;cr=worldn['Evening Horizon'].color_ramp
 for e,day,dark in zip(cr.elements,[(1,.35,.16,1),(.56,.28,.27,1),(.055,.09,.22,1)],[(.035,.055,.12,1),(.022,.032,.082,1),(.006,.012,.040,1)]):
  e.color=tuple(day[k]*(1-night)+dark[k]*night for k in range(4))
 worldn['Evening Ambient'].inputs[1].default_value=.52-.08*night
 bpy.data.objects['Warm Bogor morning'].data.energy=1.75*(1-night)+.04
 bpy.data.objects['Soft sky bounce'].data.energy=1350*(1-night)+750*night
 for o in bpy.data.objects:
  if o.type=='LIGHT' and o.name.startswith('Evening street light'):o.data.energy=125+350*night
  if o.type=='LIGHT' and o.name.startswith('Vehicle head beam'):o.data.energy=50+140*night
 # wheel rotations and small wheel turns aligned to local steering.
 dist=pos_motion(t)
 nd=bpy.data.objects.get("Analog speed needle")
 if nd:nd.rotation_euler.y=-min(1,abs(pos_motion(t+.02)-dist)/.02/7)*math.radians(70)
 for w in wheels:w.rotation_euler.x=-dist/.35
 steer.rotation_euler=steer0;steer.rotation_euler.z=.10*math.sin(t*2)*float(t<4.8 or 12<t<16.2 or 19<t<22 or 27.8<t<30.7)
 # Route/boarding: 9 onboard at start, full at t8, two alight and pay at ~18.5.
 count=9 if t<8 else 10 if t<16.85 else 9 if t<17.6 else 8
 for j,p in enumerate(passengers):vis(p,j<count)
 openA=ease((t-4.8)/.55)*(1-ease((t-11.3)/.55))
 openB=ease((t-16.2)/.45)*(1-ease((t-18.6)/.40))
 door.location=door0+Vector((0,-.90*max(openA,openB),0))
 # Waiting rider walks from curb to actual side door then seated prefab becomes visible.
 vis(board,5.3<=t<8 or t<5.3)
 vis(queue,t<12)
 q=ease((t-5.45)/2.35)
 board.location=Vector((-6.4,-5.9,0)).lerp(Vector((-4.42,-5.38,.59)),q)
 board.rotation_euler.z=-math.pi/2
 board.scale.z=1-.27*ease((q-.35)/.65)
 actor_walk(board,t,5.45<t<7.85)
 # Alighting people emerge through actual left door, step to pavement.
 vis(exit1,16.85<=t<23);vis(exit2,17.6<=t<23)
 exit1.location=Vector((-4.47,9.18,.57)).lerp(Vector((-6.44,9.55,0)),ease((t-16.85)/1.25))
 exit2.location=Vector((-4.47,9.18,.57)).lerp(Vector((-6.48,8.25,0)),ease((t-17.6)/1.15))
 exit1.scale.z=.73+.27*ease((t-16.85)/1.25);exit2.scale.z=.73+.27*ease((t-17.6)/1.15)
 actor_walk(exit1,t,16.85<t<18.1);actor_walk(exit2,t,17.6<t<18.75)
 gesture(passengers[2],t,8.1,10.6,True)
 vis(officer,t>=21.9 and t<29.0)
 officer.location=Vector((-6.36,17.8,0)).lerp(Vector((-5.67,17.16,0)),ease((t-22.2)/2.0))
 officer.rotation_euler.z=-math.pi/2
 actor_walk(officer,t,22.2<t<24.2);gesture(officer,t,24.2,27.1)
 # Traffic: trailing user stops behind player without touching. Opposite movement and lead car yield.
 trailing.location=bus.location+Vector((.15,-4.55 if t<12 else -10.0,0))
 if 19<=t<27.8:
  gap=7.2-3.2*ease((t-19.35)/2.1)+.75*ease((t-21.8)/.5)
  trailing.location=bus.location+Vector((.10,-gap,0))
 sigL=(t<4.8 or 14.55<=t<16.2 or 28.2<=t<30.7)
 sigR=(34<=t<36)
 blink=int(t*3)%2==0
 for o in bus.children:
  if o.name.startswith(("RearTurn_","SideTurn_")):
   o.material_slots[0].link="OBJECT";o.material_slots[0].material=bpy.data.materials["Indicator amber ON" if blink and (sigL if "left" in o.name else sigR) else "Indicator amber OFF"]
 for o in bpy.data.objects:
  if o.name.startswith("ComplianceSignal_red"):o.material_slots[0].link="OBJECT";o.material_slots[0].material=bpy.data.materials["Traffic red ACTIVE" if t<39 else "Signal lens inactive"]
  elif o.name.startswith("ComplianceSignal_green"):o.material_slots[0].link="OBJECT";o.material_slots[0].material=bpy.data.materials["Traffic green ACTIVE" if t>=39 else "Signal lens inactive"]
 trailing.rotation_euler.z=0
 traffic.location=traffic0+Vector((0,-1.15*(t%20),0))
 lead.location=lead0+Vector((0,.25*t,0))
 if 11.8<=t<16.2:
  lead.location=Vector((-1.12+.40*ease((t-13.25)/.35),bus.location.y+.9+2*ease((t-14.4)/1.8),0));lead.rotation_euler.z=0
 # Camera modes: first-person default; 3P boarding and rear pressure; cabin glance; drop-off exterior;
 # officer glance from driver eye; inspect refuel exterior. No implication of actual running emulator.
 rear_follow=(12<=t<16.2 or 19<=t<22 or 27.8<=t<30.7 or 34<=t<45)
 is_exterior=(rear_follow or 4.8<=t<8.25 or 10.2<=t<12 or 16.2<=t<19 or 22<=t<27.8 or 30.7<=t<34)
 for o in roof:o.hide_render=not (is_exterior or 8.25<=t<10.2)
 for o in head:o.hide_render=not is_exterior
 if is_exterior:
    if 12<=t<14.4:
       cam.location=bus.location+Vector((3.55,-5.5,3.25));look=bus.location+Vector((.8,.45,1.20));cam.data.lens=17.5
    elif 19<=t<22:
       cam.location=bus.location+Vector((3.25,-7.2,3.5));look=bus.location+Vector((0,-1.6,1.15));cam.data.lens=17.5
    elif rear_follow:
       cam.location=bus.location+Vector((.24,-6.4,3.8));look=bus.location+Vector((.12,3.4,1.15));cam.data.lens=19.0
    elif 10.2<=t<12:
       # rear-facing exterior shows trailing car and queue.
       cam.location=bus.location+Vector((3.25,-5.1,2.8));look=bus.location+Vector((0,-.7,1.1));cam.data.lens=19
    elif 22<=t<27.8:
       cam.location=bus.location+Vector((-4.15,2.15,2.7));look=bus.location+Vector((-.7,.1,1.15));cam.data.lens=17.5
    elif 30.7<=t<34:
       cam.location=bus.location+Vector((-4.1,-3.3,2.9));look=bus.location+Vector((-.85,.85,1.28));cam.data.lens=17.0
    else:
       cam.location=bus.location+Vector((-2.8,3.8,2.8));look=bus.location+Vector((-.35,.15,1.25));cam.data.lens=17.0
 else:
    cam.location=bus.location+Vector((.43,.32,1.72+.012*math.sin(t*9)))
    look=bus.location+Vector((.18,7.0,1.08));cam.data.lens=14.8
    if 8.25<=t<10.2:
       # Driver glance into passenger cabin from right-side eye, actual bench visible.
       cam.location=bus.location+Vector((0,.72,1.69));look=bus.location+Vector((0,-1.60,1.48));cam.data.lens=12.5
    elif 22<=t<27.8:
       beta=ease((t-22.1)/.65)*(1-ease((t-27.0)/.75))
       look=look.lerp(officer.location+Vector((0,0,1.48)),beta)
    elif t>=34:
       # parked at end-of-shift, stable forward POV.
       look=bus.location+Vector((.18,7,1.08))
 cam.data.sensor_fit='VERTICAL';cam.data.sensor_height=24;cam.data.clip_start=.025
 cam.location+=Vector((qhit*math.sin(t*125),0,qhit*math.cos(t*110)))
 cam.rotation_euler=(look-cam.location).to_track_quat('-Z','Y').to_euler()
 scene.render.filepath=str(root/('tests' if test else 'frames')/f'{i:04d}.png')
 bpy.ops.render.render(write_still=True)
 print('ANGKOT_FRAME',i,'time',t,flush=True)
print('ANGKOT_RENDER_COMPLETE',len(frames),flush=True)
