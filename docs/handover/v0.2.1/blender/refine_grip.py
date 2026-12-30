import bpy,math
from mathutils import Vector
from pathlib import Path
root=Path(__file__).resolve().parents[1];scene=bpy.context.scene
src=(root/'blender/base_bogor_helpers.py').read_text()
for a,b in [('def mat(', 'asphalt=mat('),('cache={}','world=empty(')]:exec(src[src.index(a):src.index(b)])
bus=bpy.data.objects['ANGKOT_PlayerVehicle'];steer=bpy.data.objects['ANGKOT_SteeringWheel'];driver=bpy.data.objects['ANGKOT_Driver']
skin=bpy.data.materials['Passenger skin B'];cloth=bpy.data.materials['Passenger shirt 0']
# Grip sculpt from smaller separate wrist, palm and curled finger volumes; arm positions match wheel.
for o in list(driver.children):
 if o.name.startswith(('Driver upper arm','Driver forearm','Driver hand','UpperArm','Forearm','Hand')):bpy.data.objects.remove(o,do_unlink=True)
steer.location.z=1.12;steer.rotation_euler.x=math.radians(69)
bpy.context.view_layer.update()
for side in (-1,1):
 # wheel local grip at 9 / 3 o'clock; turn-in grip anchored to actual rim.
 x=side*.174
 palm=ball('Grip palm',(x,0,.013),(.069,.097,.047),skin,steer)
 for j in range(4):
  y=(j-1.5)*.018
  ball('Curled finger',(x-side*.020,y,.025),(.046,.024,.035),skin,steer)
  ball('Finger tip',(x-side*.036,y,.002),(.029,.023,.036),skin,steer)
 ball('Thumb',(x-side*.030,-.031,.035),(.045,.032,.031),skin,steer,(0,0,side*.3))
 # forearms build in vehicle coords from seated elbow to wrist; meet wheel at correct location.
 grip=steer.location+steer.rotation_euler.to_matrix()@Vector((side*.19,-.021,.012))
 elbow=Vector((.43+side*.17,.69,.99))
 shoulder=Vector((.43+side*.17,.48,1.30))
 rod('Driver sleeve',shoulder,elbow,.051,cloth,bus)
 rod('Driver forearm',elbow,grip,.038,skin,bus)
 ball('Wrist',grip,(.065,.075,.061),skin,bus)
# Mirror has reflective gray rather than brilliant white.
m=bpy.data.materials['Satin instrument trim'];m.node_tree.nodes.get('Principled BSDF').inputs['Metallic'].default_value=.12
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
bpy.ops.export_scene.fbx(filepath=str(root/'unity/Assets/Angkot3D/Models/AngkotBogorBlock.fbx'),use_selection=False,object_types={'MESH','EMPTY'},add_leaf_bones=False,bake_anim=False)
