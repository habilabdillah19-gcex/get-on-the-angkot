"""The 45 second reel, cut by cut. Used by blender/showcase.py (pictures) and reel.py (phone, display, window).

run: which recorded trip. t: second of that trip at the start of the cut; time then runs as in the game, or
stands still under a page. code: file and text that the editor on the right shows."""
FPS = 24
SHOTS = [
    dict(id='welcome', run='trip', t=0.1, sec=2.25, page='welcome', code=('Game/Pages.cs', 'public void Welcome')),
    dict(id='drive', run='trip', t=0.1, sec=6.25, code=('Simulation/UI/TouchRouter.cs', 'public DriverInput Input')),
    dict(id='halte', run='trip', t=10.1, sec=3.75, code=('Simulation/Core/Shift.cs', 'public bool ToggleDoor')),
    dict(id='crash', run='trip', t=17.6, sec=6.5, code=('Simulation/NPC/Traffic.cs', 'void Overtake')),
    dict(id='shop', run='trip', t=31.9, sec=2.0, code=('Simulation/Core/Shift.cs', 'public bool RepairAtWorkshop')),
    dict(id='map', run='trip', t=33.85, sec=1.75, page='map', code=('Game/Pages.cs', 'public void Map')),
    dict(id='fuel', run='trip', t=68.6, sec=1.25, code=('Simulation/Economy/FuelTank.cs', 'public')),
    dict(id='pump', run='trip', t=69.8, sec=1.5, page='pump', code=('Game/Pages.cs', 'public void Fuel')),
    dict(id='paid', run='trip', t=78.6, sec=1.5, code=('Simulation/Economy/FuelTank.cs', 'public')),
    dict(id='jam', run='trip', t=102.9, sec=6.0, code=('Simulation/NPC/Traffic.cs', 'void Filter(')),
    dict(id='green', run='trip', t=113.4, sec=3.0, code=('Simulation/Core/Shift.cs', 'public bool SideClear')),
    dict(id='end', run='trip', t=134.5, sec=2.5, code=('Simulation/UI/HudState.cs', 'public static List<DriverAction> Actions')),
    dict(id='result', run='trip', t=150.3, sec=1.75, page='result', code=('Game/Pages.cs', 'public bool ForPhase')),
    dict(id='day', run='trip', t=150.3, sec=1.5, page='day', code=('Game/Pages.cs', 'void Result(')),
    dict(id='rain', run='rain', t=49.4, sec=3.5, rain=True, code=('Game/Atmosphere.cs', 'void')),
]


def frames(shot):
    """How many pictures the cut needs; pages lie over one frozen picture, as in the game."""
    return 1 if shot.get('page') else round(shot['sec'] * FPS)


def moment(shot, i):
    return shot['t'] + (0 if shot.get('page') else i / FPS)


assert sum(round(s['sec'] * FPS) for s in SHOTS) == 45 * FPS, sum(s['sec'] for s in SHOTS)
