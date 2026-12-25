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

`tools/map/make_route_map.py` membaca `kapten_muslihat.json` (letak jalan, rel, JPO, Alun-alun dan 20 gedung dari OpenStreetMap lewat Overture Maps) dan membuat `route_map.json` (Unity XZ, meter).

| Hal | Aturan |
|---|---|
| Sumbu | X ke kanan, Z ke timur sepanjang Jalan Kapten Muslihat |
| Skala | Jarak sepanjang jalan 1:1. Badan jalan disederhanakan menjadi empat lajur lurus, dan jarak gedung dihitung dari jalan itu |
| Gedung | Letak, lebar dan jumlah lantai mengikuti data. Tampilan dimodelkan bebas di `blender/landmarks.py`, bank dan toko tanpa merek |
| Buatan permainan | Letak halte Dewi Sartika, bengkel dan SPBU, lebar lajur |
| Arah tangan | Blender tangan kanan dan Unity tangan kiri. `blender/common.py` memutar setiap node setengah putaran sebelum ekspor FBX, sehingga depan model menjadi +Z |
| Jarak simulasi | 1 meter dihitung 12 meter untuk bensin (`distanceCompression`) |

Jalan, tembok tabrakan, halte, lampu, jalur kendaraan, dan peta kecil semuanya dibaca dari `route_map.json`. Semua bukan koordinat GPS.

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
- [UU 22/2009](https://jdih.kemenkeu.go.id/fulltext/2009/22TAHUN2009UU.htm) Pasal 106 ayat (2) dan (4), Pasal 112 ayat (1) dan (2).

Game hanya memberi teguran, relokasi, inspeksi, dan penurunan reputasi. Tidak ada nominal denda.

## Showcase film

`tools/Showcase` makes the 60 second reel without Unity: the game on a phone inside an editor window. It is a render, not a recording of the app, and says so in every picture.

1. `dotnet run -c Release --project tools/Showcase -- runs/trip.json 6 cam=10.5,16,74,86,94.3,150,169`, `... runs/late.json 6 late` and `... runs/rain.json 3 rain` play three trips with the real rules and log them. Two thumbs drive through the game's own `TouchRouter`.
2. `python3 blender/showcase.py runs pictures <shot>` renders one cut of `plan.py` with Cycles from the exported models.
3. `python3 tools/Showcase/reel.py runs pictures fonts reel.mp4` draws the display, the pages, the phone and the window. `fonts` holds Inter and JetBrains Mono for the window only.
