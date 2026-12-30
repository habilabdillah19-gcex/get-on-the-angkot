"""Writes route_map_07.json, the map of route 07 from Terminal Merdeka to Ciparigi.

Every street, junction, zebra crossing, traffic light, bridge and building lies at its true distance, as measured in
OpenStreetMap data by extract_route.py (route_07.json). The road is drawn straight and equally wide; lane positions,
some stops, the workshop and the no-waiting zone are made for the game. The flyover of Jl. RE. Martadinata is drawn
level, with the ground beside it lower, so that the angkot still passes over the railway."""
from mapkit import *

OUT = ROOT / 'godot/data/route_map_07.json'
START, END, FIRST, LAST = 135, 8505, -160, 9060
THREE, TWO = [-3.5, 0, 3.5], [-4.15, -1.55]

SECTIONS = [
    ('perintis', 'Jl. Perintis Kemerdekaan', FIRST, 360, 'OneWay', THREE, [], .8),
    ('sumeru', 'Jl. DR. Sumeru', 360, 453, 'OneWay', THREE, [], .85),
    ('mawar', 'Jl. Mawar', 453, 649, 'OneWay', THREE, [], .8),
    ('merdeka', 'Jl. Merdeka', 649, 1365, 'TwoWay', [-2.45], [2.45], .9),
    ('martadinata', 'Jl. RE. Martadinata', 1365, 2827, 'OneWay', THREE, [], 1.0),
    ('pemuda', 'Jl. Pemuda', 2827, 4141, 'OneWay', THREE, [], 1.0),
    ('dadali', 'Jl. Dadali', 4141, 5193, 'OneWay', THREE, [], .95),
    ('ahmad_yani', 'Jl. Jend. Ahmad Yani', 5193, 5610, 'OneWay', THREE, [], .85),
    ('ks_tubun', 'Jl. K.S. Tubun', 5610, 6599, 'Dual', TWO, [1.55, 4.15], .95),
    ('kedung_halang', 'Jl. Raya Kedung Halang', 6599, LAST, 'TwoWay', [-2.45], [2.45], 1.0),
]
r = Route('07', SECTIONS, FIRST, LAST)
MD, TP, SJ, NJ, SI = 649, 1365, 2827, 5610, 6059             # Merdeka, Tentara Pelajar, Air Mancur, Warung Jambu, Sholeh Iskandar
SKIP = (649, 683, 1348, 1370, 2827, 2849, 5610, 5630, 6059, 6111, 6176, 8429)     # named below, or behind the houses that hide a side street
r.side_streets([
    dict(id='merdeka_selatan', s=MD, side='R', name='Jl. Merdeka', w=12), dict(id='tentara_pelajar', s=TP, side='L', name='Jl. Tentara Pelajar', w=10),
    dict(id='air_mancur', s=SJ, side='R', name='Jl. Jend. Sudirman', w=16), dict(id='pajajaran', s=NJ, side='R', name='Jl. Raya Pajajaran', w=16),
    dict(id='sholeh_iskandar', s=SI, side='L', name='Jl. Sholeh Iskandar', w=12), dict(id='sholeh_iskandar_r', s=SI, side='R', name='Jl. Sholeh Iskandar', w=12),
    dict(id='sholeh_iskandar_2', s=6111, side='L', name='', w=11), dict(id='sholeh_iskandar_2r', s=6111, side='R', name='', w=11),
    dict(id='raya_bogor', s=6599, side='R', name='Jl. Raya Bogor', w=11), dict(id='raya_pemda', s=9040, side='R', name='Jl. Raya Pemda', w=9)],
    lambda q: q['s'] in SKIP)

# ------------------------------------------------------------ stops
SPBU = 7670                                                  # the forecourt of SPBU 34-16715, on the left as in the data
F0, F1 = SPBU - 14, SPBU + 14
HALTE = [                                                    # GOR, DPRD, DADALI, JAMBU_DUA and KS_TUBUN are bus stops in the data
    ('MAWAR', 'Pasar Mawar', 525), ('KOREM', 'Jl. Merdeka, Korem', 860), ('KAMPUS', 'Kampus BSI, Merdeka', 1225), ('CIWARINGIN', 'Kelurahan Ciwaringin', 1520),
    ('AIR_MANCUR', 'Air Mancur', 2775), ('GOR', 'GOR Pajajaran', 3227), ('DPRD', 'DPRD Kota Bogor', 3705), ('DADALI', 'SMPN 5, Jl. Dadali', 4330), ('CIUNG', 'Jl. Ciung, Dadali', 4720),
    ('JAMBU_DUA', 'Plaza Jambu Dua', 5440), ('KS_TUBUN', 'Warung Jambu, KS Tubun', 5672), ('GRAHA_INDAH', 'Graha Indah, KS Tubun', 6400), ('KEDUNG_HALANG', 'Kedung Halang', 6815),
    ('KELURAHAN', 'Kelurahan Kedung Halang', 7470), ('PESANTREN', 'Jl. Pesantren', 8050)]
ZEBRA = [3896, 4024, 4207, 4312, 5283, 6575]                 # zebra crossings over the whole road in the data
FREE = [225, 1262, 2740, 3260, 5415, 6120, 6875, 7500, 8455]
SIGNALS = [('merdeka', TP, 'L'), ('sholeh_iskandar', SI, 'L'), ('kedung_halang', 6599, None)]
taken = [(c - 3, c + 3) for c in ZEBRA + FREE] + [(z - 14, z + 9) for _, z, _ in SIGNALS] + [(F0 - 14, F1 + 16)]
r.set_stops([zone(i, n, 'Halte', r.place_at(z, 5.5, taken), 5.5) for i, n, z in HALTE] + [
    zone('LARANGAN', 'Simpang Warung Jambu, dilarang ngetem', 'Restricted', 5565, 12), zone('BENGKEL', 'Bengkel', 'Workshop', r.place_at(6970, 5.5, taken), 5.5),
    zone('SPBU', 'SPBU Kedung Halang', 'Fuel', SPBU, 4, -10.4, 1.6, -16, 1), zone('END', 'Ciparigi', 'End', END, 7)])
r.lights(SIGNALS, ZEBRA, FREE)

# ------------------------------------------------------------ lanes for the traffic
away = lambda z: AWAY + (NJ + 4.5 - z if z > SJ + 99 else MD + 4.5 - z)
out = lambda p, z: leave(p, z, 8, away(z))
west = lambda i: [q for q in r.lane(i, True) if q[1] > NJ + 20]
back = lambda i: [(x, z) for x, z in reversed(west(i))] + [(west(i)[0][0], NJ + 9)]
r.paths([
    ('north_left', 1, 'main', r.lane(0)), ('north_right', 1, 'main', r.lane(1)),
    ('north_3', 1, 'main', out([(3.5, FIRST), (3.5, MD - 9)], MD - 1.5)),
    ('north_4', 1, 'main', out(enter(SJ + 2, -8, [(3.5, SJ + 21), (3.5, NJ - 9)], AWAY + 4), NJ - 1.5)),
    ('back_left', -1, 'main', out(back(1), NJ + 4.5)), ('back_right', -1, 'main', out(back(0), NJ + 1.8)),
    ('side_merdeka', -1, 'cross:merdeka', out(from_left(TP) + [(2.45, MD + 9)], MD + 1.8)),
    ('side_sholeh', -1, 'cross:sholeh_iskandar', out(from_left(SI) + [(1.55, SI - 34), (1.55, NJ + 9)], NJ + 1.8)),
], lambda id, way, z: id in ('north_left', 'north_right') or id.startswith('back') and z > NJ)

# ------------------------------------------------------------ ground, walls, buildings
bridges = [(265, 277, 'cidepit'), (1814, 1830, 'martadinata'), (5385, 5399, 'jambu_dua')]
FLY = [(1868, 2325, 'layang_martadinata')]
hide, bends = [], []
for name, z in (('merdeka', MD), ('warung_jambu', NJ)):
    hide += [rect('hide_' + name, 10, z + 14, AWAY - 6, z + 110), rect('end_' + name, AWAY + 18, z - 16, AWAY + 28, z + 92)]
    bends.append(rect('bend_' + name, AWAY - 6, z - 6, AWAY + 17, z + 92))
hide += [rect('hide_air_mancur', 10, SJ - 78, AWAY - 6, SJ - 12), rect('end_air_mancur', AWAY + 18, SJ - 78, AWAY + 28, SJ + 20)]
bends.append(rect('bend_air_mancur', AWAY - 6, SJ - 78, AWAY + 17, SJ + 8))
for name, z in (('tentara_pelajar', TP), ('sholeh', SI)):
    hide += [rect('hide_' + name, -AWAY + 5, z - 72, -10, z - 8), rect('end_' + name, -AWAY - 16, z - 44, -AWAY - 6, z + 10)]
    bends.append(rect('bend_' + name, -AWAY - 5, z - 44, -AWAY + 9, z))
houses = r.front_row(bridges, dict(L=[(F0 - 1, F1 + 1), (END - 20, END + 24)], R=[(START - 5, START + 60), (SJ + 8, SJ + 30)]), hide)      # the terminals and the fountain have their own scenery
RAIL = 2065                                                  # the line Jakarta - Bogor passes under the flyover
houses = [h for h in houses if h['maxZ'] < RAIL - 10 or h['minZ'] > RAIL + 10]
for h in houses:                                             # beside the flyover the houses stand on the lower ground, at some distance
    if h['maxZ'] > FLY[0][0] and h['minZ'] < FLY[0][1]:
        s, d = (-1 if h['maxX'] < 0 else 1), max(0, 12.5 - min(abs(h['minX']), abs(h['maxX'])))
        h['minX'], h['maxX'] = round(h['minX'] + s * d, 2), round(h['maxX'] + s * d, 2)

marks = [('terminal_merdeka', 'Terminal Merdeka', 34, 160), ('al_fadhl', 'Masjid Al Fadhl', 34, 285), ('korem', 'Korem 061', 34, 870), ('kampus', 'Kampus BSI', 34, 1300), ('as_sofia', 'Masjid As Sofia', -34, 1406),
         ('layang', 'Jalan Layang Martadinata', 34, 2065), ('air_mancur', 'Air Mancur', 34, SJ), ('gor', 'GOR Pajajaran', 34, 3300), ('pabrik_ban', 'Pabrik ban', -34, 3364), ('dprd', 'DPRD Kota Bogor', -34, 3735), ('smpn5', 'SMPN 5', 34, 4330),
         ('jambu_dua', 'Plaza Jambu Dua', 34, 5455), ('warung_jambu', 'Warung Jambu', -34, NJ), ('tol', 'Tol Lingkar Luar Bogor', 34, 6085), ('simpang_kh', 'Simpang Kedung Halang', 34, 6599), ('at_taqwa', 'Masjid At-Taqwa', -34, 6764),
         ('kel_kh', 'Kelurahan Kedung Halang', 34, 7500), ('villa', 'Villa Bogor Indah', 34, 8413), ('ciparigi', 'Ciparigi', -34, END)]
r.write(OUT, OUT.with_name('props_07.json'), bridges, (F0, F1), bends, marks, [dict(minZ=s['z'] - 70, maxZ=s['z'] + 70, limit=30) for s in r.stops if s['id'] in ('DADALI', 'KEDUNG_HALANG')], houses, FLY,
        version='0.10.0', routeId='07', name='Merdeka - Ciparigi', direction='Merdeka ke Ciparigi', start='Terminal Merdeka', finish='Ciparigi', call='Ciparigi', legs=['GOR', 'KS_TUBUN', 'END'], busy=['JAMBU_DUA'],
        models=['Route_Ground_07', 'Route_Places_07'],
        provenance='Trayek 07 dari Terminal Merdeka ke Ciparigi. Nama jalan, jarak, simpang, zebra cross, lampu lalu lintas, jembatan dan gedung mengikuti data OpenStreetMap (ODbL), 1 meter di game = 1 meter di lapangan. Jalan digambar lurus; tikungan aslinya ada di peta. Jalan layang digambar datar. Lebar lajur, sebagian halte, bengkel dan zona larangan disusun untuk permainan.',
        overpass=rect('tol', -80, 6066, 80, 6084), footbridgeZ=6511, walls=r.road_edges((F0, F1), SPBU, openings=[(SI - 14, 6121)]), startZ=START, endZ=END)
