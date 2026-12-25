# Get On The Angkot

Simulator sopir angkot 3D untuk Android, portrait 9:16, offline. Pemain menjalankan angkot hijau trayek 03 di Bogor, satu trayek penuh 8,8 km dari Baranangsiang ke Bubulak, dari senja sampai malam: menjemput penumpang, menerima ongkos, mengisi bensin, menaati lampu merah, dan mengejar setoran.

![Tugu Kujang](docs/previews/tugu-kujang.jpg)

| Halte Tugu Kujang | Penyeberang di Gunung Batu | Masuk SPBU | Cek spion |
|---|---|---|---|
| ![Halte](docs/previews/halte.jpg) | ![Penyeberang](docs/previews/penyeberang.jpg) | ![SPBU](docs/previews/spbu.jpg) | ![Cek spion](docs/previews/cek-spion.jpg) |

*Render Blender dari model game yang sama. HUD dan keadaan jalan berasal dari satu perjalanan simulasi dengan aturan game yang sama. Bukan tangkapan layar Unity dan bukan rekaman permainan.*

**Status v0.4.0:** kode, model, pembuat scene, tes, dan CI sudah ada. 98 tes aturan lulus, dan semua C# lolos kompilasi terhadap Unity 6000.3.28f1 dan URP 17.3. Project ini **belum pernah dibuka di Unity Editor, belum ada APK, dan belum diuji di HP**. Rinciannya di [matriks uji](docs/TEST_MATRIX.md).

Semua harga, tarif, jarak, kapasitas, dan peta adalah parameter simulasi, bukan informasi resmi atau GPS.

## Membuka di Unity (Windows)

1. Di Unity Hub, pasang **Unity 6000.3.28f1** (Unity 6.3 LTS) dengan modul **Android Build Support**, termasuk OpenJDK dan SDK & NDK Tools.
2. Pilih **Add project from disk**, lalu folder repo ini. Impor pertama perlu beberapa menit.
3. Scene `Trayek03`, prefab, material, dan pengaturan URP dibuat otomatis saat project pertama kali dibuka. Kalau tidak muncul, pilih menu **Get On The Angkot > Open Game Scene**.
4. Atur Game view ke 1080 x 1920, lalu tekan Play.
5. Untuk APK uji, pilih **Get On The Angkot > Build Debug APK**. Hasilnya di `build/Android/Get-On-The-Angkot-debug.apk`.
6. Pasang ke HP dengan `adb install -r build/Android/Get-On-The-Angkot-debug.apk`, atau salin file APK ke HP dan buka.

Commit folder `Scenes`, `Prefabs`, dan `Generated` setelah scene pertama kali jadi, supaya suntingan manual tersimpan.

## Kontrol

| Layar | Papan ketik di Editor | Fungsi |
|---|---|---|
| Ikon setir | A / D | Belok, bisa bersamaan dengan gas atau rem |
| Ikon pedal gas, ikon pedal rem | W, S atau spasi | Maju, berhenti |
| SEIN KIRI, SEIN KANAN | | Lampu sein, mati sendiri setelah manuver |
| CEK SPION | | Menoleh ke belakang sebelum pindah lajur |
| KLAKSON | | Jeda 2 detik, berlebihan menurunkan reputasi |
| POV / BELAKANG | | Ganti kamera |
| Peta kecil | | Perbesar peta |
| Tombol sesuai keadaan | | Pintu, mesin, mundur, periksa, isi bensin, bengkel, akhiri rit |

## Tes

```
dotnet test tools/CoreTests
```

Tes ini tidak butuh Unity. Tes scene dan permainan ada di **Window > General > Test Runner** (EditMode dan PlayMode).

## Build APK di GitHub Actions

Workflow [android-build.yml](.github/workflows/android-build.yml) selalu menjalankan tes aturan. Tes Unity dan APK dilewati sampai tiga secret ini ada di **Settings > Secrets and variables > Actions**:

| Secret | Isi |
|---|---|
| `UNITY_LICENSE` | seluruh isi `C:\ProgramData\Unity\Unity_lic.ulf` |
| `UNITY_EMAIL` | email akun Unity |
| `UNITY_PASSWORD` | kata sandi akun Unity |

File `.ulf` muncul setelah lisensi Personal diaktifkan di Unity Hub lewat **Preferences > Licenses > Add** ([panduan GameCI](https://game.ci/docs/github/activation)). Jangan pernah menyimpan ketiganya di repo.

## Susunan

| Folder | Isi |
|---|---|
| `Assets/Angkot3D/Scripts/Simulation` | Semua aturan game tanpa Unity |
| `Assets/Angkot3D/Scripts/Game` | Fisika, kamera, tampilan, HUD, simpanan |
| `Assets/Angkot3D/Editor` | Pembuat scene dan prefab, impor aset, build Android |
| `Assets/Angkot3D/Resources/Angkot3D/Data` | Peta, parameter, SPBU, kalender |
| `Assets/Angkot3D/Tests` | Tes aturan, EditMode, PlayMode, dan pengemudi otomatis |
| `blender`, `tools/map` | Skrip pembuat model, tekstur, langit, dan peta |

Penjelasan lengkap ada di [arsitektur](docs/ARCHITECTURE.md), [sumber aset](CREDITS.md), dan [kontrak produk](ANGKOT_HANDOVER.md).
