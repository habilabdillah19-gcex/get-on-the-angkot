# Arsitektur

## Satu sumber data

`Simulation` memegang semua keadaan: posisi, bensin, penumpang, uang, kerusakan, lampu, dan pelanggaran. Folder ini tidak memakai Unity, jadi aturan yang sama diuji dengan `dotnet test` dan dijalankan di HP.

Urutan satu langkah fisika (`ShiftController.FixedUpdate`, 50 kali per detik):

1. `PlayerAngkot.Measure` membaca posisi dan kecepatan dari Rigidbody.
2. `Shift.Step` memproses setir, pedal, lalu lintas, penumpang, bensin, dan aturan.
3. `PlayerAngkot.Command` memberi kecepatan baru ke Rigidbody.
4. Benturan dari PhysX masuk lewat `Shift.Touch`. Satu kontak hanya dihitung sekali.

HUD, peta kecil, dan model hanya membaca `Shift`. Tidak ada angka hiasan.

## Dari peta asli ke Unity

`tools/map/extract_route.py` mengambil jalur trayek 03 dari data OpenStreetMap (lewat Overture Maps) ke `route_03.json`: garis jalan, simpang, zebra cross, lampu lalu lintas, jembatan, dan gedung. `tools/map/make_route_map.py` meluruskannya menjadi `route_map.json`, lalu `blender/build_route.py` membuat pemandangannya.

| Hal | Aturan |
|---|---|
| Sumbu | Z = meter yang ditempuh dari Terminal Baranangsiang, X = meter ke kanan dari garis tengah jalan |
| Jalan lurus | Permintaan desain. Tikungan jalan tidak dimainkan, tetapi bentuk aslinya disimpan di `shape` dan tampil di halaman peta |
| Skala | Jarak sepanjang jalan 1:1. Simpang, zebra cross, lampu, jembatan, dan gedung berada pada jarak sebenarnya |
| Lampu lalu lintas | Hanya dua yang tercatat di OpenStreetMap di jalur ini: Juanda dan Gunung Batu |
| Gedung | Letak, lebar, dan jumlah lantai mengikuti data bila ada. Tampilan dimodelkan bebas, bank, mal, dan toko tanpa merek |
| Buatan permainan | Lebar lajur, sebagian halte, bengkel, dan zona larangan |
| Arah tangan | Blender tangan kanan dan Unity tangan kiri. `blender/common.py` memutar setiap node setengah putaran sebelum ekspor FBX, sehingga depan model menjadi +Z |
| Yang tampil | `StreetChunks` hanya menyalakan 160 m di belakang sampai 340 m di depan angkot |

### Pilihan trayek

[bogor24update](https://bogor24update.id/tarif-angkot-03-kota-bogor-bubulak-baranangsiang-lengkap-dengan-rutenya/) dan pemberitaan Bogor-Kita tentang sistem satu arah (2016) menyebut Pajajaran, Otista, Juanda, Kapten Muslihat, Jembatan Merah, Gunung Batu, Sindang Barang, Bubulak. Itu yang dipakai. Satu daftar dari 2023 memakai jalan lain lewat Sukasari dan Suryakencana, dari masa jembatan Otista ditutup. Trayek resmi yang berlaku perlu dikonfirmasi ke Dishub.

Jalan, tembok tabrakan, halte, lampu, jalur kendaraan, dan peta kecil semuanya dibaca dari `route_map.json`. Semua bukan koordinat GPS.

## Kepala sopir dan posisi HP

- `TouchRouter` memberi jari yang mendarat di luar semua kendali kepada `HeadTurn`. Setir dan pedal tetap bekerja bersamaan.
- `HeadTurn` menghitung arah kepala, paling jauh 105 derajat, dari geseran atau kemiringan HP. Kemiringan di bawah 7 derajat diabaikan.
- `PhonePose` membaca gravitasi terhadap gambar di layar. Layar baru berputar setelah 60 derajat selama 0,35 detik, jadi memiringkan HP untuk menengok (penuh di 32 derajat) tidak memutar layar.
- `HudLayout` punya dua susunan: 360 dp lebar saat tegak, 360 dp tinggi saat mendatar.

## Setelah benturan

`Encounter` menyimpan lawan benturan, rute jalan kaki sopir, dan tempat kamera yang tidak terhalang kendaraan. Pilihan pemain dan akibatnya ada di `ShiftEncounter.cs`.

## Scene dan prefab

`ProjectBuilder` membuat scene, prefab, material URP, pengaturan Forward+, dan efek gambar dari FBX dan JSON. Scene yang sudah ada tidak pernah ditimpa, kecuali lewat menu **Rebuild**.

## Audit AngkotState.cs dari v0.2.1

| Temuan | Penyelesaian di v0.3.0 |
|---|---|
| Tidak terhubung ke fisika, tampilan, simpanan, NPC, dan UI | Diganti `Shift` dengan bagian terpisah, terhubung lewat `ShiftController` |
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

## Pictures and film without Unity

`tools/Showcase` plays a trip with the real rules, two thumbs on the game's own `TouchRouter`, and logs it. Blender renders the logged moment and the display is drawn from the same log. These are renders, not recordings of the app.

1. `dotnet run -c Release --project tools/Showcase -- runs/trip.json 3 keep=300-400,2618-2636 look=787` plays the whole route and writes only these metres. `look` presses "Cek spion" at that second.
2. `python3 blender/showcase.py runs pictures trip@787.9` renders one moment.
3. `python3 tools/Showcase/still.py runs pictures trip@787.9` draws the display over it.

`plan.py`, `Story.cs` and `reel.py` made the 60 second reel of v0.3.0. Their cuts belong to the old street of one segment and must be chosen again for this route.
