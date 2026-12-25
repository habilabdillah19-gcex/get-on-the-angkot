using System;
using System.Collections.Generic;
using Godot;

namespace Angkot3D
{
    /// <summary>
    /// The main menu over the angkot at its stop: garage, route, money, fleet, career and settings. Everything shown is
    /// a number of the running game, and every button does something.
    /// </summary>
    public sealed partial class Pages
    {
        readonly struct Entry
        {
            public readonly string Name;
            public readonly Icon Icon;
            public readonly Action Page;
            public Entry(string name, Icon icon, Action page) { Name = name; Icon = icon; Page = page; }
        }

        Entry[] entries;
        Entry[] Entries
        {
            get
            {
                return entries ??= new[]
                {
                    new Entry("Beranda", Icon.Home, DrawHome), new Entry("Garasi", Icon.Garage, DrawGarage), new Entry("Trayek", Icon.Map, DrawMap), new Entry("Keuangan", Icon.Pay, DrawMoney),
                    new Entry("Armada", Icon.Fleet, DrawFleet), new Entry("Karier", Icon.Career, DrawCareer), new Entry("Pengaturan", Icon.Gear, DrawSettings)
                };
            }
        }

        /// <summary>The menu was opened, so the camera shows the angkot from outside.</summary>
        public bool AtHome { get { return open.Count > 0 && open[0] == DrawHome; } }
        bool AtPhase { get { return open.Count == 1 && open[0] == DrawPhase; } }

        public void Home()
        {
            Close();
            Show(DrawHome);
        }

#if TOOLS
        /// <summary>For checks of the picture: the pages of the menu, then those behind the settings and the ones of a trip.</summary>
        public void Jump(int entry)
        {
            Home();
            var more = new Action[] { DrawRestart, DrawPrivacy, DrawAbout, DrawCredits, DrawPause, DrawFuel, DrawEngineLicense };
            if (entry >= Entries.Length) Show(more[entry - Entries.Length]);
            else if (entry > 0) Show(Entries[entry].Page);
        }
#endif

        void DrawHome()
        {
            Shift s = source();
            pen.SideShade(sideways ? 330f : 300f, 0.85f);
            pen.EdgeShade(sideways ? 120f : 190f, true, 0.6f);
            pen.EdgeShade(sideways ? 130f : 260f, false, 0.7f);
            float x = 20f, top = sideways ? 14f : 24f;
            pen.Text("Get On The Angkot", x, top, 20f, Pen.Ivory, true);
            pen.Text("Trayek 03, Baranangsiang ke Bubulak", x, top + 26f, 10f, Pen.Citrus);

            // what today looks like
            float right = sideways ? layout.Across - 20f - Wide : x, y0 = sideways ? 200f : 78f;
            pen.Text(Shift.Money(s.Ledger.Cash), right, y0, 18f, Pen.Amber, true);
            pen.Text("Hari ke-" + s.Day + ", " + s.Clock.DayName + " " + s.Clock.Text + ", " + (s.Demand.Weather == Weather.Rain ? "hujan" : "cerah"), right, y0 + 25f, 10f, Pen.Ivory);
            float w = sideways ? Wide : 150f, y1 = y0 + 54f;
            Level("Kondisi", s.Damage.Condition + "%", s.Damage.Condition / 100f, s.Damage.Condition < 60 ? Pen.Red : Pen.Citrus, right, y1, sideways ? w / 2f - 8f : w);
            Level("Bensin", Shift.Liters(s.Fuel.Liters), s.Fuel.Liters / s.Rules.tankCapacityL, s.Fuel.Low ? Pen.Amber : Pen.Citrus, sideways ? right + w / 2f + 8f : right + 168f, y1, sideways ? w / 2f - 8f : w);

            float step = sideways ? 40f : 46f, list = sideways ? 62f : height - 100f - Entries.Length * step;
            for (int i = 0; i < Entries.Length; i++)
            {
                Entry e = Entries[i];
                float line = list + i * step;
                bool here = i == 0;
                Color c = here ? Pen.Citrus : Pen.Ivory;
                if (here) pen.Bar(new DpRect(8f, line + step / 2f - 11f, 3f, 22f), Pen.Citrus);
                pen.Picture(e.Icon, 32f, line + step / 2f, 20f, c);
                pen.Text(e.Name, 54f, line + step / 2f - 9.5f, 14f, c, true);
                if (!here) pressable.Add(new Button(new DpRect(0f, line, 200f, step), () => Show(e.Page)));
            }
            bool fresh = s.Ledger.Entries.Count == 0 && s.Car.Z <= s.Map.startZ + 1f;
            Pill(fresh ? "Mulai narik" : "Lanjutkan narik", new DpRect(sideways ? right : 28f, height - (sideways ? 66f : 80f), Wide, 50f), () => Leave(Resume), true);
        }

        /// <summary>A name, a figure and a bar below them.</summary>
        void Level(string name, string value, float share, Color color, float x, float top, float wide)
        {
            pen.Text(name, x, top, 9f, Pen.Ivory);
            pen.Text(value, x, top, 9f, Pen.Ivory, true, Align.Right, wide);
            pen.Bar(new DpRect(x, top + 15f, wide, 4f), Pen.Fade(Pen.Ivory, 0.28f));
            pen.Bar(new DpRect(x, top + 15f, Mathf.Max(4f, wide * Mathf.Clamp(share, 0f, 1f)), 4f), color);
        }

        void Meter(string name, string value, float share, Color color)
        {
            Level(name, value, share, color, side, y, Wide);
            y += 32f;
        }

        /// <summary>Something to buy. Says what is missing instead of doing nothing.</summary>
        void Offer(string name, Upgrade item)
        {
            Shift s = source();
            int price = Career.Price(item, s.Rules), missing = price - s.Ledger.Cash;
            bool has = s.Career.Has(item), locked = item == Upgrade.FleetAngkot && !s.Career.owned;
            pen.Text(name, side, y, 11f, Pen.Ivory, true);
            pen.Text(has ? "Terpasang" : Shift.Money(price), side, y, 11f, has ? Pen.Citrus : Pen.Amber, true, Align.Right, Wide);
            string note = has ? "" : locked ? "Beli angkot sendiri dulu" : missing > 0 ? "Uang kurang " + Shift.Money(missing) : "";
            if (note.Length > 0) pen.Text(note, side, y + 17f, 9f, Pen.Fade(Pen.Ivory, 0.7f));
            else if (!has)
            {
                Pill("Beli", new DpRect(side + Wide - 88f, y + 18f, 88f, 34f), () => s.Buy(item));
                y += 18f;
            }
            y += sideways ? 38f : 44f;
        }

        void DrawGarage()
        {
            Shift s = source();
            Begin("Garasi", s.Career.Title + ", uang " + Shift.Money(s.Ledger.Cash));
            Meter("Kondisi", s.Damage.Condition + "%", s.Damage.Condition / 100f, s.Damage.Condition < 60 ? Pen.Red : Pen.Citrus);
            Meter("Bensin", Shift.Liters(s.Fuel.Liters) + " dari " + Shift.Liters(s.Rules.tankCapacityL), s.Fuel.Liters / s.Rules.tankCapacityL, s.Fuel.Low ? Pen.Amber : Pen.Citrus);
            y += 6f;
            Offer("Rem lebih pakem", Upgrade.Brakes);
            Offer("Servis mesin, lebih irit", Upgrade.Engine);
            Offer("Jok lebih nyaman", Upgrade.Seats);
            Line(s.Damage.RepairEstimate > 0 ? "Perbaikan ditaksir " + Shift.Money(s.Damage.RepairEstimate) + ", dikerjakan di bengkel pada trayek." : "Bengkel dan SPBU ada di trayek, lihat halaman Trayek.", 9f, Pen.Fade(Pen.Ivory, 0.8f), 26f);
            Press(0, "Kembali", () => Return(), true);
        }

        void DrawFleet()
        {
            Shift s = source();
            Begin("Armada", s.Career.Title + ", uang " + Shift.Money(s.Ledger.Cash));
            Row("Angkot yang Anda bawa", s.Career.owned ? "milik sendiri" : "sewa", Pen.Ivory);
            Row("Angkot yang disewakan", s.Career.fleet + "", Pen.Ivory);
            Row("Setoran masuk per hari", Shift.Money(s.Career.fleet * s.Rules.setoranTargetRp), s.Career.fleet > 0 ? Pen.Citrus : Pen.Ivory);
            Row("Setoran keluar per hari", Shift.Money(s.Career.DailyRent(s.Rules)), s.Career.owned ? Pen.Citrus : Pen.Amber);
            y += 12f;
            Offer("Beli angkot sendiri", Upgrade.OwnAngkot);
            Offer("Tambah satu angkot", Upgrade.FleetAngkot);
            Press(0, "Kembali", () => Return(), true);
        }

        void DrawMoney()
        {
            Shift s = source();
            Begin("Keuangan", "Hari ke-" + s.Day + ", rit " + s.Rit);
            Costs(s.Ledger);
            Row("Target setoran", HudState.Setoran(s), Pen.Ivory);
            y = sideways ? 50f : y + 10f;
            float x = buttons, bottom = ButtonY(0) - 14f;
            pen.Text("Catatan terakhir", x, y, 11f, Pen.Citrus, true);
            y += 20f;
            IReadOnlyList<LedgerEntry> all = s.Ledger.Entries;
            if (all.Count == 0) pen.Text("Belum ada uang masuk atau keluar hari ini.", x, y, 9f, Pen.Ivory);
            for (int i = all.Count - 1; i >= 0 && y < bottom; i--, y += 16f)
            {
                pen.Text(all[i].time + "  " + Name(all[i].type), x, y, 9f, Pen.Ivory);
                pen.Text((all[i].amountRp < 0 ? "-" : "") + Shift.Money(Math.Abs(all[i].amountRp)), x, y, 9f, all[i].amountRp < 0 ? Pen.Amber : Pen.Citrus, true, Align.Right, Wide);
            }
            Press(0, "Kembali", () => Return(), true);
        }

        static string Name(EntryType t)
        {
            switch (t)
            {
                case EntryType.Fare: return "Ongkos penumpang";
                case EntryType.Fuel: return "Bensin";
                case EntryType.Repair: return "Bengkel";
                case EntryType.Setoran: return "Setoran";
                case EntryType.Tow: return "Derek";
                case EntryType.Rescue: return "Bantuan jalan";
                case EntryType.Purchase: return "Belanja";
                case EntryType.FleetIncome: return "Setoran armada";
                case EntryType.Settlement: return "Ganti rugi";
                default: return "Ganti rugi diterima";
            }
        }

        void DrawCareer()
        {
            Shift s = source();
            Begin("Karier", s.Career.Title);
            Meter("Reputasi", s.Reputation + "%", s.Reputation / 100f, s.Reputation < 60 ? Pen.Red : Pen.Citrus);
            Row("Penumpang diantar", s.PassengersServed + "", Pen.Ivory);
            Row("Peringatan petugas", s.Law.Warnings + "", s.Law.Warnings > 0 ? Pen.Amber : Pen.Ivory);
            y += 6f;
            Upgrade next = s.Career.owned ? Upgrade.FleetAngkot : Upgrade.OwnAngkot;
            int price = Career.Price(next, s.Rules);
            Meter(s.Career.owned ? "Menuju angkot berikutnya" : "Menuju angkot sendiri", Shift.Money(s.Ledger.Cash) + " / " + Shift.Money(price), (float)s.Ledger.Cash / price, Pen.Amber);
            y += 4f;
            foreach (Violation v in Enum.GetValues(typeof(Violation)))
            {
                int n = s.Law.Count(v);
                if (n == 0 || y > height - (sideways ? 40f : 120f)) continue;
                RuleInfo info = RuleEngine.Info(v);
                pen.Text(info.Text, side, y, 10f, Pen.Ivory);
                pen.Text(n + "x", side, y, 10f, Pen.Amber, true, Align.Right, Wide);
                if (info.Reference.Length > 0) pen.Text(info.Reference, side, y + 13f, 8f, Pen.Fade(Pen.Ivory, 0.7f));
                y += info.Reference.Length > 0 ? 29f : 18f;
            }
            Press(0, "Kembali", () => Return(), true);
        }

        // ------------------------------------------------------------ settings

        void Choice(string name, int now, Action<int> pick, params string[] names)
        {
            const float label = 96f;
            float step = sideways ? 33f : Mathf.Min(43f, (ButtonY(2) - 100f) / 8f), tall = sideways ? 27f : step - 9f, wide = (Wide - label) / names.Length;
            pen.Text(name, side, y + tall / 2f - 7.5f, 11f, Pen.Ivory);
            for (int i = 0; i < names.Length; i++)
            {
                int k = i;
                var r = new DpRect(side + label + i * wide, y, wide - 4f, tall);
                pen.Bar(r, i == now ? Pen.Citrus : Pen.Fade(Pen.Ivory, 0.13f));
                pen.Text(names[i], r.X, r.CenterY - 6.4f, 9f, i == now ? Pen.Graphite : Pen.Ivory, true, Align.Center, r.W);
                pressable.Add(new Button(new DpRect(r.X, y - (step - tall) / 2f, wide, step), () =>
                {
                    pick(k);
                    SettingsChanged();
                }));
            }
            y += step;
        }

        void DrawSettings()
        {
            Begin("Pengaturan", "", 0.8f);
            y += sideways ? 0f : 8f;
            Settings o = Settings;
            Choice("Gambar", (int)o.quality, i => o.quality = (Quality)i, "Hemat 30", "Normal 30", "Halus 60");
            Choice("Cuaca", (int)o.sky, i => o.sky = (SkyChoice)i, "Otomatis", "Cerah", "Hujan");
            Choice("Posisi layar", (int)o.pose, i => o.pose = (PoseChoice)i, "Otomatis", "Tegak", "Mendatar");
            Choice("Tangan", o.leftHanded ? 1 : 0, i => o.leftHanded = i == 1, "Kanan", "Kidal");
            Choice("Kepekaan setir", o.steering, i => o.steering = i, "Halus", "Normal", "Peka");
            Choice("Menengok", o.tiltLook ? 1 : 0, i => o.tiltLook = i == 1, "Geser", "Geser + miring");
            Choice("Goyangan", o.reducedMotion ? 0 : 1, i => o.reducedMotion = i == 0, "Mati", "Hidup");
            Choice("Getaran", o.noVibration ? 0 : 1, i => o.noVibration = i == 0, "Mati", "Hidup");
            Half(2, false, "Kebijakan privasi", () => Show(DrawPrivacy));
            Half(2, true, "Tentang game", () => Show(DrawAbout));
            Half(1, false, "Kredit dan lisensi", () => Show(DrawCredits));
            Half(1, true, "Mulai dari awal", () => Show(DrawRestart));
            Press(0, "Selesai", () => Return(), true);
        }

        void DrawRestart()
        {
            Shift s = source();
            Begin("Mulai dari awal?", "Hari ke-" + s.Day + ", " + s.Career.Title + ", uang " + Shift.Money(s.Ledger.Cash), 0.86f);
            Line("Uang, angkot, dan karier yang tersimpan akan dihapus dan tidak bisa dikembalikan. Pengaturan tetap seperti sekarang.", 11f, Pen.Ivory, 60f);
            Press(1, "Ya, hapus dan mulai lagi", () => { NewGame(); Home(); });
            Press(0, "Tidak jadi", () => Return(), true);
        }

        void Page(string title, string sub, params string[] paragraphs)
        {
            Begin(title, sub, 0.86f);
            float width = sideways ? layout.Across - 2f * side : Wide;
            foreach (string p in paragraphs) y += pen.Paragraph(p, side, y, 10f, Pen.Ivory, width) + 9f;
            Press(0, "Kembali", () => Return(), true);
        }

        void DrawPrivacy()
        {
            Page("Kebijakan privasi", "Berlaku untuk versi ini",
                "Game ini bekerja tanpa internet. Tidak ada akun, iklan, pelacak, atau data yang dikirim ke mana pun.",
                "Simpanan permainan dan pengaturan hanya ada di HP ini. Keduanya hilang kalau game dihapus.",
                "Sensor kemiringan hanya dipakai untuk memutar layar dan, kalau dipilih, untuk menengok. Hasilnya tidak disimpan.",
                "Satu-satunya izin yang diminta adalah getar.");
        }

        void DrawAbout()
        {
            Page("Tentang game", "Versi " + ProjectSettings.GetSetting("application/config/version").AsString(),
                "Get On The Angkot adalah simulasi menarik angkot trayek 03 di Bogor, dari Terminal Baranangsiang ke Terminal Bubulak sejauh 8,7 km.",
                "Urutan jalan, simpang, halte, dan jembatan mengikuti OpenStreetMap. Jalan di game dibuat lurus, tikungan aslinya ada di peta.",
                "Harga, ganti rugi, dan setoran adalah angka permainan. Orang, toko, dan pelat nomor di dalamnya fiktif.");
        }

        void DrawCredits()
        {
            Page("Kredit dan lisensi", "",
                "Peta: © kontributor OpenStreetMap, sebagian lewat Overture Maps, lisensi ODbL.",
                "Tekstur, langit, dan pohon: Poly Haven, CC0.",
                "Bentuk dasar tubuh: MakeHuman, CC0.",
                "Huruf: Manrope oleh The Manrope Project Authors, SIL Open Font License 1.1.",
                "Mesin game: Godot Engine, © Juan Linietsky, Ariel Manzur, dan kontributor Godot, lisensi MIT. Berisi .NET runtime, © .NET Foundation, lisensi MIT.");
            Press(1, "Teks lisensi Godot", () => Show(DrawEngineLicense));
        }

        /// <summary>The MIT license asks for its text to travel with the program.</summary>
        void DrawEngineLicense()
        {
            Begin("Lisensi Godot", "Teks asli, juga berlaku untuk .NET runtime", 0.86f);
            pen.Paragraph(license ??= Unwrap(Engine.GetLicenseText()), side, y, sideways ? 8f : 9f, Pen.Ivory, sideways ? layout.Across - 2f * side : Wide);
            Press(0, "Kembali", () => Return(), true);
        }

        string license;
        static string Unwrap(string text) { return text.Replace("\n\n", "\r").Replace('\n', ' ').Replace("\r", "\n\n"); }
    }
}
