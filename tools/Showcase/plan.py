"""The 60 second reel, cut by cut. Used by blender/showcase.py (pictures) and reel.py (phone, display, window).

run: which recorded trip. t: second of that trip at the start of the cut; time then runs as in the game, or
stands still under a page.

The cuts below belong to the trip of v0.3.0 (Story.cs, one segment, 420 s). On the full route of v0.4.0 the times and
places differ: record a trip, choose new cuts here. blender/showcase.py run@second renders one picture meanwhile.
 code: file and text that the editor on the right shows."""
FPS = 24
SHOTS = [
    dict(id='welcome', run='trip', t=0.1, sec=1.75, page='welcome', code=('Game/Pages.cs', 'public void Welcome')),
    dict(id='start', run='trip', t=0.4, sec=4.0, code=('Simulation/UI/TouchRouter.cs', 'public DriverInput Input')),
    dict(id='halte', run='trip', t=11.2, sec=3.0, code=('Simulation/Core/Shift.cs', 'public bool ToggleDoor')),
    dict(id='jpo', run='trip', t=21.25, sec=5.5, code=('Simulation/Routes/RouteMap.cs', 'class Landmark')),
    dict(id='satpol', run='trip', t=33.0, sec=6.5, code=('Simulation/NPC/Patrol.cs', 'public void Step')),
    dict(id='map', run='trip', t=47.5, sec=1.5, page='map', code=('Game/Pages.cs', 'public void Map')),
    dict(id='pass', run='trip', t=75.6, sec=9.0, code=('Simulation/Core/Shift.cs', 'void WatchOtherSide')),
    dict(id='scold', run='late', t=89.0, sec=4.0, code=('Simulation/NPC/Traffic.cs', 'void Scold(')),
    dict(id='spbu', run='trip', t=92.0, sec=5.0, code=('Simulation/Economy/FuelTank.cs', 'public')),
    dict(id='pump', run='trip', t=98.3, sec=1.5, page='pump', code=('Game/Pages.cs', 'public void Fuel')),
    dict(id='crash', run='trip', t=113.7, sec=3.5, code=('Simulation/Vehicle/VehicleDamage.cs', 'public')),
    dict(id='jam', run='trip', t=135.0, sec=4.0, code=('Simulation/NPC/Traffic.cs', 'void Filter(')),
    dict(id='turn', run='trip', t=155.0, sec=4.75, code=('Game/AngkotView.cs', 'void LateUpdate')),
    dict(id='end', run='trip', t=173.0, sec=1.5, code=('Simulation/UI/HudState.cs', 'public static List<DriverAction> Actions')),
    dict(id='result', run='trip', t=190.6, sec=1.5, page='result', code=('Game/Pages.cs', 'public bool ForPhase')),
    dict(id='day', run='trip', t=190.6, sec=1.0, page='day', code=('Game/Pages.cs', 'void Result(')),
    dict(id='rain', run='rain', t=24.0, sec=2.0, rain=True, code=('Game/Atmosphere.cs', 'void')),
]


def frames(shot):
    """How many pictures the cut needs; pages lie over one frozen picture, as in the game."""
    return 1 if shot.get('page') else round(shot['sec'] * FPS)


def moment(shot, i):
    return shot['t'] + (0 if shot.get('page') else i / FPS)


assert sum(round(s['sec'] * FPS) for s in SHOTS) == 60 * FPS, sum(s['sec'] for s in SHOTS)
