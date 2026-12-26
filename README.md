# Get On The Angkot

Simulator sopir angkot 3D untuk Android, layar tegak atau mendatar, offline. Pemain menjalankan angkot hijau trayek 03 di Bogor, satu trayek penuh 8,7 km dari Baranangsiang ke Bubulak, dari senja sampai malam: menjemput penumpang, menerima ongkos, mengisi bensin, menaati lampu merah, dan mengejar setoran.

| Menu utama | Kamera sopir | Kamera belakang, malam |
|---|---|---|
| ![Garasi](docs/previews/godot-menu.jpg) | ![Kamera sopir](docs/previews/godot-sopir.jpg) | ![Malam](docs/previews/godot-malam.jpg) |

![Hujan, layar mendatar](docs/previews/godot-hujan.jpg)
![Hitung mundur saat ngetem, dan penghargaan di akhir rit](docs/previews/godot-hitung-mundur.jpg)

*Gambar dari game yang berjalan di Godot pada komputer, bukan rekaman HP.*

**Status v0.10.0:** trayek 07 (Terminal Merdeka ke Ciparigi) bisa dipilih di garasi selain trayek 03; tampilan lebih nyata, deru mesin, asap knalpot, dan wajah yang bergerak, di atas ngetem, hitung mundur 15 menit per tahap, hujan acak di tengah jalan, dan penghargaan di akhir rit, dan level 1 sampai 20 melawan sopir lain. 194 tes aturan lulus. Game ini pernah dijalankan sebentar di emulator Android 11, tetapi **belum diuji di HP**, jadi kelancarannya belum diketahui. Rinciannya di [matriks uji](docs/TEST_MATRIX.md).

Semua harga, tarif, jarak, kapasitas, dan peta adalah parameter simulasi, bukan informasi resmi atau GPS.

## Memasang di HP

Unduh APK debug dari [GitHub Actions](https://github.com/habilabdillah19-gcex/get-on-the-angkot/actions) (bagian Artifacts pada run terakhir), lalu buka di HP. Butuh Android 7 atau lebih baru, prosesor 64-bit, dan Vulkan. Android akan meminta izin memasang aplikasi dari luar Play Store.

## Membuka di Godot (Windows)

1. Unduh **Godot 4.8 .NET** dari [godotengine.org](https://godotengine.org/download/windows/). Gratis, tanpa akun, dan cukup diekstrak.
2. Pasang [.NET SDK 10](https://dotnet.microsoft.com/download).
3. Buka Godot, pilih **Import**, lalu file `godot/project.godot`. Impor pertama perlu beberapa menit.
4. Tekan **F5** untuk bermain dengan papan ketik dan tetikus.
5. Untuk APK: pasang templat lewat **Editor > Manage Export Templates**, isi lokasi Android SDK (build-tools 36.1.0) dan Java 17 di **Editor Settings > Export > Android**, lalu **Project > Export > Android**.

## Kontrol

| Layar | Papan ketik di komputer | Fungsi |
|---|---|---|
| Ikon setir | A / D | Belok, bisa bersamaan dengan gas atau rem |
| Ikon pedal gas, ikon pedal rem | W, S atau spasi | Maju, berhenti |
| SEIN KIRI, SEIN KANAN | | Lampu sein, mati sendiri setelah manuver |
| CEK SPION | | Menoleh ke belakang sebelum pindah lajur |
| KLAKSON | | Jeda 2 detik, berlebihan menurunkan reputasi |
| Geser jari di bagian layar yang kosong | Q / E | Menengok kiri dan kanan di kamera sopir. Memiringkan HP juga bisa, pilih di Pengaturan |
| Putar HP | | Layar tegak atau mendatar. Bisa dikunci di Pengaturan |
| POV / BELAKANG | | Ganti kamera |
| Peta kecil | | Perbesar peta |
| PANGGIL | | Muncul saat pintu terbuka dan masih ada kursi: calon penumpang lebih cepat datang |
| Tombol sesuai keadaan | | Pintu, mesin, mundur, turun, minta maaf, bayar atau tolak ganti rugi, isi bensin, bengkel, akhiri rit |

## Tes

```
dotnet test tools/CoreTests -c Release
```

Gambar dari game yang berjalan bisa dibuat tanpa HP, misalnya `godot --path godot --resolution 1080x2340 -- shot=a.png z=2700 kmh=30`. Semua pilihannya ada di [Preview.cs](godot/scripts/Game/Preview.cs).

Workflow [ci.yml](.github/workflows/ci.yml) menjalankan tes aturan dan membuat APK debug pada setiap perubahan, tanpa secret.

## Susunan

| Folder | Isi |
|---|---|
| `godot/scripts/Simulation` | Semua aturan game, tanpa Godot |
| `godot/scripts/Game` | Jalan, angkot, kamera, HUD, menu, simpanan |
| `godot/art` | Model, tekstur, ikon, huruf, tabel material |
| `godot/data` | Peta, parameter, SPBU, kalender |
| `tests`, `tools/CoreTests` | Tes aturan dan pengemudi otomatis |
| `blender`, `tools/map` | Skrip pembuat model, tekstur, langit, dan peta |

Penjelasan lengkap ada di [arsitektur](docs/ARCHITECTURE.md), [sumber aset](CREDITS.md), dan [kontrak produk](ANGKOT_HANDOVER.md).
