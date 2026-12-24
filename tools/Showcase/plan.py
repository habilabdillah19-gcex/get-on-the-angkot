"""The 45 second film, shot by shot. Used by blender/showcase.py (pictures) and film.py (display and edit).

run: which recorded trip. t: seconds of that trip shown in the shot. eye, at: camera at the start and
the end of the shot, in map metres (x, z, height)."""
FPS = 24
SHOTS = [
    dict(id='dusk', run='trip', sec=4.25, t=(1.0, 6.6), view='pov'),
    dict(id='halte', run='trip', sec=4.25, light=.85, t=(10.6, 16.8), view='free', eye=((-5.0, -17.6, 1.95), (-4.95, -19.0, 1.8)), at=((-5.15, -26.0, 1.2), (-5.15, -26.0, 1.15)), fov=46),
    dict(id='lane', run='trip', sec=3.0, t=(18.6, 21.6), view='rear'),
    dict(id='crash', run='trip', sec=3.5, t=(21.0, 25.2), view='free', eye=((1.4, -4.0, 2.2), (0.6, -5.0, 1.9)), at=((-3.0, -10.4, 0.9), (-2.9, -10.2, 0.9)), fov=56),
    dict(id='shop', run='trip', sec=2.5, t=(29.4, 33.0), view='free', eye=((2.2, 5.2, 1.9), (1.9, 7.4, 1.8)), at=((-5.0, 8.0, 1.6), (-5.0, 7.8, 1.55)), fov=66),
    dict(id='board', run='trip', sec=3.25, t=(48.8, 53.6), view='free', eye=((1.8, 28.0, 5.4), (1.0, 29.6, 4.4)), at=((-4.8, 41.0, 1.0), (-4.8, 41.0, 1.0)), fov=52),
    dict(id='map', run='trip', sec=2.5, t=(56.0, 56.0), view='pov', page='map'),
    dict(id='fuel', run='trip', sec=3.5, t=(66.2, 77.9), view='free', light=.1, eye=((-6.0, 112.6, 2.2), (-6.8, 111.6, 2.0)), at=((-10.9, 104.0, 1.2), (-10.9, 104.0, 1.2)), fov=56),
    dict(id='rain', run='rain', sec=3.0, t=(47.6, 51.4), view='pov', rain=True),
    dict(id='jam', run='trip', sec=2.5, t=(93.6, 98.8), view='free', light=.15, eye=((1.9, 150.6, 4.6), (1.5, 149.2, 4.2)), at=((-2.4, 134.0, 1.3), (-2.4, 134.0, 1.3)), fov=58),
    dict(id='cross', run='trip', sec=3.5, t=(99.6, 104.4), view='pov'),
    dict(id='end', run='trip', sec=3.5, t=(129.6, 135.4), view='rear'),
    dict(id='result', run='trip', sec=2.25, t=(147.0, 147.0), view='rear', page='result'),
    dict(id='day', run='trip', sec=1.5, t=(147.0, 147.0), view='rear', page='shop'),
    dict(id='title', run='trip', sec=2.0, t=(147.0, 147.0), view='rear', page='title'),
]


def frames(shot):
    """How many pictures the shot needs; pages lie over one frozen picture, as in the game."""
    return 1 if shot.get('page') else round(shot['sec'] * FPS)


def moment(shot, i):
    a, b = shot['t']
    return a + (b - a) * i / (shot['sec'] * FPS)


assert sum(round(s['sec'] * FPS) for s in SHOTS) == 45 * FPS
