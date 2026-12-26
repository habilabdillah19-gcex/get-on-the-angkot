"""The 90 second reel of v0.8.1, cut by cut. film.py films the takes in the game, reel.py puts them on the phone.

A take is one stretch of play. t: second of the trip at its first picture (the trip of Director.cs, seed 3, level 5; Scout.cs
lists what happens when). does: what the hands do, by picture number. Every cut shows pictures of one take:
at: second within the take, sec: how long, code: file and text that the editor on the right shows."""
FPS = 24


def swipe(n, x0, x1, y, pictures):
    return ['%d down %g %g' % (n, x0, y)] + ['%d move %g %g' % (n + i, x0 + (x1 - x0) * i / pictures, y) for i in range(1, pictures + 1)] + ['%d up %g %g' % (n + pictures + 1, x1, y)]


def tap(n, x, y): return ['%d down %g %g' % (n, x, y), '%d up %g %g' % (n + 3, x, y)]


TAKES = {
    # the garage and, after the touch on the number plate, the scene in Terminal Baranangsiang
    'garage': dict(reel='garage', does=swipe(24, 150, 205, 250, 26) + tap(66, 150, 455) + tap(96, 90, 455) + tap(138, 180, 690)),
    'start': dict(t=0.3),
    'ngetem': dict(t=203.0),
    # the pictures between two cuts cost almost as much as the ones that are kept, so each moment starts by itself
    'ngetem_horn': dict(t=213.8),
    'ngetem_anger': dict(t=228.4),
    'ngetem_call': dict(t=239.5),
    'pull': dict(t=247.6, does=['36 mirror']),
    'istana': dict(t=580.5, does=['16 look 52', '92 look 0']),
    'cross': dict(t=591.0, does=['50 horn']),
    'rear': dict(t=603.0, does=['12 camera']),
    'satpol': dict(t=686.6),
    'rain': dict(t=788.6),
    'market': dict(t=1060.0),
    'scrape': dict(t=1291.4),
    'fuel': dict(rear=True, t=1459.0),
    'end': dict(t=2069.6, does=tap(462, 180, 690)),
}
CUTS = [
    ('garage', 0.25, 6.0, ('Game/Garage.cs', 'public void Refresh')),
    ('garage', 6.3, 2.3, ('Game/RitScene.cs', 'static readonly Cut[] Leaving')),
    ('garage', 9.8, 1.6, ('Game/RitScene.cs', 'static readonly Cut[] Leaving')),
    ('garage', 12.2, 2.2, ('Simulation/Core/Level.cs', 'class Level')),
    ('start', 0.0, 4.2, ('Simulation/UI/TouchRouter.cs', 'public DriverInput Input')),
    ('ngetem', 0.8, 3.2, ('Simulation/Core/ShiftTrip.cs', 'float NgetemFor')),
    ('ngetem_horn', 0.4, 3.2, ('Simulation/Core/ShiftTrip.cs', 'void StandBy')),
    ('ngetem_anger', 0.4, 3.8, ('Simulation/Core/ShiftTrip.cs', 'float WaitingMood')),
    ('ngetem_call', 0.4, 3.4, ('Simulation/Core/ShiftTrip.cs', 'public bool CallOut')),
    ('pull', 0.6, 4.8, ('Game/CameraRig.cs', 'public void Refresh')),
    ('istana', 0.0, 4.8, ('Simulation/Vehicle/HeadTurn.cs', 'public')),
    ('cross', 0.4, 4.4, ('Simulation/NPC/Pedestrians.cs', 'public')),
    ('rear', 0.0, 5.0, ('Simulation/NPC/Traffic.cs', 'void Filter(')),
    ('satpol', 1.2, 4.8, ('Simulation/NPC/Patrol.cs', 'public void Step')),
    ('rain', 0.8, 4.8, ('Simulation/Core/ShiftTrip.cs', 'void FollowRain')),
    ('market', 1.0, 3.4, ('Simulation/Routes/RouteMap.cs', 'class Section')),
    ('scrape', 0.8, 7.6, ('Simulation/Core/ShiftEncounter.cs', 'bool Scraped')),
    ('fuel', 0.4, 3.6, ('Simulation/Economy/FuelTank.cs', 'public')),
    ('end', 0.6, 1.4, ('Simulation/UI/HudState.cs', 'public static List<DriverAction> Actions')),
    ('end', 3.7, 2.6, ('Game/RitScene.cs', 'static readonly Cut[] Arriving')),
    ('end', 6.9, 2.2, ('Game/RitScene.cs', 'static readonly Cut[] Arriving')),
    ('end', 10.8, 10.7, ('Game/AwardPage.cs', 'void DrawAward')),
]


def span(cut):
    """First picture of the cut in its take, and how many."""
    return round(cut[1] * FPS), round(cut[2] * FPS)


TOTAL = sum(span(c)[1] for c in CUTS)
