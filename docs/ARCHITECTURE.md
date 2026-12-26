# Arsitektur

## Satu sumber data

`Simulation` memegang semua keadaan: posisi, bensin, penumpang, uang, kerusakan, lampu, dan pelanggaran. Folder ini tidak memakai Godot, jadi aturan yang sama diuji dengan `dotnet test` dan dijalankan di HP.

`Game.cs` menghubungkan aturan dengan layar:

1. 50 kali per detik, `HeadlessPhysics.Step` memproses setir, pedal, lalu lintas, penumpang, bensin, aturan, dan benturan. Tidak ada mesin fisika lain, jadi permainan di HP sama dengan permainan di tes.
2. Setiap gambar, `AngkotView`, `TrafficView`, `PeopleView`, `Street`, dan `Atmosphere` membaca keadaan itu dan menghaluskan gerakannya di antara dua langkah.
3. `Hud` dan `Pages` menggambar angka dari `Shift`. Tidak ada angka hiasan.

| Berkas di `scripts/Game` | Tugas |
|---|---|
| `Space.cs` | Mengubah meter aturan (Z ke depan) menjadi sumbu Godot (-Z ke depan) |
| `Street.cs` | Jalan per potongan 100 m di sekitar angkot. Gedung digabung per material di luar jalur utama |
| `Atmosphere.cs`, `sky.gdshader` | Senja ke malam, hujan, lampu jalan dan toko terdekat |
| `CameraRig.cs` | Kamera sopir, belakang, menengok, cek spion, turun dari angkot, dan menu |
| `Pages.cs`, `Menu.cs` | Halaman jeda, peta, hasil, garasi, dan Pengaturan |
| `Garage.cs` | Ruang garasi 3D dan kamera untuk setiap kata |
| `RitScene.cs` | Prolog dan epilog. Aturan berhenti, hanya jalan di luar yang tetap bergerak |
| `Preview.cs` | Gambar uji di komputer. Tidak ikut ke APK |

## Dari peta asli ke game

`tools/map/extract_route.py` mengambil jalur trayek 03 dari data OpenStreetMap (lewat Overture Maps) ke `route_03.json`: garis jalan, simpang, zebra cross, lampu lalu lintas, jembatan, dan gedung. `tools/map/make_route_map.py` meluruskannya menjadi `route_map.json`, lalu `blender/build_route.py` membuat pemandangannya.

| Hal | Aturan |
|---|---|
| Sumbu | Z = meter yang ditempuh dari Terminal Baranangsiang, X = meter ke kanan dari garis tengah jalan |
| Jalan lurus | Permintaan desain. Tikungan jalan tidak dimainkan, tetapi bentuk aslinya disimpan di `shape` dan tampil di halaman peta |
| Skala | Jarak sepanjang jalan 1:1. Simpang, zebra cross, lampu, jembatan, dan gedung berada pada jarak sebenarnya |
| Lampu lalu lintas | Hanya dua yang tercatat di OpenStreetMap di jalur ini: Juanda dan Gunung Batu |
| Gedung | Letak, lebar, dan jumlah lantai mengikuti data bila ada. Tampilan dimodelkan bebas, bank, mal, dan toko tanpa merek |
| Buatan permainan | Lebar lajur, sebagian halte, bengkel, dan zona larangan |
| Arah tangan | Blender dan Godot sama-sama tangan kanan. `blender/common.py` memutar setiap node setengah putaran sebelum ekspor FBX, sehingga depan model menghadap -Z |
| Yang tampil | `Street` hanya memuat 160 m di belakang sampai 340 m di depan angkot |

### Pilihan trayek

[bogor24update](https://bogor24update.id/tarif-angkot-03-kota-bogor-bubulak-baranangsiang-lengkap-dengan-rutenya/) dan pemberitaan Bogor-Kita tentang sistem satu arah (2016) menyebut Pajajaran, Otista, Juanda, Kapten Muslihat, Jembatan Merah, Gunung Batu, Sindang Barang, Bubulak. Itu yang dipakai. Satu daftar dari 2023 memakai jalan lain lewat Sukasari dan Suryakencana, dari masa jembatan Otista ditutup. Trayek resmi yang berlaku perlu dikonfirmasi ke Dishub.

Setiap trayek punya berkas sendiri. Trayek 03 memakai nama tanpa nomor (`route_map.json`, `props.json`, `Route_Ground.fbx`), trayek 07 memakai akhiran `_07`. Bagian yang sama ada di `tools/map/mapkit.py`. Urutan membuat ulang trayek 07: `tools/map/make_route_map_07.py`, `ROUTE=07 python3 blender/build_route.py`, `make_route_map_07.py` sekali lagi (membaca gerobak dari `props_07.json`), lalu impor Godot. `GameData.Route` memilih berkasnya. Pindah trayek menyimpan angkot lewat `Shift.OnRoute` lalu memuat ulang adegan.

Jalan, tembok tabrakan, halte, lampu, jalur kendaraan, dan peta kecil semuanya dibaca dari `route_map.json`. Semua bukan koordinat GPS.

## Kepala sopir dan posisi HP

- `TouchRouter` memberi jari yang mendarat di luar semua kendali kepada `HeadTurn`. Setir dan pedal tetap bekerja bersamaan.
- `HeadTurn` menghitung arah kepala, paling jauh 105 derajat, dari geseran atau kemiringan HP. Kemiringan di bawah 7 derajat diabaikan.
- `PhonePose` membaca gravitasi terhadap gambar di layar. Layar baru berputar setelah 60 derajat selama 0,35 detik, jadi memiringkan HP untuk menengok (penuh di 32 derajat) tidak memutar layar.
- `HudLayout` punya dua susunan: 360 dp lebar saat tegak, 360 dp tinggi saat mendatar.

## Level dan saingan

`Level.cs` memuat semua angka untuk level 1 sampai 20. `Rivals.cs` membuat angkot lain mencari penumpang yang menunggu, menepi, dan membawanya. `ShiftCompetition.cs` menghitung siapa yang mendapat penumpang lebih banyak dan memutuskan naik level di akhir rit. `BalanceTests` (dijalankan dengan nama) memainkan rit penuh pada lima level dan mencetak hasilnya.

## Setelah benturan

`Encounter` menyimpan lawan benturan, rute jalan kaki sopir, dan tempat kamera yang tidak terhalang kendaraan. Pilihan pemain dan akibatnya ada di `ShiftEncounter.cs`.

## Beban gambar

Mutu Hemat mematikan bayangan, spion, dan penghalus tepi. Semua mutu menggambar jalan dengan jumlah piksel terbatas (640, 860, atau 1080 piksel pada sisi pendek), sedangkan tulisan selalu tajam. Satu gambar berisi sekitar 600 panggilan gambar dan 0,6 juta segitiga.

## Audit AngkotState.cs dari v0.2.1

| Temuan | Penyelesaian di v0.3.0 |
|---|---|
| Tidak terhubung ke fisika, tampilan, simpanan, NPC, dan UI | Diganti `Shift` dengan bagian terpisah, terhubung lewat `Game.cs` |
| Angka tidak wajar (NaN, tak hingga) bisa masuk | `DriverInput`, `Contact`, dan `FuelTank` menolaknya |
| `stopId` dipercaya dari pemanggil | Halte ditentukan dari posisi angkot di peta |
| Pembayaran bisa terulang | `Ledger` menolak id transaksi yang sama |
| Pelanggaran dihitung setiap panggilan | `RuleEngine` menghitung per kejadian |
| Bensin bisa berkurang saat mesin mati | Konsumsi hanya saat mesin hidup |
| Ambang dan harga tertulis di kode | Semua di `game_rules.json`, divalidasi saat dibaca |

## Dasar aturan

- [Perda Kota Bogor 8/2023](https://peraturan.bpk.go.id/Download/351853/PERDA%20NO%208%20TAHUN%202023%20TENTANG%20TRANSPORTASI.pdf) Pasal 77 dan 79.
- [UU 22/2009](https://jdih.kemenkeu.go.id/fulltext/2009/22TAHUN2009UU.htm) Pasal 106 ayat (2) dan (4), Pasal 112 ayat (1) dan (2), Pasal 231 ayat (1) tentang berhenti dan menolong, Pasal 236 tentang ganti kerugian.
- PM Perhubungan 111/2015: 50 km/jam di kawasan perkotaan dan 30 km/jam di permukiman. Batas 30 km/jam di dekat sekolah dalam game mengikuti angka itu.

Game hanya memberi teguran, relokasi, inspeksi, dan penurunan reputasi. Tidak ada nominal denda.

## Pictures and film in Blender

`tools/Showcase` films the running game in Godot on a computer. `Director.cs` plays the trip with the real rules, through the game's own touch controls. The pictures come from the game itself, but not from a phone.

1. `dotnet run -c Release --project tools/Showcase -- 3 5 trip.txt` plays the trip of seed 3 at level 5 without pictures and lists what happens when.
2. `plan.py` holds the takes and the cuts.
3. `cd godot; Reel=1 dotnet build` adds the camera (`Reel.cs`) to the game. A normal build leaves it out.
4. `python3 tools/Showcase/film.py takes draft` films every 12th picture, without `draft` all of them. A take that was interrupted goes on where it stopped.
5. `python3 tools/Showcase/reel.py takes fonts reel.mp4` puts the pictures in the window.

Build again without `Reel=1` before exporting an APK.

## Rit: waktu, ngetem, hujan, dan penghargaan

`ShiftTrip.cs` memuat hitung mundur tiga tahap, rencana hujan, ngetem, dan penghargaan. Yang harus diingat selama satu rit ada di `TripLog` dan ikut tersimpan. Panjang tahap dan batas ngetem ada di `game_rules.json` (`sectionSeconds`, `ngetemSec`, `ngetemStopSec`). `Award` menghitung poin: tepat waktu 25, bagian penumpang 25, kesabaran 20, tanpa senggolan 15, tertib 15. `AwardPage.cs` hanya menggambar hasilnya.
