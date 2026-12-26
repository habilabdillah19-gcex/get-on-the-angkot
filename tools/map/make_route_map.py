"""Writes route_map.json, the map of route 03 used by gameplay, the 3D scene, the minimap and the tests.

It holds the whole route of angkot 03 from Terminal Baranangsiang to Terminal Bubulak. Every street, junction, zebra
crossing, traffic light, bridge and building lies at its true distance, as measured in OpenStreetMap data by
extract_route.py (route_03.json). The real bends are kept in `shape`, for the map page. The road is equally wide
everywhere; lane positions, some stops, the workshop and the no-waiting zone are made for the game."""
import json
from mapkit import *

OUT = ROOT / 'godot/data/route_map.json'
START, END, FIRST, LAST = 100, 8847, -160, 9160
KM = 2520                                                    # z of Kapten Muslihat scenery: z = KM - its own z

# own lanes from the left kerb, lanes of the other direction, how fast people drive there
SECTIONS = [
    ('pajajaran', 'Jl. Raya Pajajaran', FIRST, 417, 'Dual', [-4.15, -1.55], [1.55, 4.15], 1.05),
    ('otista', 'Jl. Otto Iskandardinata', 417, 1379, 'OneWay', [-3.5, 0, 3.5], [], .8),
    ('juanda', 'Jl. Ir. H. Juanda', 1379, 2331, 'OneWay', [-4.1, -1.4, 1.4, 4.1], [], .95),
    ('kapten_muslihat', 'Jl. Kapten Muslihat', 2331, 2956, 'Dual', [-4.15, -1.55], [1.55, 4.15], .85),
    ('veteran', 'Jl. Veteran', 2956, 3643, 'Dual', [-4.15, -1.55], [1.55, 4.15], .95),
    ('veteran_barat', 'Jl. Veteran', 3643, 4072, 'TwoWay', [-2.45], [2.45], .95),
    ('ishak_djuarsa', 'Jl. Mayjen Ishak Djuarsa', 4072, 5632, 'TwoWay', [-2.45], [2.45], .9),
    ('ibrahim_adjie', 'Jl. Letjen Ibrahim Adjie', 5632, 8326, 'TwoWay', [-2.45], [2.45], 1.1),
    ('abdullah_bin_nuh', 'Jl. KH. R. Abdullah bin Nuh', 8326, LAST, 'Dual', [-4.15, -1.55], [1.55, 4.15], 1.2),
]
r = Route('03', SECTIONS, FIRST, LAST)
SKIP = (0, 42, 52, 63, 2304, 2359, 2956, 4034, 4072)         # the same junction in several pieces
r.side_streets([
    dict(id='pajajaran_utara', s=417, side='R', name='Jl. Raya Pajajaran', w=28), dict(id='juanda_utara', s=2331, side='R', name='Jl. Ir. H. Juanda', w=16),
    dict(id='suryakencana', s=1160, side='L', name='Jl. Suryakencana', w=11), dict(id='mayor_oking', s=2820, side='R', name='Jl. Mayor Oking', w=9),
    dict(id='dewi_sartika', s=2589, side='R', name='Jl. Dewi Sartika', w=10), dict(id='aria_surialaga', s=4040, side='L', name='Jl. Aria Surialaga', w=10),
    dict(id='perintis', s=3025, side='R', name='Jl. Perintis Kemerdekaan', w=9), dict(id='cifor', s=8967, side='L', name='Jl. Raya Cifor', w=10), dict(id='cifor_r', s=8967, side='R', name='Jl. Raya Cifor', w=10)],
    lambda q: q['s'] in SKIP or q['s'] == 2798 and q['side'] == 'R')

# ------------------------------------------------------------ stops
SPBU = 5902                                                  # the forecourt of SPBU 34-16103, on the left as in the data
F0, F1 = SPBU - 14, SPBU + 14
HALTE = [                                                    # name, wanted place. "OSM" marks stops that are in the data
    ('TUGU_KUJANG', 'Tugu Kujang', 372), ('OTISTA', 'Otista, Masjid Al Ikhlas', 830), ('PASAR_BOGOR', 'Pasar Bogor', 1100), ('BTM', 'Museum Zoologi, Juanda', 1545),
    ('BALAI_KOTA', 'Balai Kota', 2075), ('KATEDRAL', 'Katedral', 2501), ('TAMAN_TOPI', 'Taman Topi, Stasiun Bogor', 2677), ('JEMBATAN_MERAH', 'Jembatan Merah', 2838),
    ('PANARAGAN', 'Panaragan', 3225), ('VETERAN', 'Veteran', 3790), ('GUNUNG_BATU', 'Pasar Gunung Batu', 4318), ('SD_GUNUNG_BATU', 'SD Gunung Batu', 5120),
    ('LOJI', 'Sindang Barang Loji', 5790), ('PESAT', 'Sekolah Pesat', 6705), ('SINDANG_BARANG', 'Sindang Barang', 7360), ('LALADON', 'Terminal Laladon', 7965)]
ZEBRA = [593, 1164, 1528, 2163, 2257, 2434, 2647]            # zebra crossings over the whole road in the data
FREE = [1118, 3205, 4336, 5146, 5812, 6690, 7382, 7985, 8700]     # markets, schools and terminals where people cross anywhere
SIGNALS = [('juanda', 1959, None), ('gunung_batu', 4040, 'L')]
taken = [(c - 3, c + 3) for c in ZEBRA + FREE] + [(z - 14, z + 9) for _, z, _ in SIGNALS] + [(F0 - 14, F1 + 16)]
r.set_stops([zone(i, n, 'Halte', r.place_at(z, 5.5, taken), 5.5) for i, n, z in HALTE] + [
    zone('LARANGAN', 'Alun-alun, dilarang ngetem', 'Restricted', 2612, 12), zone('BENGKEL', 'Bengkel', 'Workshop', r.place_at(4955, 5.5, taken), 5.5),
    zone('SPBU', 'SPBU Sindang Barang Loji', 'Fuel', SPBU, 4, -10.4, 1.6, -16, 1), zone('END', 'Terminal Bubulak', 'End', END, 7)])
r.lights(SIGNALS, ZEBRA, FREE)

# ------------------------------------------------------------ lanes for the traffic
NJ, SJ = 2331, 417                                           # Juanda goes on to the north, Pajajaran comes from the north
GB = SIGNALS[1][1]
n3 = [(3.5, 438), (3.5, 1354), (1.4, 1404), (1.4, NJ - 9)]
n4 = [(3.5, 438), (3.5, 1354), (4.1, 1404), (4.1, NJ - 9)]
away = lambda z, dz: AWAY + (NJ + 4.5 - z if dz > 0 else z - SJ + 6.5)     # the lanes stay beside each other round the corner
out = lambda p, z: leave(p, z, 8, away(z, 8))
into = lambda z, p: enter(z, -8, p, away(z, -8))
west = lambda i: [q for q in r.lane(i, True) if q[1] > NJ + 30]
back = lambda i: [(x, z) for x, z in reversed(west(i))] + [(west(i)[0][0], NJ + 9)]
r.paths([
    ('north_left', 1, 'main', r.lane(0)), ('north_right', 1, 'main', r.lane(1)),
    ('north_3', 1, 'main', out(into(SJ + 6.5, n3), NJ - 1.5), dict(share=2)), ('north_4', 1, 'main', out(into(SJ + 3.5, n4), NJ - 4.5), dict(share=2)),
    ('back_left', -1, 'main', out(back(1), NJ + 4.5)), ('back_right', -1, 'main', out(back(0), NJ + 1.8)),
    ('back_east_left', -1, 'main', into(SJ - 6.5, [(4.15, SJ - 18), (4.15, FIRST)])), ('back_east_right', -1, 'main', into(SJ - 3.5, [(1.55, SJ - 18), (1.55, FIRST)])),
    ('side_gunung_batu', -1, 'cross:gunung_batu', out(from_left(GB) + [(x, z) for x, z in back(0) if z < GB - 9], NJ + 1.8)),
], lambda id, way, z: 460 < z < NJ if id in ('north_3', 'north_4') else way > 0 or NJ < z and 'east' not in id)

# ------------------------------------------------------------ ground, walls, buildings
bridges = [(620, 636, 'otista_1'), (770, 786, 'otista_2'), (2893, 2915, 'jembatan_merah'), (3535, 3561, 'cisadane'), (7764, 7778, 'sindang_barang'), (8411, 8429, 'laladon')]
hide = [rect('hide_pajajaran', 10, SJ - 78, AWAY - 6, SJ - 12), rect('hide_juanda', 10, NJ + 14, AWAY - 6, NJ + 62), rect('hide_gunung_batu', -AWAY + 5, GB - 40, -10, GB - 8)]
hide += [rect('end_pajajaran', AWAY + 18, SJ - 78, AWAY + 28, SJ + 20), rect('end_juanda', AWAY + 18, NJ - 16, AWAY + 28, NJ + 92), rect('end_gunung_batu', -AWAY - 16, GB - 44, -AWAY - 6, GB + 10)]
houses = r.front_row(bridges, dict(L=[(2331, 2870), (F0 - 1, F1 + 1), (END - 24, END + 26)], R=[(2331, 2870)]), hide)     # Kapten Muslihat has its own scenery
for b in json.loads((ROOT / 'blender/kapten_muslihat_scene.json').read_text())['buildings']:
    if b['id'] != 'hedge_istana' and KM - b['minZ'] < 2879:
        houses.append(dict(rect('km_' + b['id'], -b['maxX'], KM - b['maxZ'], -b['minX'], KM - b['minZ']), name=''))
houses = [h for h in houses if h['id'] != 'L2870']

marks = [('terminal_baranangsiang', 'Terminal Baranangsiang', 34, 129), ('tugu_kujang', 'Tugu Kujang', 14, 440), ('kebun_raya', 'Kebun Raya Bogor', 34, 1010), ('pasar_bogor', 'Pasar Bogor', -34, 1158), ('museum_zoologi', 'Museum Zoologi', 34, 1387),
         ('kantor_pos', 'Kantor Pos', 34, 1957), ('balai_kota', 'Balai Kota', 34, 2030), ('istana', 'Istana Bogor', 34, 2190), ('katedral', 'Katedral', -34, 2394), ('polresta', 'Polresta', -34, 2595), ('alun_alun', 'Alun-alun', 34, 2633),
         ('stasiun', 'Stasiun Bogor', 34, 2747), ('jembatan_merah', 'Jembatan Merah', 34, 2904), ('panaragan', 'Panaragan', -34, 3150), ('gunung_batu', 'Pasar Gunung Batu', 34, 4316), ('loji', 'Loji', -34, 5700), ('sindang_barang', 'Sindang Barang', 34, 6760),
         ('laladon', 'Terminal Laladon', -34, 7943), ('bubulak', 'Terminal Bubulak', -34, END)]
r.write(OUT, OUT.with_name('props.json'), bridges, (F0, F1), [rect('bend_pajajaran', AWAY - 6, SJ - 78, AWAY + 17, SJ + 8), rect('bend_juanda', AWAY - 6, NJ - 6, AWAY + 17, NJ + 92), rect('bend_gunung_batu', -AWAY - 5, GB - 44, -AWAY + 9, GB)],
        marks, [dict(minZ=s['z'] - 70, maxZ=s['z'] + 70, limit=30) for s in r.stops if s['id'] in ('SD_GUNUNG_BATU', 'PESAT')], houses,     # slower beside the two schools
        version='0.10.0', routeId='03', name='Baranangsiang - Bubulak', direction='Baranangsiang ke Bubulak', start='Terminal Baranangsiang', finish='Terminal Bubulak', call='Bubulak', legs=['TAMAN_TOPI', 'LOJI', 'END'], busy=['TAMAN_TOPI'],
        models=['Route_Ground', 'Route_Places', 'Kapten_Muslihat'],
        provenance='Trayek 03 penuh. Nama jalan, jarak, simpang, zebra cross, lampu lalu lintas, jembatan dan gedung mengikuti data OpenStreetMap (ODbL), 1 meter di game = 1 meter di lapangan. Jalan digambar lurus; tikungan aslinya ada di peta. Lebar lajur, sebagian halte, bengkel dan zona larangan disusun untuk permainan.',
        parks=[rect('alun_alun', ROAD + WALK, 2596, 62, 2669), rect('stasiun_plaza', ROAD + WALK, 2720, 30, 2773)],
        rail=rect('rel', -60, 2701.6, 60, 2704.8), footbridgeZ=2710, walls=r.road_edges((F0, F1), SPBU, ('kapten_muslihat',)), startZ=START, endZ=END)
