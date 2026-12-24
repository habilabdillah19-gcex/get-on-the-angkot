# MASTER PROMPT — ANGKOT: Bogor City Transit
**Baseline:** v0.2.1 (24 Desember 2026) → target implementasi v0.3.0 playable prototype Android.

Salin seluruh isi prompt ini ke Claude Code/Claude.ai setelah mengunggah atau mengekstrak `ANGKOT-03-SenjaMalam-v0.2.1-Handover.zip`. Simpan `ANGKOT_HANDOVER.md` di root repository.

---

## Peran dan tujuan
Bertindak sebagai lead Unity Android engineer, technical artist 3D, game designer, UI/UX designer, serta QA engineer. Bangun **ANGKOT: Bogor City Transit**, simulator sopir angkot yang imersif dan realistis, berbasis Android portrait 9:16. Bukan aplikasi dashboard, video interaktif, atau game 2D berkedok 3D. Fondasi desain adalah showcase v0.2.1 yang sudah disetujui, tetapi target berikutnya harus benar-benar dapat dimainkan.

Kerjakan dengan kode nyata, aset 3D, scene, prefab, tes dan dokumentasi. Jangan berhenti pada rencana atau pseudocode. Jangan mengklaim APK berjalan sebelum build dan tes benar-benar berhasil. Jangan overwrite pekerjaan yang masih ada di repository. Cek struktur, branch, git status, Unity ProjectVersion.txt, package manifest dan dependensi sebelum mulai. Jika belum tersedia project Unity, buat project Unity LTS yang kompatibel dengan URP dan Android Build Support; pin versi dan dependensi. Ikuti spesifikasi di ANGKOT_HANDOVER.md.

## Sumber yang wajib diperiksa
- README.md, CLAUDE_PROMPT.md, docs/HANDOVER.md, docs/TRAYEK03_SENJA_COLLISION.md.
- blender/ANGKOT-Bogor-City-Transit.blend dan skrip pembentuk aset.
- unity/Assets/Angkot3D/Models/AngkotBogorBlock.fbx.
- unity/Assets/Angkot3D/Scripts/AngkotState.cs (starter C# independen dari engine; audit, tes, dan wiring).
- data/scene_map.json, scene_minimap_base.json, game_rules.json, fuel_stations.json.
- previews/ dan video3d/ sebagai referensi visual. MP4 v0.2.1 adalah render konsep, bukan footage APK.
- Jika material Blender tidak ikut FBX, buat ulang material URP, bukan mengganti scene menjadi gambar statis. Periksa dan pertahankan mesh deformasi, pivot pintu, setir, roda, lampu, seat anchors dan kamera.

## Ruang lingkup iterasi pertama
1. Trayek 03 Bubulak–Baranangsiang, arah Bubulak menuju Baranangsiang. Bangun **satu segmen playable Kapten Muslihat/Stasiun Bogor/Alun-alun**, dua halte latihan, lampu lalu lintas, satu SPBU interaktif di scene plus dua referensi SPBU lain. Jalur lokal merupakan aproksimasi 3D, bukan data survei/GPS aktual. Perluasan full city dan verifikasi jalur terkini menjadi milestone berikutnya. Jangan pindahkan demo ke Tugu Kujang atau Botani Square.
2. Kendaraan angkot hijau yang khas Bogor, setir kanan, instrumen analog terbaca, jarum kecepatan/fuel dinamis, kaca, wiper, spion, ventilasi, pintu dan kursi fisik. First-person driver-eye default; rear chase dapat dipilih kapan saja, dengan transisi smooth. Kamera kabin opsional.
3. Implementasikan kendaraan 3D yang bisa dikendalikan: steer, gas, brake, klakson singkat dengan cooldown, sein kiri/kanan terpisah, pintu dan switch kamera. Sein menyala berkedip pada indikator HUD serta lampu kendaraan, auto-cancel setelah manuver. Lalu lintas kiri, prioritas jalan, stop line, lampu merah/hijau, pejalan kaki, mirror check, clearance dan yielding.
4. Angkot dapat menabrak dan ditabrak NPC jika terjadi kontak fisik (misalnya pindah lajur tanpa terlebih dahulu memberi sinyal, atau berhenti mendadak). Tanpa sein menaikkan risiko, **bukan otomatis tabrakan**; sein tidak menjamin aman. Simulasikan NPC braking, reaction time dan gap. Perlihatkan penyok/goresan area benturan, kondisi kendaraan, biaya estimasi perbaikan, stop/inspeksi dan bengkel. Tidak ada gore, hadiah untuk tabrakan, atau hukuman hukum yang direkayasa.
5. NPC penumpang aktif memanggil/menunggu angkot, berjalan naik-turun, mempunyai tujuan, tarif simulasi, kursi, waktu tunggu dan kesabaran. Kapasitas awal 10 (di luar sopir, parameter game, bukan kapasitas legal). Berhenti dan buka pintu pada lokasi yang diizinkan, tutup sebelum jalan. Penumpang membayar tepat sekali setelah tujuan tercapai, keluhan serta reputasi terpisah dari kemarahan pengguna jalan lain. NPC bereaksi terhadap klakson berlebihan, ngetem, salah trayek, tabrakan, kemacetan dan keterlambatan.
6. Fuel berjalan terus sesuai jarak, konsumsi idle dan kemacetan. Beri warning sebelum habis, estimasi jangkauan dan cadangan. SPBU Veteran, Pajajaran dan Sindang Barang tersedia sebagai data referensi; hanya Veteran/C dimodelkan pada scope pertama. Jangan menganggap dua lainnya sudah dapat dicapai secara fisik. Tambahkan biaya detour, antrean, waktu, delay penumpang. Pemain pilih liter, bayar, isi saat berhenti dan mesin mati. Fuel nol mematikan mesin; recovery aman, tidak teleport.
7. Kalender hari kerja, akhir pekan, hari libur/tanggal merah, jam masuk/pulang kerja, cuaca, kedatangan kereta dan kegiatan sekitar stasiun menentukan demand, lalu lintas, kesabaran dan keuntungan. Simulasi waktu senja menuju malam, lampu kota dan kendaraan benar-benar merespons.
8. Ekonomi nyata secara mekanik: kas, pemasukan tarif, ongkos bensin, servis/perbaikan, setoran/sewa, net profit, reputasi, angkot sewa → milik sendiri → upgrade → armada. Parameter harga, tarif, jarak, kapasitas dan denda harus ditandai simulasi. Tidak boleh mengklaim merupakan informasi resmi terkini.
9. Aturan Perda Kota Bogor dan aturan lalu lintas nasional sebagai referensi: cek dokumen resmi dan perubahan sebelum klaim pasal/nominal aktual. Modelkan teguran/relokasi/inspeksi sesuai kewenangan, larangan naik-turun di lokasi tidak sah, pintu terbuka ketika bergerak, ngetem menghambat, trayek, lampu lalu lintas. Tidak ada denda resmi fiktif.

## Visual dan UX yang tidak boleh diubah
- Portrait native, Android landscape tidak diperlukan; showcase 1080×1920 dengan emulator-style Galaxy S26 opsional hanya untuk presentasi.
- Main view adalah dunia 3D, bukan screenshot. Prioritaskan windshield, kedalaman, parallax dan gerak kendaraan NPC. Suasana Bogor senja peach–biru gelap hingga malam, lampu toko, jalan, headlamp, stoplamp dan refleksi seperti referensi.
- Palet HUD berbeda dari KOLING: graphite #111315, charcoal #242627, ivory #FBF7E5, citrus #C2EB5D, amber #FFD064, red #FF6B5D.
- **Tidak ada kartu/panel latar, border hitam, outline/stroke hitam pada huruf dan angka.** Gunakan teks mengambang tanpa kotak, kontras warna, posisi dan hierarki ukuran. Kontrol bulat transparan dengan ring tipis; bukan tombol default Android atau kartu web. Jangan tutupi jalan atau dashboard.
- Atas: trayek 03, waktu, route strip, progres, setoran, kas, penumpang, bensin. Informasi stok dan peringatan muncul sesuai konteks. Tombol sein kiri/kanan, gas/rem, klakson, setir dan kamera dekat jempol, ukuran sentuh minimal 48dp. Pintu hanya muncul saat relevan.
- Inset map dan scene **harus menggunakan graf/geometri yang sama**; posisi pemain dari transform, stop, persimpangan, arah kendaraan dan marker SPBU konsisten. Tap untuk memperbesar peta; spot demand terlihat; bedakan zona legal, kepadatan, halte, SPBU aktif vs referensi luar segmen. Tidak membuat arah/koordinat GPS palsu.
- Tidak mengarang suara, logo, atau aset berlisensi. Fitur audio gunakan aset yang telah diberikan/dilisensikan dengan benar; versi tanpa audio tetap playable.

## Urutan implementasi
A. Audit repo, impor model, scene bootstrap, unit scale, orientasi dan render URP. Buat satu playable scene, prefab PlayerAngkot, traffic, NPC, A/B/C, markers dan signal.
B. Wiring vehicle Rigidbody/mobil controller, input mobile multi-touch dan signal, kamera, traffic logic, stop line, collision callbacks & visual damage.
C. Passenger FSM dan seat manifest, legal stop & door interlock, destination payment, ledger, NPC reactions.
D. Fuel station & economy, calendar/demand, rule engine, HUD & map, save/load versioned.
E. EditMode dan PlayMode tests, profile pada Android, CI build debug APK. Jika Unity/license/Android SDK belum tersedia, catat blocker yang spesifik dan buat instruksi reproduksi; jangan mengaku sudah lulus.
F. Setelah prototype bisa dimainkan, rekam footage gameplay nyata 9:16, maksimal 45 detik. Render demo lama tetap dipisahkan dan dilabel konsep.

## Definition of done — jangan melewati tahap ini
- Scene Unity dapat dibuka; tidak ada missing references atau compile error.
- Simulasi input nyata, POV/rear camera, signal kiri/kanan terlihat dari dalam dan luar mobil; lampu merah dan zebra crossing berfungsi.
- NPC naik/turun terlihat, 10 penumpang diterima, penumpang ke-11 ditolak, tarif tidak dibayar ganda, pintu tidak bisa dibuka saat bergerak.
- Uji manuver aman/berbahaya dengan seed sama; tidak ada crash otomatis hanya karena sein off. Dua arah kontak menghasilkan kerusakan visual serta kondisi, stop/inspect, bengkel; tidak ada double count collision.
- Fuel warning, jarak vs reserve, transaksi 3 L, mesin mati saat pengisian dan saat fuel kosong; SPBU di luar scene ditandai belum tersedia.
- Ledger dan HUD cocok dengan state, peta cocok transform; simpan/muat mempertahankan data. Angka dan teks tidak punya border hitam.
- GitHub Actions menjalankan tes dan Android build pada runner yang sesuai; secrets bukan bagian repo. Publikasikan artefak debug APK dan laporan build apabila benar-benar berhasil.
- Uji satu perjalanan lengkap dari A ke B lalu C. Catat fps, RAM dan perangkat yang benar-benar diuji. Jangan mengklaim telah diuji pada S26 jika hanya menggunakan bingkai emulator showcase.
- Laporan akhir: apa yang diimplementasikan, path file, tes aktual dan hasilnya, batasan, cara build/install, prioritas berikutnya.

Gunakan `ANGKOT_HANDOVER.md` sebagai kontrak produk. Jika scope terlalu besar dalam satu iterasi, selesaikan vertical slice di atas dahulu dengan kode siap dikembangkan; jangan mengganti mekanik yang belum selesai dengan animasi preset yang dipasarkan sebagai game.
