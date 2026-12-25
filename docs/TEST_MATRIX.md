# Matriks uji v0.6.0

Dijalankan 25 Desember 2026 di Linux tanpa kartu grafis (Vulkan perangkat lunak), Godot 4.8 .NET.

| Pemeriksaan | Hasil |
|---|---|
| `dotnet test tools/CoreTests` | **129 lulus, 0 gagal**: 121 tes aturan dan 8 trayek penuh (T17) |
| Game berjalan di Godot | Dilihat lewat gambar: menu, kamera sopir, kamera belakang, menengok, cek spion, senja, malam, hujan, tegak dan mendatar |
| Halaman menu | 13 halaman dilihat pada 540×1170 dan 1280×590, lima yang terpadat juga pada 720×1280 |
| Sentuhan | Dikirim sebagai kejadian sentuh: Pengaturan, Hujan, Selesai, Mulai narik, lalu pedal gas ditahan. Angkot mencapai 30 km/jam dan pilihan tersimpan |
| APK debug arm64 | Jadi, 204 MB, tanda tangan sah, izin hanya getar, Android 7 ke atas |
| Emulator Android 11 (x86_64, tanpa akselerasi) | APK terpasang. Dengan sentuhan: menu utama, Mulai narik, gas sampai 29 km/jam, jeda, menu utama, lalu keluar dengan tombol kembali. Tanpa crash, RAM sekitar 500 MB. Terlalu lambat untuk mengukur kelancaran |
| Uji di HP | **Belum dilakukan**. Belum ada angka fps atau RAM |

| ID | Kriteria | Tes aturan | Di Godot |
|---|---|---|---|
| T01 | Dunia terbuka, aset valid | tidak berlaku | Dilihat, tanpa galat |
| T02 | Setir dan gas bersamaan, POV bawaan, kamera belakang | Lulus | Dilihat |
| T03 | Penumpang ke-10 diterima, ke-11 ditolak | Lulus | Penumpang terlihat di kursi |
| T04 | Pintu, larangan jalan saat terbuka, bayar sekali | Lulus | Belum dicoba dengan sentuhan |
| T05 | Peta, halte, dan garis rute konsisten | Lulus | Dilihat |
| T06 | Garis henti merah, hijau tetap memberi jalan | Lulus | Belum dilihat |
| T07 | Sein kiri dan kanan, sein bukan jaminan aman | Lulus | Belum dilihat |
| T08 | Benturan dua arah, tanpa hitungan ganda | Lulus | Penyok belum dilihat |
| T09 | Inspeksi, derek, bengkel menagih sekali | Lulus | Belum dicoba |
| T10 | Konsumsi, peringatan, cadangan, mesin mati | Lulus | Bar dan jarum dilihat |
| T11 | Isi bensin hanya dengan syarat lengkap | Lulus | Halaman SPBU dilihat |
| T12 | Hari kerja, libur, akhir pekan, dan hujan berbeda | Lulus | Hujan dilihat |
| T13 | Teguran sekali per kejadian | Lulus | Belum dicoba |
| T14 | Snapshot demo dan buku kas cocok | Lulus | Halaman Keuangan dilihat |
| T15 | Simpan dan muat menjaga semua keadaan | Lulus | Pengaturan tersimpan. Simpanan di HP belum dicoba |
| T16 | 360×640 sampai layar panjang, kontrol minimal 48 dp | Lulus | Dilihat |
| T17 | APK terpasang dan satu perjalanan di HP | 8 perjalanan otomatis lulus | **Belum diuji di HP** |
| T18 | CI, log, dan APK | Workflow `ci.yml` | Hasilnya di tab Actions |

## Yang perlu dicoba di HP

1. Pasang APK, buka, lalu pilih **Mulai narik**.
2. Catat model HP, dan apakah mutu Normal terasa lancar. Kalau berat, pilih **Pengaturan > Gambar > Hemat 30**.
3. Putar HP ke mendatar, geser jari untuk menengok, lalu coba **Geser + miring** di Pengaturan.
4. Angka rinci: `adb shell dumpsys gfxinfo com.habilabdillah.getontheangkot` dan `adb shell dumpsys meminfo com.habilabdillah.getontheangkot`.

## Batas yang diketahui

- Hanya satu arah, Baranangsiang ke Bubulak. Hanya SPBU Sindang Barang Loji yang bisa dimasuki, dua SPBU lain ada di seberang jalan.
- Satu rit sekitar 35 sampai 40 menit bila semua halte dilayani. Permainan bisa disimpan di tengah jalan.
- Jalan digambar lurus, jadi tikungan aslinya tidak dimainkan.
- Belum ada suara.
- Batas kecepatan, jarak, harga, dan pola keramaian adalah angka keseimbangan game.
- Trayek, kapasitas, dan aturan perlu dikonfirmasi ke Dishub sebelum rilis publik.
