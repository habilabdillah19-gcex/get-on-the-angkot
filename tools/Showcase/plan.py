"""The 120 second reel of v0.10.0 on route 07, cut by cut. film.py films the takes in the game, reel.py puts them on the phone.

A take is one stretch of play. t: second of the trip at its first picture (Director.cs, level 5; Scout.cs lists what happens
when), seed: which trip, 11 when nothing is said. does: what the hands do, by picture number. Every cut shows pictures of one
take: at: second within the take, sec: how long, code: file and text that the editor on the right shows."""
FPS = 24


def swipe(n, x0, x1, y, pictures):
    return ['%d down %g %g' % (n, x0, y)] + ['%d move %g %g' % (n + i, x0 + (x1 - x0) * i / pictures, y) for i in range(1, pictures + 1)] + ['%d up %g %g' % (n + pictures + 1, x1, y)]


def tap(n, x, y): return ['%d down %g %g' % (n, x, y), '%d up %g %g' % (n + 3, x, y)]


def mark(word): return 42.5 + 45.2 * word, 475      # the marks under the words of the garage
# the words of the garage
MESIN, TRAYEK, KARIER = 1, 4, 6

TAKES = {
    # the garage on route 03: the angkot turns, the workshop, then over to route 07
    'garage': dict(reel='garage', route='03', does=swipe(20, 130, 200, 250, 24) + tap(62, *mark(MESIN)) + tap(106, *mark(TRAYEK)) + tap(140, 81, 501) + tap(176, 90, 573)),
    # after the move: the map, the career with the levels, the settings over the dashboard
    'garage07': dict(reel='garage', does=tap(2, *mark(TRAYEK)) + tap(56, 90, 585) + tap(122, 180, 690) + tap(134, *mark(KARIER)) + tap(196, 322, 38)),
    'depart': dict(reel='garage', does=tap(2, 180, 690)),
    'start': dict(t=0.3),
    'board': dict(t=86.8),
    'ngetem_call': dict(t=195.2),
    'ngetem_horn': dict(t=213.2),
    'ngetem_anger': dict(t=231.4),
    'pull': dict(t=251.4, does=['20 mirror']),
    'scrape': dict(seed=26, t=496.6),
    'fast': dict(t=542.8),
    'kiri': dict(seed=3, roadside=True, t=607.4),
    'rain': dict(seed=3, t=723.4),
    'look': dict(t=661.0, does=['10 look 50', '66 look 0', '80 horn']),
    'rear': dict(t=1041.0, does=['8 camera']),
    'satpol': dict(t=1288.4),
    'side': dict(t=1392.6, wide=True),
    'cross': dict(t=1409.0),
    'fuel': dict(t=1781.0, rear=True),
    'against': dict(t=1946.4),
    'end': dict(seed=25, t=2039.6, does=tap(462, 180, 690)),
}
CUTS = [
    ('garage', 0.3, 7.1, ('Game/Garage.cs', 'public void Refresh')),
    ('garage07', 1.2, 4.0, ('Game/MapPicture.cs', 'public void Route')),
    ('garage07', 5.8, 2.4, ('Simulation/Core/Level.cs', 'class Level')),
    ('garage07', 8.2, 2.6, ('Game/Menu.cs', 'void Choice')),
    ('depart', 0.6, 2.3, ('Game/RitScene.cs', 'static readonly Cut[] Leaving')),
    ('depart', 4.1, 1.8, ('Game/RitScene.cs', 'static readonly Cut[] Leaving')),
    ('start', 0.0, 4.0, ('Simulation/UI/TouchRouter.cs', 'public DriverInput Input')),
    ('board', 0.2, 3.6, ('Simulation/NPC/Passengers.cs', 'public')),
    ('ngetem_call', 0.4, 4.0, ('Simulation/Core/ShiftTrip.cs', 'public bool CallOut')),
    ('ngetem_horn', 0.4, 3.0, ('Simulation/Core/ShiftTrip.cs', 'void StandBy')),
    ('ngetem_anger', 0.2, 4.4, ('Simulation/Core/ShiftTrip.cs', 'float WaitingMood')),
    ('pull', 0.4, 4.2, ('Game/CameraRig.cs', 'public void Refresh')),
    ('scrape', 0.6, 7.4, ('Simulation/Core/ShiftEncounter.cs', 'bool Scraped')),
    ('fast', 0.6, 6.4, ('Simulation/Core/ShiftEncounter.cs', 'void Complain')),
    ('kiri', 0.0, 3.0, ('Simulation/NPC/Passengers.cs', 'public Passenger Caller')),
    ('kiri', 7.2, 4.4, ('Simulation/NPC/Passengers.cs', 'public Passenger Caller')),
    ('look', 0.2, 5.4, ('Simulation/Vehicle/HeadTurn.cs', 'public')),
    ('rain', 0.4, 5.15, ('Simulation/Core/ShiftTrip.cs', 'void FollowRain')),
    ('rear', 0.0, 4.6, ('Simulation/NPC/Traffic.cs', 'void Filter(')),
    ('satpol', 1.2, 4.6, ('Simulation/NPC/Patrol.cs', 'public void Step')),
    ('side', 0.6, 4.4, ('Simulation/UI/PhonePose.cs', 'class PhonePose')),
    ('cross', 0.4, 3.8, ('Simulation/NPC/Pedestrians.cs', 'public')),
    ('fuel', 1.6, 4.4, ('Simulation/Economy/FuelTank.cs', 'public')),
    ('against', 0.4, 7.4, ('Simulation/Core/Shift.cs', 'void WatchOtherSide')),
    ('end', 0.6, 1.6, ('Simulation/UI/HudState.cs', 'public static List<DriverAction> Actions')),
    ('end', 3.7, 2.6, ('Game/RitScene.cs', 'static readonly Cut[] Arriving')),
    ('end', 10.8, 11.4, ('Game/AwardPage.cs', 'void DrawAward')),
]


def span(cut):
    """First picture of the cut in its take, and how many."""
    return round(cut[1] * FPS), round(cut[2] * FPS)


TOTAL = sum(span(c)[1] for c in CUTS)
