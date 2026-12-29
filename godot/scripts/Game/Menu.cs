using System;
using System.Collections.Generic;
using Godot;

namespace Angkot3D
{
    /// <summary>
    /// The garage: one page with the angkot in the light and seven words around it, and the settings over its dashboard.
    /// Everything shown is a number of the running game, and every word does something.
    /// </summary>
    public sealed partial class Pages
    {
        static readonly string[] Words = { "Angkot", "Mesin", "Rem", "Jok", "Trayek", "Uang", "Karier" };
        /// <summary>Which word of the garage is chosen, and how far the row of words has slid.</summary>
        int word;
        float slid, meter, startX, startY, lastX;
        bool turning, swiping;

        /// <summary>What the camera in the garage looks at.</summary>
        public Spot Spot { get { return open.Count > 1 && open[1] == DrawSettings ? Spot.Cockpit : (Spot)word; } }
        /// <summary>Degrees the finger has turned the angkot since the last picture.</summary>
        public float Turn;
        /// <summary>Tells where a point of the angkot is on the screen, in pixels.</summary>
        public Func<Vector3, Vector2> Project = p => Vector2.Zero;
        /// <summary>A setting was tried: the cockpit behind the page shows what it does.</summary>
        public Action<string> Tried = delegate { };

        /// <summary>The garage is open, so the camera stands there and not on the road.</summary>
        public bool AtHome { get { return open.Count > 0 && open[0] == DrawGarage; } }
        bool AtPhase { get { return open.Count == 1 && (open[0] == DrawPhase || open[0] == DrawAward); } }

        public void Home()
        {
            Close();
            word = 0;
            Show(DrawGarage);
        }

        /// <summary>The garage right after the angkot came from another route.</summary>
        public void HomeAtRoute()
        {
            Home();
            Choose((int)Spot.Route);
            slid = word;
        }

        void Choose(int next)
        {
            word = Mathf.Clamp(next, 0, Words.Length - 1);
            meter = 0f;
        }

#if TOOLS
        /// <summary>For checks of the picture: the words of the garage, the settings and what lies behind them, and the pages of a trip.</summary>
        public void Jump(int entry)
        {
            Home();
            var more = new Action[] { DrawSettings, DrawRestart, DrawPrivacy, DrawAbout, DrawCredits, DrawPause, DrawFuel, DrawEngineLicense, DrawMap };
            if (entry >= Words.Length) Show(more[entry - Words.Length]);
            else Choose(entry);
            slid = word;
            meter = 1f;
        }
#endif

        /// <summary>Everything about the angkot on one page: it stands in the light, the words float around it.</summary>
        void DrawGarage()
        {
            Shift s = source();
            slid = Mathf.Lerp(slid, word, Space.Ease(9f, pen.Seconds));
            meter = Mathf.MoveToward(meter, 1f, pen.Seconds * 2.2f);
            pen.EdgeShade(sideways ? 90f : 140f, true, 0.85f);
            if (sideways) pen.SideShade(440f, 0.92f);
            else
            {
                pen.EdgeShade(height * 0.56f, false, 0.98f);
                pen.EdgeShade(height * 0.5f, false, 0.8f);
            }

            pen.Display(Shift.Money(s.Ledger.Cash), 22f, 16f, 30f, Pen.Amber);
            pen.Text("Hari ke-" + s.Day + ", " + s.Clock.DayName + " " + s.Clock.Text + ", " + (s.Demand.Weather == Weather.Rain ? "hujan" : "cerah"), 22f, 52f, 10f, Pen.Fade(Pen.Ivory, 0.85f));
            var gear = new DpRect(layout.Across - 62f, 14f, 48f, 48f);
            pen.Picture(Icon.Gear, gear.CenterX, gear.CenterY, 25f, Pen.Ivory);
            pressable.Add(new Button(gear, () => Show(DrawSettings)));

            var turn = new DpRect(gear.X - 52f, gear.Y, 48f, 48f);
            pen.Picture(Icon.Turn, turn.CenterX, turn.CenterY, 28f, Pen.Ivory);
            pressable.Add(new Button(turn, TurnScreen));

            if (word == 0) Callouts(s);
            y = sideways ? 84f : height * 0.565f;
            Row();
            y += 62f;
            side = 22f;
            switch ((Spot)word)
            {
                case Spot.Angkot: Owner(s); break;
                case Spot.Engine: Part(s, Upgrade.Engine, "Servis mesin", "Bensin lebih irit", "km per liter", s.Rules.nominalKmPerLiter, s.Rules.nominalKmPerLiter / 0.85f, 10f, "0.0"); break;
                case Spot.Brakes: Part(s, Upgrade.Brakes, "Kampas rem baru", "Jarak henti lebih pendek, setir lebih sigap", "kendali rem dan setir", 100f * s.Damage.Handling, 100f * s.Damage.Handling + 15f, 120f, "0"); break;
                case Spot.Seats: Part(s, Upgrade.Seats, "Jok empuk", "Penumpang lebih sabar saat macet", "kenyamanan", 100f, 143f, 160f, "0"); break;
                case Spot.Route: Route(s); break;
                case Spot.Money: Money(s); break;
                case Spot.Career: Standing(s); break;
            }
            side = sideways ? layout.Across / 2f - Wide - 8f : 28f;

            bool fresh = s.Ledger.Entries.Count == 0 && s.Car.Z <= s.Map.startZ + 1f;
            var plate = new DpRect(22f, height - (sideways ? 68f : 88f), 316f, sideways ? 54f : 60f);
            pen.Plate(plate, down && plate.Contains(fingerX, fingerY));
            pen.Display(fresh ? "Mulai narik" : "Lanjut narik", plate.X + 26f, plate.CenterY - 20f, 32f, Pen.Graphite);
            pen.Display("Level " + s.Level.Number, plate.X, plate.CenterY - 19f, 17f, Pen.Graphite, true, Align.Right, plate.W - 26f);
            pen.Display("Trayek " + s.Map.routeId + ", rit " + s.Rit, plate.X, plate.CenterY - 1f, 15f, Pen.Graphite, false, Align.Right, plate.W - 26f);
            pressable.Add(new Button(plate, () => Leave(Resume)));
        }

        /// <summary>The words in a row, the chosen one large at the left. A finger slides them.</summary>
        void Row()
        {
            float x = 22f;
            int first = Mathf.FloorToInt(slid);
            float gone = slid - first;
            for (int i = first; i < Words.Length && x < (sideways ? 330f : 360f); i++)
            {
                float near = Mathf.Clamp(1f - Mathf.Abs(i - slid), 0f, 1f), size = Mathf.Lerp(21f, 40f, near);
                // as wide as it is drawn, so that the next word comes to rest exactly at the edge
                if (i == first) x -= gone * (pen.Measure(Words[i], size) + 16f);
                Color c = Pen.Fade(Pen.Ivory, Mathf.Lerp(0.42f, 1f, near) * (i == first ? 1f - gone : 1f));
                float w = pen.Display(Words[i], x, y + (40f - size) * 0.93f, size, c);
                int k = i;
                pressable.Add(new Button(new DpRect(x - 6f, y - 4f, w + 12f, 52f), () => Choose(k)));
                x += w + 16f;
            }
            // one mark per word tells how many there are
            for (int i = 0; i < Words.Length; i++)
            {
                int k = i;
                pen.Slant(23f + i * 45.2f, y + 49f, 41f, 3f, i == word ? Pen.Amber : Pen.Fade(Pen.Ivory, 0.22f));
                pressable.Add(new Button(new DpRect(20f + i * 45.2f, y + 44f, 45f, 14f), () => Choose(k)));
            }
        }

        /// <summary>Short words beside the parts of the angkot. Each leads to its place.</summary>
        void Callouts(Shift s)
        {
            Callout(Space.At(0.35f, 0.95f, 2.0f), 0.95f, "Mesin", s.Career.engine ? "sudah diservis" : "standar", 1);
            Callout(Space.At(0.82f, 0.36f, 1.25f), 0.86f, "Rem", s.Career.brakes ? "kampas baru" : "standar", 2);
            Callout(Space.At(0.8f, 1.35f, -0.9f), 0.12f, "Jok", s.Career.seats ? "empuk" : "standar", 3);
        }

        void Callout(Vector3 point, float share, string name, string value, int to)
        {
            Vector2 at = (Project(Garage.Point(point)) - pen.Corner) / pen.Scale;
            float wide = pen.Measure(name, 19f), left = sideways ? 360f : 14f, right = layout.Across - wide - 26f;
            // above the car for what is high, below it for the wheel
            float x = Mathf.Lerp(left, right, share), top = to == 2 ? at.Y + 26f : sideways ? 60f : 92f + (to == 1 ? 22f : 0f);
            var knee = new Vector2(x + 8f, to == 2 ? top + 2f : top + 38f);
            pen.Line(new[] { at, knee }, Pen.Fade(Pen.Ivory, 0.75f), 1f);
            pen.Disc(at.X, at.Y, 3f, Pen.Amber);
            pen.Display(name, x, top, 19f, Pen.Ivory);
            pen.Text(value, x, top + 22f, 9f, Pen.Fade(Pen.Ivory, 0.85f));
            pressable.Add(new Button(new DpRect(x - 8f, top - 6f, Mathf.Max(64f, wide + 16f), 48f), () => Choose(to)));
        }

        /// <summary>A figure with a bar of twenty leaning pieces. More is what a purchase would add.</summary>
        void Gauge(string name, string value, float share, Color color, float more = 0f)
        {
            pen.Text(name, side, y, 10f, Pen.Fade(Pen.Ivory, 0.9f));
            pen.Display(value, side, y - 3f, 16f, Pen.Ivory, true, Align.Right, 316f);
            y += 17f;
            const int pieces = 20;
            float grown = Space.Smooth(meter), full = Mathf.Clamp(share, 0f, 1f) * pieces * grown, after = Mathf.Clamp(more, 0f, 1f) * pieces * grown;
            for (int i = 0; i < pieces; i++)
            {
                Color c = i < full - 0.3f ? color : i < after - 0.3f ? Pen.Fade(Pen.Amber, 0.55f) : Pen.Fade(Pen.Ivory, 0.17f);
                pen.Slant(side + i * 15.8f, y, 13.2f, 7f, c);
            }
            y += 17f;
        }

        void Say(string text, float size = 10f) { y += pen.Paragraph(text, side, y, size, Pen.Fade(Pen.Ivory, 0.92f), 312f) + 6f; }

        /// <summary>The price and the word to buy, or what is missing.</summary>
        void Price(Shift s, Upgrade item, string name)
        {
            int price = Career.Price(item, s.Rules), missing = price - s.Ledger.Cash;
            bool has = s.Career.Has(item), locked = item == Upgrade.FleetAngkot && !s.Career.owned;
            y += 4f;
            if (has)
            {
                pen.Display(name + " terpasang", side, y + 4f, 20f, Pen.Citrus);
                return;
            }
            if (missing <= 0 && !locked)
            {
                var r = new DpRect(side, y, 190f, 40f);
                pen.Slant(r.X, r.Y, r.W, r.H, Pen.Fade(Pen.Ivory, down && r.Contains(fingerX, fingerY) ? 1f : 0.92f));
                pen.Display("Beli " + Shift.Money(price), r.X + 6f, r.Y + 6f, 23f, Pen.Graphite, true, Align.Center, r.W);
                pressable.Add(new Button(r, () => { if (s.Buy(item)) meter = 0f; }));
                return;
            }
            pen.Display(Shift.Money(price), side, y + 2f, 23f, Pen.Fade(Pen.Ivory, 0.75f));
            pen.Text(locked ? "Beli angkot sendiri dulu" : "Uang kurang " + Shift.Money(missing), side, y + 10f, 10f, Pen.Amber, false, Align.Right, 316f);
        }

        void Part(Shift s, Upgrade item, string name, string effect, string unit, float now, float then, float full, string format)
        {
            bool has = s.Career.Has(item);
            string Number(float v) { return v.ToString(format, System.Globalization.CultureInfo.InvariantCulture).Replace('.', ','); }
            Say(effect + ".");
            Gauge(char.ToUpperInvariant(unit[0]) + unit.Substring(1), has ? Number(then) : Number(now) + " jadi " + Number(then), (has ? then : now) / full, has ? Pen.Citrus : Pen.Ivory, has ? 0f : then / full);
            Price(s, item, name);
        }

        void Owner(Shift s)
        {
            int repair = s.Damage.RepairEstimate;
            Gauge("Kondisi" + (repair > 0 ? ", taksiran bengkel " + Shift.Money(repair) : ""), s.Damage.Condition + "%", s.Damage.Condition / 100f, s.Damage.Condition < 60 ? Pen.Red : Pen.Ivory);
            Gauge("Bensin", Shift.Liters(s.Fuel.Liters) + " dari " + s.Rules.tankCapacityL.ToString("0") + " L", s.Fuel.Liters / s.Rules.tankCapacityL, s.Fuel.Low ? Pen.Red : Pen.Ivory);
            Say(!s.Career.owned ? "Angkot sewa. Setoran ke pemilik " + Shift.Money(s.Career.DailyRent(s.Rules)) + " per hari. Beli sendiri supaya bebas setoran."
                : s.Career.fleet > 0 ? "Angkot sendiri, " + s.Career.fleet + " lagi disewakan. Masuk " + Shift.Money(s.Career.fleet * s.Rules.setoranTargetRp) + " per hari." : "Angkot sendiri. Tambah satu lagi untuk disewakan.");
            Price(s, s.Career.owned ? Upgrade.FleetAngkot : Upgrade.OwnAngkot, "Angkot");
        }

        /// <summary>The route whose line is shown under the word "Trayek", and the maps read for that.</summary>
        string looked;
        readonly Dictionary<string, RouteMap> maps = new Dictionary<string, RouteMap>();
        /// <summary>Takes the angkot to another route.</summary>
        public Action<string> GoTo = delegate { };

        void Route(Shift s)
        {
            looked ??= s.Map.routeId;
            bool mine = looked == s.Map.routeId;
            RouteMap m = s.Map;
            if (!mine && !maps.TryGetValue(looked, out m)) maps.Add(looked, m = GameData.Map(looked));
            // the numbers as they are painted on the angkots; the one looked at is large
            float x = side;
            foreach (string id in GameData.Routes)
            {
                string k = id;
                bool on = id == m.routeId;
                float w = pen.Display(id, x, y - (on ? 7f : 1f), on ? 34f : 26f, on ? Pen.Amber : Pen.Fade(Pen.Ivory, 0.5f));
                pressable.Add(new Button(new DpRect(x - 6f, y - 8f, w + 14f, 44f), () => { looked = k; meter = 0f; }));
                x += w + 18f;
            }
            pen.Display(m.direction, side, y + 4f, 19f, Pen.Ivory, false, Align.Right, 316f);
            y += 34f;
            float here = mine ? s.RouteProgress : 0f;
            int stops = 0;
            pen.Slant(side, y, 316f, 3f, Pen.Fade(Pen.Ivory, 0.3f));
            pen.Slant(side, y, Mathf.Max(3f, 316f * here * Space.Smooth(meter)), 3f, Pen.Amber);
            foreach (StopZone z in m.stops)
            {
                if (!z.Boarding) continue;
                stops++;
                pen.Slant(side + 313f * m.Progress(z.z), y - 4f, 3f, 11f, m.Progress(z.z) < here ? Pen.Amber : Pen.Ivory);
            }
            y += 14f;
            bool under = s.CanChangeRoute && s.Car.Z > s.Map.startZ + 1f && s.Phase == ShiftPhase.Driving;
            Say(m.LengthText + ", " + stops + " tempat berhenti. " + (mine ? "Penumpang juga menunggu di pinggir jalan." : !s.CanChangeRoute ? "Selesaikan dulu urusan di trayek " + s.Map.routeId + "." : under ? "Rit di trayek " + s.Map.routeId + " berhenti, uang dan level tetap." : "Uang, angkot, dan level tetap."));
            if (!mine && !s.CanChangeRoute) return;
            var r = new DpRect(side, y, mine ? 130f : 190f, 34f);
            pen.Slant(r.X, r.Y, r.W, r.H, Pen.Fade(Pen.Ivory, down && r.Contains(fingerX, fingerY) ? 1f : 0.92f));
            pen.Display(mine ? "Buka peta" : "Pindah ke trayek " + m.routeId, r.X + 5f, r.Y + 4f, 21f, Pen.Graphite, true, Align.Center, r.W);
            pressable.Add(new Button(r, () => { if (mine) Show(DrawMap); else GoTo(m.routeId); }));
        }

        void Money(Shift s)
        {
            Ledger l = s.Ledger;
            int spent = 0;
            foreach (LedgerEntry e in l.Entries) if (e.amountRp < 0) spent -= e.amountRp;
            Gauge("Setoran hari ini, target " + Shift.Money(s.Rules.setoranTargetRp), Shift.Money(l.Revenue), (float)l.Revenue / s.Rules.setoranTargetRp, Pen.Ivory);
            pen.Text("Keluar", side, y, 10f, Pen.Fade(Pen.Ivory, 0.9f));
            pen.Display(Shift.Money(spent), side + 44f, y - 3f, 16f, Pen.Amber);
            pen.Text("Laba bersih", side + 160f, y, 10f, Pen.Fade(Pen.Ivory, 0.9f));
            pen.Display(Shift.Money(l.NetProfit), side, y - 3f, 16f, l.NetProfit < 0 ? Pen.Red : Pen.Ivory, true, Align.Right, 316f);
            y += 22f;
            if (l.Entries.Count == 0) Say("Belum ada uang masuk atau keluar hari ini.");
            float bottom = height - (sideways ? 82f : 104f);
            for (int i = l.Entries.Count - 1; i >= 0 && y < bottom; i--, y += 15f)
            {
                LedgerEntry e = l.Entries[i];
                pen.Text(e.time + "  " + Name(e.type), side, y, 9f, Pen.Fade(Pen.Ivory, 0.8f));
                pen.Text((e.amountRp < 0 ? "-" : "+") + Shift.Money(Math.Abs(e.amountRp)), side, y, 9f, e.amountRp < 0 ? Pen.Amber : Pen.Ivory, true, Align.Right, 316f);
            }
        }

        void Standing(Shift s)
        {
            Level level = Angkot3D.Level.Of(s.Career.level);
            pen.Display("Level " + level.Number, side, y - 4f, 24f, Pen.Amber);
            pen.Display(level.Name, side, y, 18f, Pen.Ivory, false, Align.Right, 316f);
            y += 26f;
            for (int i = 0; i < Angkot3D.Level.Last; i++) pen.Slant(side + i * 15.8f, y + (1f - (i + 1f) / Angkot3D.Level.Last) * 9f, 13.2f, 5f + (i + 1f) / Angkot3D.Level.Last * 9f, i < level.Number * meter ? Pen.Amber : Pen.Fade(Pen.Ivory, 0.17f));
            y += 21f;
            Say(level.Rivals + " sopir lain berebut penumpang. Angkut lebih banyak dari mereka dan sampai tepat waktu untuk naik level." + (s.Career.best > 0 ? " Rekor rit: " + s.Career.best + " poin." : ""));
            Gauge("Reputasi, " + s.PassengersServed + " penumpang diantar" + (s.Law.Warnings > 0 ? ", " + s.Law.Warnings + " teguran" : ""), s.Reputation + "%", s.Reputation / 100f, s.Reputation < 60 ? Pen.Red : Pen.Ivory);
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
                case EntryType.Bonus: return "Bonus predikat";
                default: return "Ganti rugi diterima";
            }
        }

        // ------------------------------------------------------------ settings

        /// <summary>One line per choice, nothing but words: the chosen one is large and underlined.</summary>
        void Choice(string name, int now, Action<int> pick, params string[] names)
        {
            float step = sideways ? 32f : Mathf.Min(45f, (height * 0.535f - 20f) / 9f), wide = 240f / names.Length, x0 = column + 78f;
            pen.Text(name, column, y + step / 2f - 7f, 10f, Pen.Fade(Pen.Ivory, 0.75f));
            for (int i = 0; i < names.Length; i++)
            {
                int k = i;
                float x = x0 + i * wide;
                bool on = i == now;
                float w = pen.Display(names[i], x, y + step / 2f - (on ? 13f : 11f), on ? 20f : 17f, on ? Pen.Amber : Pen.Fade(Pen.Ivory, 0.55f), on);
                if (on) pen.Slant(x, y + step / 2f + 11f, w, 2.5f, Pen.Amber);
                pressable.Add(new Button(new DpRect(x - 4f, y, wide, step), () =>
                {
                    pick(k);
                    SettingsChanged();
                    Tried(name);
                }));
            }
            y += step;
        }
        float column;

        /// <summary>For phones that stay upright by themselves: the other way round at one tap, until the settings say otherwise.</summary>
        void TurnScreen()
        {
            Settings.pose = sideways ? PoseChoice.Upright : PoseChoice.Sideways;
            SettingsChanged();
        }

        /// <summary>The settings float over the dashboard, which answers: the wheel turns, the cabin shakes, the head looks aside.</summary>
        void DrawSettings()
        {
            if (sideways) pen.SideShade(layout.Across * 1.05f, 0.94f);
            else
            {
                pen.EdgeShade(130f, true, 0.95f);
                pen.EdgeShade(height * 0.78f, false, 0.98f);
                pen.EdgeShade(height * 0.68f, false, 0.92f);
            }
            var back = new DpRect(10f, sideways ? 8f : 16f, 48f, 48f);
            pen.Picture(Icon.Back, back.CenterX, back.CenterY, 24f, Pen.Ivory);
            pressable.Add(new Button(back, () => Return()));
            pen.Display("Pengaturan", 60f, back.Y + 3f, 34f, Pen.Ivory);
            Settings o = Settings;
            column = 24f;
            y = sideways ? 62f : height * 0.375f;
            Choice("Gambar", (int)o.quality, i => o.quality = (Quality)i, "Hemat", "Normal", "Halus");
            Choice("Cuaca", (int)o.sky, i => o.sky = (SkyChoice)i, "Otomatis", "Cerah", "Hujan");
            Choice("Posisi layar", (int)o.pose, i => o.pose = (PoseChoice)i, "Otomatis", "Tegak", "Mendatar");
            Choice("Pedal gas", o.leftHanded ? 1 : 0, i => o.leftHanded = i == 1, "Kanan", "Kiri, kidal");
            Choice("Setir", o.steering, i => o.steering = i, "Halus", "Normal", "Peka");
            Choice("Menengok", o.tiltLook ? 1 : 0, i => o.tiltLook = i == 1, "Geser", "Geser, miring");
            Choice("Goyangan", o.reducedMotion ? 0 : 1, i => o.reducedMotion = i == 0, "Mati", "Hidup");
            Choice("Suara mesin", o.noSound ? 0 : 1, i => o.noSound = i == 0, "Mati", "Hidup");
            Choice("Getaran", o.noVibration ? 0 : 1, i => o.noVibration = i == 0, "Mati", "Hidup");
            string[] names = { "Privasi", "Tentang", "Kredit", "Mulai dari awal" };
            var pages = new Action[] { DrawPrivacy, DrawAbout, DrawCredits, DrawRestart };
            float x = sideways ? layout.Across - 322f : 24f, line = sideways ? 20f : height - 62f;
            for (int i = 0; i < names.Length; i++)
            {
                Action page = pages[i];
                float w = pen.Display(names[i], x, line, 18f, i == 3 ? Pen.Red : Pen.Fade(Pen.Ivory, 0.85f), false);
                pressable.Add(new Button(new DpRect(x - 8f, line - 12f, w + 16f, 46f), () => Show(page)));
                x += w + 21f;
            }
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
                "Get On The Angkot adalah simulasi menarik angkot di Bogor: trayek 03 dari Terminal Baranangsiang ke Terminal Bubulak, dan trayek 07 dari Terminal Merdeka ke Ciparigi.",
                "Urutan jalan, simpang, halte, dan jembatan mengikuti OpenStreetMap. Jalan di game dibuat lurus, tikungan aslinya ada di peta.",
                "Harga, ganti rugi, dan setoran adalah angka permainan. Orang, toko, dan pelat nomor di dalamnya fiktif.");
        }

        void DrawCredits()
        {
            Page("Kredit dan lisensi", "",
                "Peta: © kontributor OpenStreetMap, sebagian lewat Overture Maps, lisensi ODbL.",
                "Tekstur, langit, dan pohon: Poly Haven, CC0.",
                "Bentuk dasar tubuh dan wajah: MakeHuman, CC0.",
                "Huruf: Manrope oleh The Manrope Project Authors dan Barlow oleh The Barlow Project Authors, SIL Open Font License 1.1.",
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
