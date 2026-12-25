# Matriks uji v0.5.0

Dijalankan 25 Desember 2026 di Linux tanpa Unity Editor.

| Pemeriksaan | Hasil |
|---|---|
| `dotnet test tools/CoreTests` | **129 lulus, 0 gagal**: 121 tes aturan dan 8 trayek penuh (T17) |
| Kompilasi C# game, Editor, dan tes terhadap DLL Unity 6000.3.28f1, dengan URP 17.3 dan uGUI 2.0 dikompilasi dari sumbernya | Lolos. Atribut Test Framework dan dua fungsi material URP Editor diganti stub, dan `Handheld` diganti stub di profil pemain |
| Shader langit | Belum dikompilasi |
| Tes EditMode (8) dan PlayMode (7) | **Belum dijalankan**, perlu Unity Editor berlisensi |
| Build APK | **Belum dijalankan**, perlu lisensi Unity |
| Uji di HP | **Belum dilakukan**. Belum ada angka fps atau RAM |

"Aturan" berarti lulus di tes tanpa Unity. "Menunggu Unity" berarti tesnya sudah ditulis tetapi belum pernah dijalankan.

| ID | Kriteria | Aturan | Di Unity |
|---|---|---|---|
| T01 | Scene terbuka, aset dan prefab valid | tidak berlaku | Menunggu Unity: `SceneTests.T01_*` |
| T02 | Setir dan gas bersamaan, POV bawaan, kamera belakang | Lulus untuk sentuhan | Menunggu Unity: kamera |
| T03 | Penumpang ke-10 diterima, ke-11 ditolak | Lulus | Menunggu Unity: jumlah yang terlihat |
| T04 | Pintu, larangan jalan saat terbuka, bayar sekali | Lulus | Tercakup di perjalanan T17 |
| T05 | Peta, halte, dan garis rute konsisten | Lulus | Menunggu Unity: tembok dan lampu di scene |
| T06 | Garis henti merah, hijau tetap memberi jalan | Lulus | Tercakup di perjalanan T17 |
| T07 | Sein kiri dan kanan, sein bukan jaminan aman | Lulus | Menunggu Unity: lampu luar dan dasbor |
| T08 | Benturan dua arah, tanpa hitungan ganda | Lulus | Menunggu Unity: penyok terlihat |
| T09 | Inspeksi, derek, bengkel menagih sekali | Lulus | Belum ada tes |
| T10 | Konsumsi, peringatan, cadangan, mesin mati | Lulus | Belum ada tes |
| T11 | Isi bensin hanya dengan syarat lengkap | Lulus | Tercakup di perjalanan T17 |
| T12 | Hari kerja, libur, akhir pekan, dan hujan berbeda | Lulus | Belum ada tes |
| T13 | Teguran sekali per kejadian | Lulus | Belum ada tes |
| T14 | Snapshot demo dan buku kas cocok | Lulus | Belum ada tes |
| T15 | Simpan dan muat menjaga semua keadaan | Lulus | Menunggu Unity: file di perangkat |
| T16 | 360×640 dan 1080×1920, kontrol minimal 48 dp | Lulus untuk ukuran dan jarak | Menunggu Unity: gambar layar |
| Baru | Menengok, posisi HP, layar mendatar, batas kecepatan, turun, ganti rugi, klakson, pejalan kaki | Lulus | **Sensor dan putaran layar belum diuji di HP**. Layar 1920×1080 menunggu Unity |
| T17 | APK terpasang dan satu perjalanan di HP | 8 perjalanan otomatis Baranangsiang sampai Bubulak lulus, tanpa Unity | **Belum diuji** di Unity dan HP |
| T18 | CI, log, dan APK berversi | Tes aturan lulus di GitHub Actions | Tes Unity dan APK **dilewati**, menunggu secret lisensi |

## Cara mengulang

1. `dotnet test tools/CoreTests`
2. Unity: **Window > General > Test Runner**, jalankan EditMode lalu PlayMode. Gambar dari game tersimpan di `Screenshots/`.
3. HP: pasang APK debug, selesaikan satu rit, lalu catat model HP, fps, dan RAM dengan `adb shell dumpsys gfxinfo` dan `adb shell dumpsys meminfo com.habilabdillah.getontheangkot`.

## Batas yang diketahui

- Hanya satu arah, Baranangsiang ke Bubulak. Hanya SPBU Sindang Barang Loji yang bisa dimasuki, dua SPBU lain ada di seberang jalan.
- Satu rit sekitar 35 sampai 40 menit bila semua halte dilayani. Permainan bisa disimpan di tengah jalan.
- Jalan digambar lurus, jadi tikungan aslinya tidak dimainkan.
- Belum ada suara, light baking, dan LOD. Beban di HP belum diukur, dan model seluruh trayek sekitar 1,3 juta segitiga di luar gedung dan pohon, dan hanya potongan di sekitar angkot yang digambar.
- Batas kecepatan, jarak, harga, dan pola keramaian adalah angka keseimbangan game.
- Trayek, kapasitas, dan aturan perlu dikonfirmasi ke Dishub sebelum rilis publik.
