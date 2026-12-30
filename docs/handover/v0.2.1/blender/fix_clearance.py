import bpy
from pathlib import Path
bus=bpy.data.objects['ANGKOT_PlayerVehicle'];steer=bpy.data.objects['ANGKOT_SteeringWheel']
steer.location.y=.96
for o in bus.children:
 if o.name.startswith(('Instrument binnacle','Instrument recess','Dial rim','Dial black','Fine tick','Speed numeral','Analog speed','Analog fuel','Dial units','Odometer')):o.location.y+=.10
 if o.name.startswith('Driver forearm'):o.location.y-=.075
 if o.name.startswith('Wrist'):o.location.y-=.15
 # actual column should join wheel to underside of dash.
 if o.name.startswith('Wheel steering column'):o.location.y-=.07
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath)
root=Path(__file__).resolve().parents[1]
bpy.ops.export_scene.fbx(filepath=str(root/'unity/Assets/Angkot3D/Models/AngkotBogorBlock.fbx'),use_selection=False,object_types={'MESH','EMPTY'},add_leaf_bones=False,bake_anim=False)
