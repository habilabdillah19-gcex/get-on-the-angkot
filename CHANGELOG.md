# Perubahan

## 0.10.3 (29 Desember 2026)

- Tombol putar layar di garasi (di kiri roda gigi) dan "Layar mendatar" di halaman jeda, untuk HP yang tidak berputar sendiri.
- Layar lebih mudah berputar: cukup dimiringkan 50 derajat, dan HP boleh dipegang lebih rebah.
- Perbaikan: diputar langsung dari satu sisi ke sisi lain, layar bisa bolak-balik sendiri di Android.
- 203 tes aturan.

## 0.10.2 (27 Desember 2026)

- Perbaikan: saat pertama kali mulai narik, jalan dan kendaraan sempat kosong sesaat. Sekarang jalan disiapkan di balik layar pemuatan.
- Perbaikan: angkot belum tampil pada gambar pertama di garasi.
- Pengujian baru: sopir uji yang menekan tombol sembarangan, menutup lalu membuka game, dan memeriksa keadaan permainan terus-menerus. 202 tes aturan.

## 0.10.1 (26 Desember 2026)

- Tulisan dan bar HUD diberi bayangan halus supaya terbaca di depan langit terang.
- HUD selebar layar: garis trayek dari tepi ke tepi, dan penumpang, kesabaran, bensin, serta kondisi berjajar dalam satu baris. Tekanan jalan, setoran, dan persaingan ada di baris kedua dengan kolom yang sama. Tombol kamera turun sedikit.
- Perbaikan: garasi menjadi gelap saat angkot diputar sampai menghadap kamera, karena kamera menembus dinding.
- Perbaikan: kata-kata di garasi melompat sedikit di akhir geserannya.
- Epilog di terminal akhir tidak lagi terhalang spion.
- Alat reels di `tools/Showcase` untuk trayek 07: 120 detik, dengan HP mendatar dan suara mesin dari game.
- 194 tes aturan.

## 0.10.0 (26 Desember 2026)

- Trayek 07 bisa dipilih di garasi, di bagian Trayek: Terminal Merdeka ke Ciparigi, 8,4 km. Jalan, simpang, bangunan, dan nama tempat diambil dari OpenStreetMap. Angkotnya hijau-putih, dengan nomor dan spanduk 07.
- Uang, angkot, dan level tetap saat pindah trayek. Pindah hanya bisa sebelum rit dimulai. Trayek terakhir ikut tersimpan.
- Tampilan v0.9.0 berlaku di seluruh trayek 03, dan juga di trayek 07.
- Perbaikan di kedua trayek: kendaraan yang sedang melewati angkot di halte tidak lagi menyerempet saat pintu ditutup.
- Peta trayek yang tinggi menyisakan tempat untuk daftar halte dan tombol.
- Penyederhanaan: jalan layang di Jl. RE. Martadinata digambar rata, dengan tanah di sampingnya lebih rendah. Jalur 07 mengikuti daftar trayek yang tersedia di internet dan perlu dikonfirmasi ke Dishub.
- 194 tes aturan.

## 0.9.0 (26 Desember 2026)

Tampilan lebih nyata, dinilai di Jl. Pajajaran. Cahaya, cat, dan aspal berlaku di seluruh trayek.

- Angkot dan mobil lain memakai cat yang berkarat, terkelupas, pudar di atap, dan berdebu di bawah.
- Aspal bertambal dan retak, dengan pasir di tepi dan marka yang aus.
- Matahari sore dari kiri belakang, bayangan pohon melintang di jalan, udara berdebu keemasan, dan malam yang sedikit lebih terang.
- Deru mesin mengikuti pedal gas, gigi, dan beban. Bisa dimatikan di Pengaturan. Suaranya dihitung dengan skrip, bukan rekaman.
- Asap knalpot dari angkot sendiri dan angkot tua di sekitar, lebih tebal saat gas ditekan.
- Wajah lebih hidup: berkedip, bibir bergerak saat bicara, gigi terlihat, dan setiap orang punya raut sendiri. Marah, takut, dan senang lebih jelas.
- HUD lebih kecil, kamera belakang lebih tinggi. Daerah sentuh tombol tidak berubah.
- 169 tes aturan.

## 0.8.1 (25 Desember 2026)

Perbaikan bug di v0.8.0:

- Di jalan satu lajur, kendaraan di belakang sekarang bergeser sedikit dan melewati angkot yang ngetem di tepi. Sebelumnya mereka terjebak di belakangnya selama angkot berdiri. Kendaraan yang sedang di samping angkot meneruskan jalannya dulu, juga saat pintu ditutup.
- Ngetem di halte membuat jalan marah lebih lambat daripada ngetem di pinggir jalan. Sebelumnya sama cepatnya.
- Penumpang yang turun karena marah sebelum sampai tujuan tidak membayar. Sebelumnya mereka tetap membayar penuh.
- Lama ngetem ikut tersimpan. Sebelumnya menutup lalu membuka game mengulangnya dari nol.
- 165 tes aturan.

## 0.8.0 (25 Desember 2026)

- Ngetem: buka pintu dan tunggu, calon penumpang berdatangan dari sekitar. Tombol **Panggil** membuat mereka lebih cepat datang. Layar menghitung lamanya.
- Makin lama ngetem, makin cepat kesabaran isi angkot turun, sampai ada yang memilih turun. Kendaraan di belakang mengklakson makin sering. Di luar halte klakson datang lebih cepat, pengguna jalan lain menegur, dan teguran Dishub datang setelah 25 detik. Di halte setelah 60 detik.
- Hitung mundur di tengah atas: 15 menit untuk setiap tahap, yaitu sampai Taman Topi, Sindang Barang Loji, dan Terminal Bubulak. Sisa waktu dibawa ke tahap berikutnya. Kalau tiba terlambat, level tidak naik.
- Penghargaan di akhir rit: predikat dari Sopir tembak sampai Legenda 03, poin sampai 100, tujuh stiker prestasi, rekor, dan bonus uang untuk rit yang bagus.
- Hujan acak: 4 dari setiap 10 rit kena hujan, sepanjang jalan atau satu sampai tiga tempat saja. Saat hujan calon penumpang kurang dari setengah dan jalan licin. Pilihan cuaca di Pengaturan tetap berlaku.
- 160 tes aturan.

## 0.7.0 (25 Desember 2026)

- Garasi, armada, trayek, keuangan, dan karier menjadi satu halaman: angkot 3D di garasi dengan tulisan di sekelilingnya. Kamera bergerak ke bagian yang dipilih, angkot bisa diputar dengan jari.
- Pengaturan tampil di atas dasbor. Setir, pandangan, dan goyangan langsung bereaksi saat pilihannya diubah.
- Level 1 sampai 20 melawan sopir angkot lain. Naik level bila penumpang yang naik lebih banyak daripada yang diangkut sopir lain dalam satu rit. Yang berubah: jumlah saingan (1 sampai 5), kecepatan mereka merebut penumpang, kepadatan jalan, jumlah orang di pinggir jalan, kesediaan memberi jalan, kesabaran pengendara di belakang, dan mobil parkir di jalan sempit.
- Berhenti di mana saja di tepi kiri. Ada orang yang menunggu di luar halte, dan penumpang yang berseru "Kiri, Bang!". Risikonya: tanpa sein kiri kendaraan di belakang kaget, dan berhenti di dekat halte, simpang, atau zebra cross dicatat Dishub.
- Prolog di Terminal Baranangsiang dan epilog di Terminal Bubulak, dalam gerak lambat. Bisa dilewati dengan ketukan.
- Kedua terminal lebih lengkap: gedung, papan trayek 03, loket, bangku, dan bus antarkota di Baranangsiang. Layar menyebut bangunan di kiri atau kanan jalan.
- Sopir berganti rupa: topi, kumis, handuk di leher, dan sepatu. Semua orang di jalan bersepatu.
- Penyeberang yang lama menunggu diberi jalan, dan berjalan memutar kendaraan yang berhenti di zebra cross. Macet yang tidak pernah lepas di simpang sudah diperbaiki.
- Rem dari bengkel sekarang juga terasa saat kondisi angkot 100%.
- 143 tes aturan.

## 0.6.0 (25 Desember 2026)

- Pindah dari Unity ke Godot 4.8 dengan C#. Tidak ada lisensi berbayar, akun, atau secret GitHub yang diperlukan. Aturan game tetap sama.
- APK debug pertama, dibuat dengan Godot dan di GitHub Actions.
- Menu utama dengan angkot 3D di halte: Beranda, Garasi, Trayek, Keuangan, Armada, Karier, dan Pengaturan.
- Halaman Pengaturan: mutu gambar, cuaca, posisi layar, tangan kanan atau kidal, kepekaan setir, cara menengok, goyangan, getaran, mulai dari awal, kebijakan privasi, tentang, serta kredit dan lisensi.
- Hujan mengubah langit, cahaya, kabut, dan aspal basah.
- Spion menampilkan jalan di belakang.
- Ikon aplikasi.

## 0.5.0 (25 Desember 2026)

- Menengok kiri dan kanan di kamera sopir: geser jari di bagian layar yang kosong, atau miringkan HP bila dipilih di halaman jeda. Kepala kembali ke depan sendiri.
- Posisi HP dikenali dari sensor gravitasi. Layar mengikuti HP tegak atau mendatar, dengan tata letak kendali sendiri untuk layar mendatar. Bisa dikunci di halaman jeda.
- Batas kecepatan 50 km/jam, dan 30 km/jam di dekat sekolah. Ngebut, belok kasar, dan rem mendadak membuat penumpang takut lalu marah.
- Setelah benturan sopir bisa turun, meminta maaf, lalu membayar atau menolak ganti rugi. Serempetan ringan bisa selesai dengan minta maaf. Pergi begitu saja dihitung tabrak lari.
- Benturan di jalur lawan selalu salah pemain dan ganti ruginya dua kali.
- Penyeberang yang tersentuh pelan ditolong dulu. Benturan keras memanggil bantuan dan mengakhiri hari. Tidak ada gambar luka.
- Klakson: motor menepi, penyeberang mempercepat langkah atau menunggu, calon penumpang di halte menoleh, dan klakson berlebihan membuat orang marah.
- Wajah penumpang: senang, biasa, takut, marah, terlihat saat cek spion dan sebagai ikon di samping kesabaran.
- Pejalan kaki di kedua trotoar sepanjang trayek.
- Pemandangan lebih rinci: daun, retak dan tambalan aspal, tutup saluran, noda tembok, jendela dan pipa di sisi ruko, motor parkir, papan toko, galon, dan bangku.
- 129 tes aturan.

## 0.4.0 (25 Desember 2026)

- Satu trayek 03 penuh dari Terminal Baranangsiang ke Terminal Bubulak, 8,8 km dengan skala 1:1: Pajajaran, Otista, Juanda, Kapten Muslihat, Veteran, Gunung Batu, Sindang Barang, Laladon. Letak simpang, zebra cross, lampu lalu lintas, rel, jembatan, dan 960 gedung mengikuti OpenStreetMap.
- Jalan digambar lurus. Simpang tetap ada pada jarak sebenarnya, dan bentuk jalan yang berkelok terlihat di halaman peta.
- Tugu Kujang, pagar Kebun Raya, Lawang Suryakencana, Istana Bogor, Balai Kota, Katedral, Alun-alun, JPO stasiun, Jembatan Merah, dan kedua terminal.
- Penyeberang jalan di sepanjang trayek: menunggu di tepi, mengangkat tangan, lalu menyeberang. Kendaraan lain memberi jalan.
- Cek spion membuat sopir menoleh penuh ke belakang, lalu kembali melihat ke depan.
- Setir, gas, dan rem berupa ikon saja, tanpa lingkaran tombol dan tulisan.
- Pengemudi lain tidak lagi saling mengunci saat dua lajur menyatu.
- Ganti nama scene menjadi `Trayek03`.
- 98 tes aturan.

## 0.3.0 (24 Desember 2026)

- Project Unity 6.3 dengan URP: satu segmen Kapten Muslihat yang dirancang untuk bisa dimainkan utuh.
- Angkot dengan kabin, jarum analog, setir, pintu geser, spion, lampu, dan penyok di empat sisi.
- Lalu lintas, penyeberang, penumpang, lampu lalu lintas, bensin, SPBU Veteran, buku kas, teguran, kalender, cuaca, dan simpanan.
- Kamera sopir dan belakang, HUD tanpa kartu, peta dari data yang sama dengan jalan.
- Angkot berwarna hijau dan biru seperti trayek 03 di Bogor, dengan plat kuning, nomor trayek di atap, dan spanduk.
- Status sopir berupa bar: penumpang, kesabaran, bensin, kondisi angkot, tekanan jalan, dan setoran.
- Tombol mundur berupa huruf R, menyala saat gigi mundur masuk.
- Jalan padat sejak awal rit, truk, angkot lain, dan motor yang menyelip di sela lajur. JPO di depan stasiun.
- Tombol menyala saat ditekan, termasuk kamera, jeda, dan aksi. Bayangan tepi layar menutup area status bar.
- Jalan memakai letak sebenarnya: rel, JPO, Alun-alun, simpang, dan 20 gedung di kedua sisi (Taman Topi Square, RS Bhayangkara, Polresta, Klinik Melania, Budi Mulia, Gereja Katedral, Perpustakaan, dan lain-lain).
- Menyalip lewat jalur lawan, petugas Satpol PP yang menyuruh jalan, dan sopir lain yang marah dari jendela.
- Kendaraan masuk dan keluar jauh dari pandangan, tidak lagi hilang di depan pemain. Semua plat berawalan F.
- Huruf HUD lebih kecil, setir lebih berputar, bodi angkot dan daun pohon lebih alami.
- Alat video reels 60 detik di `tools/Showcase`: satu permainan yang dikendalikan lewat `TouchRouter`, ditampilkan di layar HP.
- 102 tes aturan, tes EditMode dan PlayMode, dan workflow APK.
- Nama produk menjadi Get On The Angkot.

## 0.2.1

- Handover: model Blender, starter C#, data, dan video konsep. Disimpan di `docs/handover/v0.2.1`.
