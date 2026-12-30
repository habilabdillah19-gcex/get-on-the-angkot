# ANGKOT — Bogor City Transit
## Unified Game Design & Technical Handover
**Dokumen:** v0.2.1 · 24 Desember 2026  
**Platform:** Android portrait 9:16 · offline-first  
**Target berikutnya:** v0.3.0 playable vertical slice, Unity + URP + C#  
**Status saat ini:** aset Blender/FBX, starter C#, JSON, dokumentasi dan video konsep tersedia. Belum merupakan Unity project lengkap atau APK teruji.

## 1. Visi permainan
Simulator pekerjaan sopir angkot harian. Pemain mengejar setoran dengan mengantar penumpang secara aman, efisien, sopan dan sesuai aturan. Daya tarik berasal dari realisme lalu lintas Bogor, keputusan operasional, manajemen waktu serta uang. Bukan game balap atau tabrak-tabrakan. Keselamatan, pelayanan dan margin usaha adalah tiga ukuran keberhasilan.

**Loop:** pilih trayek dan shift → cek kendaraan/bensin → cari penumpang → jemput → perjalanan → antar dan terima tarif → kelola fuel, kepatuhan, kesabaran, perbaikan → kembali depot → rekap setoran/laba → naik kelas usaha.

## 2. Scenery, trayek, dan skala
| Komponen | Baseline |
|---|---|
| Trayek pertama | 03, Bubulak–Baranangsiang (arah menuju Baranangsiang) |
| Latar demo | Jalan Kapten Muslihat, Stasiun Bogor, Alun-alun |
| Pengecualian | Tidak memakai Tugu Kujang dan Botani Square untuk ANGKOT |
| Waktu | Senja ke malam, pukul game 17:35–19:07 pada demo |
| Scope awal | Satu segmen 3D lokal, dua halte latihan A/B, titik BBM C, lampu lalu lintas |
| Target jangka panjang | Trayek penuh, dua arah, kemudian trayek lain dan kota Bogor dengan streaming chunk |

Geometri v0.2.1 adalah scene 3D asli yang terinspirasi distrik stasiun, bukan pengukuran aktual. Referensi publik mendukung identitas trayek, tetapi operasi terkini dan arah perjalanan perlu dikonfirmasi kepada Dishub; jangan mengklaim semua halte, posisi SPBU dan jalan telah disurvei. `scene_map.json` menggunakan unit lokal Blender XY, bukan koordinat GPS. Saat impor ke Unity, dokumentasikan transform XY→XZ, skala, origin dan handedness. Peta mini harus dibangun dari koordinat/road graph yang sama, dengan transform pemain sebagai sumber posisi.

## 3. Kendaraan dan kamera
- Model angkot hijau Bogor, right-hand drive; roda dan pintu dapat bergerak, kursi/seat anchors, setir tangan sopir, spion, instrument cluster analog dengan jarum dan indikator sungguhan.
- First-person driver-eye utama; pandangan windshield dan dashboard sesuai perspektif mata. Rear chase dengan follow spring/collision camera dapat dipilih. Opsional glance kabin dan eksterior; tidak memaksa pengguna berpindah POV.
- Steering, akselerasi, brake, horn, sein kiri/kanan, ganti kamera, pintu kontekstual. Input multitouch: steer sekaligus gas/rem, bukan event tunggal. Cegah stuck input saat pause/focus lost, dukung left-hand layout opsional.
- Lampu sein berkedip di dashboard/HUD dan mesh exterior, auto-cancel sesudah belok. Lampu rem, headlight dan night lighting sinkron dengan state.
- Kecepatan, kondisi dan konsumsi bahan bakar berasal dari simulasi, bukan angka dekoratif.

## 4. Sistem penumpang
Entity: `id`, `originStopId`, `destinationStopId`, `fareRp`, `patience`, `waitSeconds`, `seatIndex`, `state`, `paid`. 

FSM: Waiting → Hailing → Approaching → Boarding → Seated → ReadyToAlight → Alighting → Completed; alternatif Abandoned. Permintaan boarding memerlukan valid stop, kecepatan nol, pintu terbuka dan kursi kosong. Reservasi seat selama animasi; commit manifest setelah animasi selesai. Pembayaran satu kali pada penyelesaian trip; id transaksi unik. Jangan teleport NPC. Bila penuh, pelanggan berikutnya ditolak secara wajar. Kapasitas 10 adalah fixture demo; verifikasi kapasitas berizin kelak. Pengemudi tidak dihitung.

Kesabaran penumpang dipengaruhi waktu, rute, ngetem, kualitas mengemudi, kemacetan dan gangguan. Mereka mengeluh, batal menunggu, atau minta turun pada titik aman; tidak perlu dialog berlebihan. NPC lalu lintas mempunyai meter road pressure sendiri, bukan meter kesabaran yang sama. Klakson singkat untuk peringatan; cooldown default 2 detik. Spam klakson/menutup lajur menurunkan reputasi.

## 5. Lalu lintas, benturan, kepatuhan
- Berkendara kiri; lalu lintas mobil, motor, angkot lain, pedestrian, lampu lalu lintas, marka, stop line dan yield pada titik konflik. FSM NPC: cruise, follow, yield, brake, wait, resume.
- Manuver samping aman apabila arah sein sesuai, pengemudi memeriksa spion/clearance, jarak tersedia dan memberi prioritas. Sein memberi informasi intent pada NPC, bukan shield. Tanpa/telat sein meningkatkan risiko, tidak deterministik menjadi tabrakan.
- Hanya actual physics contact di atas ambang dengan episode ID unik menghasilkan collision event. Parameter prototype: zona Front/Left/Right/Rear, delta speed, sumber kontak dan apakah manuver pemain tidak aman. Starter C# contoh ambang 0.8 m/s dan damage ceil(delta speed × 6), semua balance simulasi.
- Player dapat menabrak NPC kendaraan, dan NPC dapat menabrak Player. Benturan menghasilkan shake singkat, suara jika aset berlisensi tersedia, penyok/shape deformation, scratch overlay, kondisi menurun, biaya repair perkiraan; visual bertahan sampai perbaikan. Jangan ganda mengurangi kondisi pada OnCollisionStay.
- Hentikan perjalanan untuk inspeksi; tidak boleh mengemudi bila kendaraan tidak layak; towing/recovery aman. Pejalan kaki: stop/fail aman, tanpa gore, tidak ada poin untuk mencederai.
- Validasi merah sebelum stop line; hijau tidak menghapus kewajiban yield. Interlock pintu terbuka/mobil bergerak; penumpang hanya naik turun sesuai titik yang diizinkan. Ngetem, menyimpang trayek, melebihi kapasitas, parkir menghalangi arus, pelanggaran aturan operasional → teguran/relokasi, penurunan reputasi, inspeksi sesuai instansi yang relevan.
- Basis referensi: Perda Kota Bogor 8/2023 tentang Transportasi (dokumen baseline menunjuk Pasal 77/79) dan UU 22/2009 (termasuk Pasal 112 mengenai sinyal/manuver). Verifikasi pasal, status berlaku dan aturan teknis Dishub sebelum rilis. Jangan memakai nominal denda rekaan seolah sanksi resmi.

## 6. Bahan bakar dan SPBU
Fuel model contoh: `usedLiters = distanceKm / 7 × congestionMultiplier + idleMinutes × 0.02`; sesuaikan hasil profiling/balancing. Consumption tidak boleh negatif dan update hanya saat mesin benar-benar beroperasi. Fuel awal 1.7 L, tangki 35 L, warning ≤1.4 L, reserve 0.5 L, ekonomi nominal 7 km/L. Jangkauan = sisa liter × km/L efektif; jarak aman = max(0, sisa-reserve) × km/L efektif. Gunakan route-network distance, bukan garis lurus.

| SPBU referensi | Nomor | Lokasi dalam data | Jarak demo | Status prototype |
|---|---|---|---:|---|
| Veteran | 34.16115 | Jl. Veteran No. 62A, Kebon Kelapa | 0.4 km | C, dimodelkan |
| Pajajaran | 34.16108 | Jl. Pajajaran | 3.2 km | Data referensi |
| Sindang Barang | 34.16110 | Jl. Raya Sindang Barang | 4.8 km | Data referensi |

Registry ESDM TW I 2025 menjadi sumber nama/referensi; jarak contoh, jam buka dan ketersediaan bukan data live. Hanya SPBU C telah dimodelkan; jadikan C interaktif pada vertical slice. Pilihan lain ditandai belum dimodelkan hingga terhubung graf. Untuk rilis lanjut, semua SPBU harus benar-benar bisa dituju melalui jalur yang valid.

Refuel flow: warning → buka peta/route strip → pilih SPBU feasible dan detour → antre → parkir → mesin mati → pilih liter → validasi cash, tank capacity dan identitas SPBU → debit sekali → tambah fuel → struk → start engine → lanjut. Fuel = 0 mematikan mesin dan memerlukan bantuan aman; tidak teleport atau refuel di jalan. Antrean, harga simulasi, keterlambatan dan detour menambah trade-off.

## 7. Kalender, demand, difficulty
| Situasi | Implikasi gameplay |
|---|---|
| Hari kerja 06–09 | Ramai komuter, antrean, tekanan jadwal |
| Hari kerja 11–13 | Ramai sedang, demand area sekolah/kantor |
| Hari kerja 16–19 | Pulang kerja, stasiun padat, macet senja |
| Akhir pekan/tanggal merah | Demand rekreasi/stasiun, pola puncak berbeda |
| Hujan | Demand tertentu naik, visibilitas/grip berkurang |
| Malam | Penerangan, visibilitas, demand berubah, biaya operasional |
| Event/kereta tiba | Lonjakan NPC di spot spesifik |

Contoh multiplier JSON: weekend-station 1.5, hari libur 1.2, hujan 1.3. Bukan statistik nyata; kalibrasi terhadap playtest. Hari libur menggunakan kalender versioned per tahun, tidak hardcode status tanggal yang belum diverifikasi. Difficulty menaikkan keramaian, variabilitas, tekanan setoran, keterbatasan fuel, waktu tunggu, kondisi kendaraan dan kompleksitas trayek secara adil, bukan memaksa kecelakaan.

## 8. Ekonomi dan kemajuan
Pisahkan: cash balance, fare revenue, fuel expense, repair expense yang benar-benar dibayar, sewa/setoran yang dibayar, estimasi repair outstanding, target setoran, net profit. 
- Cash akhir = cash awal + uang masuk - uang keluar (jangan mengurangi perkiraan biaya repair sebelum transaksi).
- Net usaha = revenue - BBM - repair dibayar - biaya operasional lainnya - kewajiban setoran/sewa yang relevan; hindari menghitung setoran dua kali. Definisikan kontrak pengemudi/pemilik.
- Target setoran demo Rp80.000 dihitung dari fare revenue (sesuai starter `RemainingSetoran`), bukan kas atau profit. Mode produksi dapat dikonfigurasi.
- BEP operasional contoh: ceil(biaya usaha ÷ margin kontribusi per penumpang), valid hanya bila margin positif. Gunakan ledger dan laporan shift.
- Progression: sewa angkot → beli sendiri → perbaikan/upgrade → angkot lebih baik → armada dan manajemen sopir; upgrade tidak menghapus kewajiban aturan.

**Snapshot rekonsiliasi demo 45 detik:** kas awal Rp60.000; 9 penumpang + 1 naik = 10; 2 turun × Rp5.000 = Rp10.000 revenue; isi 3 L × Rp10.000 = Rp30.000; cash akhir Rp40.000; 8 penumpang tersisa; target Rp80.000, sisa Rp70.000. Kondisi 100→88→70%, repair estimasi Rp30.000 belum dibayar. Semua nilai buatan untuk balancing, bukan tarif/harga aktual.

## 9. UI/UX — desain terkunci
**Portrait 9:16, immersive, minim overlay, bukan dashboard.** Utamakan sudut pandang dunia 3D, kendaraan dan jalan. Palet berbeda dari KOLING:

| Token | Hex | Pemakaian |
|---|---|---|
| Ivory | #FBF7E5 | Teks utama |
| Citrus | #C2EB5D | Nominal positif/indikator aktif |
| Amber | #FFD064 | Fuel rendah, warning, indikator sein |
| Red | #FF6B5D | Bahaya, pelanggaran, kondisi kritis |
| Charcoal | #242627 | Detail fisik/aksen |
| Graphite | #111315 | Interior, menu non-driving |

**Tanpa kartu latar, tanpa kotak teks, tanpa stroke/border hitam pada huruf atau angka.** Kontrol bundar dengan ring transparan tipis diperbolehkan. Pakai font sans yang humanis, tabular figures untuk uang/jam/fuel, contrast/color hierarchy dan penempatan di area visual yang tenang. Adaptasikan safe area cutout. Hindari overglow, gradient dekoratif berlebih, copy generik dan HUD padat. Touch target minimal 48dp.

- Atas kiri: trayek 03, jam, kas, pendapatan/target setoran; route strip dengan stop/current progress.
- Atas kanan: pause, kamera, kapasitas, fuel dan kondisi; prioritas informasi dinamis.
- Bawah kiri: steer dan minimap; bawah kanan: gas/rem serta klakson. Sein kiri/kanan berdekatan tetapi mudah dibedakan. Pintu ketika berhenti.
- Overlay peristiwa: "Penumpang 10/10", "+Rp10.000", "Sein kanan", "Bensin 1,4 L", "Berhenti dan periksa kendaraan", "Lokasi dilarang ngetem". Teks langsung memudar, tidak menutup layar. Terpisah indikator impatience penumpang dan tekanan jalan.
- Map tap expand: permintaan penumpang/crowd hotspot, zona legal, arah dan progress trayek, lokasi SPBU, estimasi range. Marker dan jalan dari graph yang sama dengan scene. Jangan menampilkan simulasi sebagai GPS live.

## 10. Art, pencahayaan, performa
Senja peach dengan upper sky biru gelap, transisi malam gradual, lampu jalan dan toko hangat, real headlamps/stop lamps, windshield reflections terkontrol. Tingkatkan material interior (roughness, trim, analog gauge, wiper, tekstur jok, panel pintu) dan eksterior tanpa aset yang tidak berizin. Native 3D meshes, lighting URP, light baking, atlas, instancing, LOD dan occlusion culling, pooled traffic/pedestrian, batas agent adaptif, physics collision layers. Target 30–60 fps, bukan klaim hasil uji. Profil runtime pada perangkat target/menengah, ukur RAM, CPU/GPU, fps dan build size. Full map nanti menggunakan chunk/LOD, bukan load serentak.

## 11. Arsitektur & struktur repo
Starter ZIP:
```text
README.md
CLAUDE_PROMPT.md
docs/HANDOVER.md
docs/TRAYEK03_SENJA_COLLISION.md
data/{scene_map,scene_minimap_base,game_rules,fuel_stations}.json
blender/ANGKOT-Bogor-City-Transit.blend
blender/*.py
unity/Assets/Angkot3D/Models/AngkotBogorBlock.fbx
unity/Assets/Angkot3D/Scripts/AngkotState.cs
video3d/*.py
previews/*.png
```

Target organisasi Unity (rancangan, belum tersedia):
```text
unity/
  Assets/Angkot3D/
    Scenes/KaptenMuslihat.unity
    Models/ Materials/ Prefabs/ Data/
    Scripts/
      Core/       GameState, GameClock, SaveService
      Vehicle/    VehicleController, InputController, CameraController, TurnSignals, VehicleDamage
      NPC/        TrafficManager, PassengerController, PassengerManifest
      Routes/     RouteGraph, StopZone, SignalController, MapProjection
      Economy/    FareLedger, FuelTank, FuelStation, ShiftSummary
      Rules/      RuleEngine, Enforcement, SafetyInspection
      UI/         HudPresenter, MinimapPresenter, ControlSurface
    Tests/EditMode/ Tests/PlayMode/
  Packages/manifest.json
  ProjectSettings/ProjectVersion.txt
.github/workflows/android-build.yml
README.md
ANGKOT_HANDOVER.md
ANGKOT_CLAUDE_PROMPT.md
```
Pastikan single source of truth: state domain terpisah dari UI/scene, adapter Unity untuk fisika, event yang idempotent, replay seed untuk uji, validasi schema JSON dan migration save. Jangan menciptakan state UI palsu untuk video.

Data penting:
- Route: id, direction, version, provenance, graph nodes/edges, stop IDs, permitted status.
- Vehicle: id/model, capacity, speed, fuel, engine, door, signal, seatManifest, damage zones, condition.
- Collision: episodeId, time, zone, relative delta speed, actors, condition/repair deltas.
- Transaction: id, time, type, amountRp, passenger/station/repair reference.
- Demand: local date/time, weekday/holiday, weather, station event, stop demand.
- SavedShift: schemaVersion, vehicle, route, player transform, gameClock, ledger, NPC manifest, warnings, reputation, fuel, damage.

Audit starter `AngkotState.cs`: belum dihubungkan ke physics, visual, save, NPC, UI. Tambahkan validasi input non-finite, kontrol stopId dari collider/graph, transaksi idempotent, dedup peristiwa pelanggaran dan alighting atomic; pastikan tidak mengurangi fuel saat engine off; pisahkan ambang kondisi dan balance ke config.

## 12. Acceptance test — minimum playable
| ID | Pengujian | Kriteria lulus |
|---|---|---|
| T01 | Scene/build | Unity membuka scene, assets/prefab valid, tidak ada compile error |
| T02 | Input/kamera | Multi-touch steer+gas/rem; POV default, rear-chase toggle |
| T03 | Seat | Penumpang ke-10 diterima, ke-11 ditolak; jumlah & visual benar |
| T04 | Door & fare | Pintu hanya saat berhenti legal; tidak bisa jalan saat terbuka; pembayaran sekali |
| T05 | Route/map | Posisi, orientasi, simpang, A/B/C, signal dan route strip konsisten |
| T06 | Traffic | Berhenti sebelum stop line merah; hijau hanya bila aman |
| T07 | Signal | Kiri/kanan berkedip di exterior/HUD; cancel; sinyal bukan jaminan aman |
| T08 | Collision | Uji dua arah kontak, no-contact tidak merusak, episode dedup; mesh rusak bertahan |
| T09 | Inspection | Stop/inspeksi, kondisi parah tidak bisa lanjut; bengkel menagih sekali |
| T10 | Fuel | Jarak/idling mengurangi fuel, warning dan reserve; fuel nol engine mati |
| T11 | Refuel | C valid, engine off, berhenti, cash/tank cukup; harga/liter cocok ledger |
| T12 | Demand | Hari kerja, peak, tanggal merah, weekend, hujan memicu pola berbeda |
| T13 | Compliance | Peristiwa berulang tidak menggandakan teguran; authority sesuai aturan |
| T14 | Ledger | Snapshot demo dan seluruh transaksi rekonsiliasi; biaya estimasi tidak dibayar otomatis |
| T15 | Save | Reload menjaga kas, fuel, penumpang, kondisi, aturan dan progres |
| T16 | UI | 360×640 dan 1080×1920, Indonesian text tanpa kartu/border, safe area readable |
| T17 | Android | Debug APK install + launch + satu trip fisik; laporkan real device, fps, RAM |
| T18 | CI | Unit/PlayMode, build logs, versioned APK; jangan tandai PASS sebelum diuji |

## 13. Tahap rilis dan showcase
P0 audit repo + pin editor; P1 playable drive/route; P2 passenger/stop & money; P3 fuel/traffic/collision/camera/HUD; P4 save, mobile tuning, CI dan debug APK. Satu vertical slice lengkap lebih penting daripada full map kosong. Setelah lulus, tambah dua SPBU playable, rute terverifikasi, perluasan map, kalender, demand dan progression.

Storyboard Reels maksimal 45 detik (acuan demo, bukan skrip otomatis dalam game): 0–7s start POV senja; 7–13s jemput/pintu/sein; 13–18s benturan samping dan inspeksi; 18–25s rear chase, stop/lalu lintas, rear impact; 25–35s warning fuel dan pilihan SPBU, isi; 35–45s malam, dropoff/ledger/progres. Capture build nyata jika sudah tersedia. Fullscreen 1080×1920 dan S26-style presentation (label mockup bila bukan emulator nyata).

## 14. Sumber referensi dan caveat
- ZIP v0.2.1 yang diberikan pengguna sebagai aset dasar dan video showcase render.
- Trayek: https://moovitapp.com/index/id/Tranportasi_Umum-line-3-Jakarta-2044-900334-75217775-0 ; https://bogor24update.id/tarif-angkot-03-kota-bogor-bubulak-baranangsiang-lengkap-dengan-rutenya/
- Perda Kota Bogor 8/2023: https://peraturan.bpk.go.id/Details/292550/perda-kota-bogor-no-8-tahun-2023
- UU 22/2009: https://peraturan.bpk.go.id/Download/27961/UU%20Nomor%2022%20Tahun%202009.pdf
- Kawasan Stasiun: https://www.kotabogor.go.id/berita-detail/pemkot-bogor-perkuat-penataan-kawasan-dan-mobilitas-di-sekitar-stasiun-bogor
- Registry SPBU ESDM TW I 2025: https://migas.esdm.go.id/cms/uploads/informasi-publik/BU_hilir/minyak_tw12025/penyalur_bbm/f58c7c9cffe87428cce03351d8969464.pdf

Sumber di atas merupakan referensi desain yang sudah dipakai pada handover; sebelum produk publik, validasi status peraturan, rute, kapasitas, tarif, kondisi SPBU, hak penggunaan aset/peta/merek dan akurasi lokasi. Tidak ada klaim bahwa prototipe mengikuti seluruh kondisi aktual.
