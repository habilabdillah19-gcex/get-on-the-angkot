# Matriks uji v0.10.3

Dijalankan 25 sampai 29 Desember 2026 di Linux tanpa kartu grafis (Vulkan perangkat lunak), Godot 4.8 .NET.

| Pemeriksaan | Hasil |
|---|---|
| `dotnet test tools/CoreTests` | **203 lulus, 0 gagal**, termasuk trayek penuh 03 dan 07 (T17) |
| Sopir uji acak (`RandomPlayTests`) | 30 permainan, masing-masing 2 jam waktu game, di trayek 03 dan 07: menekan tombol sembarangan, menutup lalu membuka game. Tidak ada galat atau angkot yang tersangkut |
| Game berjalan di Godot | Dilihat lewat gambar: menu, kamera sopir, kamera belakang, menengok, cek spion, senja, malam, hujan, tegak dan mendatar |
| Halaman menu | Garasi (tujuh kata), Pengaturan, jeda, hasil rit, bensin, peta, tentang, dan kredit dilihat tegak (540×1170) atau mendatar (1170×540) |
| Sentuhan | Dikirim sebagai kejadian sentuh: Mulai narik di garasi, prolog mulai, ketukan melewati prolog, lalu tampilan mengemudi. Geser di garasi dan pembelian belum dicoba dengan sentuhan |
| Ngetem, hitung mundur, penghargaan, hujan | 22 tes aturan. Dilihat lewat gambar tegak dan mendatar |
| Prolog dan epilog | Dilihat lewat gambar pada detik 2 dan 5 (prolog) serta 1,5 dan 5,5 (epilog) |
| Keseimbangan level | Sopir uji memainkan 10 rit penuh pada level 1, 5, 10, 15, dan 20. Semua sampai di Bubulak. Ia menang di level 1 sampai 15. Sisa waktunya sekitar 12 menit di level 1 dan 3 sampai 8 menit di level 10. Di level 15 satu rit tepat waktu dan satu rit telat 42 detik. Di level 20 ia telat sekitar 2 menit dan kalah |
| APK debug arm64 | Jadi, 210 MB, tanda tangan sah, izin hanya getar, Android 7 ke atas |
| Emulator Android 11 (x86_64, tanpa akselerasi), v0.10.2 | Dengan sentuhan: garasi, pindah ke trayek 07, mulai narik, gas, rem, setir, jeda, dan HP mendatar. Simpanan dari v0.8.1 terbaca. Tanpa crash. Terlalu lambat untuk mengukur kelancaran |
| Emulator Android 11 (sama), v0.10.3 | Kunci rotasi menyala. Tombol putar di garasi, lalu mulai narik, gas, dan jeda dengan layar mendatar. "Layar tegak" dan "Layar mendatar" di halaman jeda. HP dibalik dari satu sisi ke sisi lain: layar berbalik sekali lalu diam. Tanpa crash |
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
| T17 | APK terpasang dan satu perjalanan di HP | Perjalanan otomatis lulus di trayek 03 dan 07 | **Belum diuji di HP** |
| T18 | CI, log, dan APK | Workflow `ci.yml` | Hasilnya di tab Actions |

## Yang perlu dicoba di HP

1. Pasang APK, buka, lalu pilih **Mulai narik**.
2. Catat model HP, dan apakah mutu Normal terasa lancar. Kalau berat, pilih **Pengaturan > Gambar > Hemat 30**.
3. Putar HP ke mendatar, geser jari untuk menengok, lalu coba **Geser + miring** di Pengaturan.
4. Angka rinci: `adb shell dumpsys gfxinfo com.habilabdillah.getontheangkot` dan `adb shell dumpsys meminfo com.habilabdillah.getontheangkot`.

## Batas yang diketahui

- Hanya satu arah, Baranangsiang ke Bubulak. Hanya SPBU Sindang Barang Loji yang bisa dimasuki, dua SPBU lain ada di seberang jalan.
- Satu rit sekitar 31 sampai 47 menit bila semua halte dilayani. Permainan bisa disimpan di tengah jalan.
- Jalan digambar lurus, jadi tikungan aslinya tidak dimainkan.
- Suara baru mesin angkot saja, dibuat dengan skrip dan belum didengarkan di HP. Klakson, jalan, dan orang belum bersuara.
- Batas kecepatan, jarak, harga, dan pola keramaian adalah angka keseimbangan game.
- Trayek, kapasitas, dan aturan perlu dikonfirmasi ke Dishub sebelum rilis publik.
