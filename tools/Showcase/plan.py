"""The 45 second film, shot by shot. Used by blender/showcase.py (pictures) and film.py (display and edit).

run: which recorded trip. t: seconds of that trip shown in the shot. eye, at: camera at the start and
the end of the shot, in map metres (x, z, height)."""
FPS = 24
SHOTS = [
    dict(id='dusk', run='trip', sec=5.0, t=(1.0, 7.6), view='pov'),
    dict(id='halte', run='trip', sec=5.0, light=.7, t=(10.6, 17.6), view='free', eye=((-5.0, -17.6, 1.95), (-4.95, -19.0, 1.8)), at=((-5.15, -26.0, 1.2), (-5.15, -26.0, 1.15)), fov=46),
    dict(id='lane', run='trip', sec=3.0, t=(19.4, 22.55), view='rear'),
    dict(id='crash', run='trip', sec=3.5, t=(22.0, 26.0), view='free', eye=((1.4, -4.0, 2.2), (0.6, -5.0, 1.9)), at=((-3.0, -10.4, 0.9), (-2.9, -10.2, 0.9)), fov=56),
    dict(id='shop', run='trip', sec=2.5, t=(30.3, 33.6), view='free', eye=((2.2, 5.2, 1.9), (1.9, 7.4, 1.8)), at=((-5.0, 8.0, 1.6), (-5.0, 7.8, 1.55)), fov=66),
    dict(id='board', run='trip', sec=3.25, t=(48.6, 53.4), view='free', eye=((1.8, 28.0, 5.4), (1.0, 29.6, 4.4)), at=((-4.8, 41.0, 1.0), (-4.8, 41.0, 1.0)), fov=52),
    dict(id='map', run='trip', sec=3.0, t=(56.0, 56.0), view='pov', page='map'),
    dict(id='fuel', run='trip', sec=3.5, t=(66.4, 77.9), view='free', light=.1, eye=((-6.0, 112.6, 2.2), (-6.8, 111.6, 2.0)), at=((-10.9, 104.0, 1.2), (-10.9, 104.0, 1.2)), fov=56),
    dict(id='rain', run='rain', sec=3.0, t=(56.2, 59.6), view='pov', rain=True),
    dict(id='cross', run='trip', sec=3.5, t=(105.0, 109.6), view='pov'),
    dict(id='end', run='trip', sec=3.5, t=(129.6, 135.6), view='rear'),
    dict(id='result', run='trip', sec=2.5, t=(147.6, 147.6), view='rear', page='result'),
    dict(id='day', run='trip', sec=1.75, t=(147.6, 147.6), view='rear', page='shop'),
    dict(id='title', run='trip', sec=2.0, t=(147.6, 147.6), view='rear', page='title'),
]


def frames(shot):
    """How many pictures the shot needs; pages lie over one frozen picture, as in the game."""
    return 1 if shot.get('page') else round(shot['sec'] * FPS)


def moment(shot, i):
    a, b = shot['t']
    return a + (b - a) * i / (shot['sec'] * FPS)


assert sum(round(s['sec'] * FPS) for s in SHOTS) == 45 * FPS
