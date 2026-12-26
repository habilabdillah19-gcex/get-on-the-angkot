# ANGKOT — Bogor City Transit v0.2.1
Prototype design, source art, and scripted cinematic demo, Android portrait 9:16. Not an APK or a live Unity game. Coordinates, stops, capacity, prices, and timetable are simulation fixtures. New scene inspired by the Jalan Kapten Muslihat / Stasiun Bogor / Alun-alun district; no Tugu Kujang or Botani Square. Original geometry, not a survey or current geographic reconstruction.

## Contents
- blender/ANGKOT-Bogor-City-Transit.blend: complete Blender source with original vehicle, road, building, passenger models, doors, seat markers, and driver POV.
- unity/Assets/Angkot3D/Models/AngkotBogorBlock.fbx: export containing meshes and empties. Import into Unity, assign mobile URP materials and create prefab hierarchy. The Blender procedural material appearance does not transfer automatically.
- unity/Assets/Angkot3D/Scripts/AngkotState.cs: pure deterministic C# simulation starter; not a Unity scene or a tested build.
- data/scene_map.json + game_rules.json + fuel_stations.json: one local geometric map, example balancing values, and three SPBU references.
- docs/HANDOVER.md + docs/TRAYEK03_SENJA_COLLISION.md + CLAUDE_PROMPT.md: gameplay loop, UI, engineering plan and acceptance criteria.
- video3d/: scripted render, compositor and S26-style mockup wrapper. Video is cinematic scripted proof of concept, not actual gameplay or emulator.
- previews/: visual proof.

## Render locally
With Blender 4.3 and FFmpeg, from this directory:
```sh
mkdir -p video3d/frames
blender -b blender/ANGKOT-Bogor-City-Transit.blend -P video3d/render_demo.py
python video3d/finish_video.py
```
For CPU rendering, use the provided sparse native Full HD frame sequence, with composited HUD at 24 fps. On capable hardware increase Cycles samples, enable supported denoiser and render every frame for truly smooth motion. The source timeline is 45 s. 


Revision v0.2.1: Read docs/TRAYEK03_SENJA_COLLISION.md before implementing. Preserve the direct-text HUD (no background panels), real route identity 03, dusk/night lighting, physical collision events with damage zones, stop/inspection and repair state. A missing signal increases collision risk but does not guarantee a crash; the reverse is also true.
