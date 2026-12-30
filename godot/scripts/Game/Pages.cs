using System;
using System.Collections.Generic;
using Godot;

namespace Angkot3D
{
    /// <summary>
    /// Full-screen pages over the frozen street: start, pause, map, fuel, results, purchases. A page is a method that
    /// draws itself again for every picture and says where its buttons are.
    /// </summary>
    public sealed partial class Pages
    {
        const float Wide = 304f;

        readonly struct Button
        {
            public readonly DpRect Place;
            public readonly Action Click;
            public Button(DpRect place, Action click) { Place = place; Click = click; }
        }

        readonly Pen pen;
        readonly MapPicture picture;
        readonly List<Button> pressable = new List<Button>();
        readonly Func<Shift> source;
        /// <summary>Left edge of the text and of the buttons. Sideways the buttons stand to the right of the text.</summary>
        float side = 28f, buttons = 28f, height, y, fingerX, fingerY;
        bool sideways, down;
        /// <summary>The open page is the last one; "Kembali" goes to the one before.</summary>
        readonly List<Action> open = new List<Action>();

        public Action Resume = delegate { }, NewGame = delegate { }, SettingsChanged = delegate { };
        public Settings Settings;
        public bool Open { get { return open.Count > 0; } }

        public Pages(Pen pen, MapPicture picture, Settings settings, Func<Shift> current)
        {
            this.pen = pen;
            this.picture = picture;
            Settings = settings;
            source = current;
        }

        HudLayout layout;

        public void Use(HudLayout next)
        {
            layout = next;
            height = layout.Height;
            sideways = layout.Sideways;
            side = sideways ? layout.Across / 2f - Wide - 8f : 28f;
            buttons = sideways ? layout.Across / 2f + 8f : side;
        }

        void Show(Action page)
        {
            open.Add(page);
            down = false;
            pressable.Clear();
        }

        public void Close()
        {
            open.Clear();
            down = false;
            pressable.Clear();
        }

        /// <summary>One page back, and from the first page to the road. False when there is nowhere to go.</summary>
        public bool Return()
        {
            if (AtPhase || open.Count == 1 && AtHome) return false;
            open.RemoveAt(open.Count - 1);
            down = false;
            pressable.Clear();
            if (open.Count == 0) Resume();
            return true;
        }

        public void Draw()
        {
            pressable.Clear();
            if (open.Count > 0) open[open.Count - 1]();
        }

        /// <summary>A button works when the finger goes down and up on it.</summary>
        public void Touch(TouchPhaseKind phase, float x, float py)
        {
            if (phase == TouchPhaseKind.Down)
            {
                down = true;
                turning = swiping = false;
                startX = lastX = x;
                startY = py;
                fingerX = x;
                fingerY = py;
            }
            if (phase == TouchPhaseKind.Cancel) down = false;
            if (phase == TouchPhaseKind.Move && down) Slide(x, py);
            if (phase != TouchPhaseKind.Up || !down) return;
            down = false;
            if (turning || swiping) return;
            foreach (Button b in pressable)
                if (b.Place.Contains(x, py) && b.Place.Contains(fingerX, fingerY))
                {
                    b.Click();
                    return;
                }
        }

        /// <summary>In the garage a finger on the angkot turns it, and a finger on the words slides them.</summary>
        void Slide(float x, float py)
        {
            if (open.Count != 1 || !AtHome) return;
            bool onCar = sideways ? startX > 345f : startY < height * 0.55f;
            if (!turning && !swiping && Mathf.Abs(x - startX) > 10f)
            {
                turning = onCar;
                swiping = !onCar;
            }
            if (turning) Turn -= (x - lastX) * 0.45f;
            lastX = x;
            if (!swiping || Mathf.Abs(x - startX) < 44f) return;
            Choose(word + (x < startX ? 1 : -1));
            startX = x;
        }

        void Begin(string title, string sub, float dark = 0.72f)
        {
            pen.Veil(dark);
            y = sideways ? 22f : 64f;
            pen.Display(title, side, y - 8f, 34f, Pen.Ivory);
            y += 34f;
            if (sub.Length == 0) return;
            pen.Paragraph(sub, side, y, 10f, Pen.Citrus, Wide);
            y += 24f;
        }

        void Line(string text, float size, Color color, float step)
        {
            pen.Paragraph(text, side, y, size, color, Wide);
            y += step;
        }

        void Row(string name, string value, Color color)
        {
            pen.Text(name, side, y, 11f, Pen.Ivory);
            pen.Text(value, side, y, 11f, color, true, Align.Right, Wide);
            y += 21f;
        }

        float ButtonY(int fromBottom) { return height - (sideways ? 72f : 84f) - (sideways ? 58f : 62f) * fromBottom; }

        /// <summary>The main button is a number plate, the others lean like the letters.</summary>
        void Pill(string label, DpRect r, Action click, bool primary = false)
        {
            bool held = down && r.Contains(fingerX, fingerY);
            if (primary) pen.Plate(r, held);
            else pen.Slant(r.X, r.Y + 3f, r.W - 9f, r.H - 6f, Pen.Fade(Pen.Ivory, held ? 0.3f : 0.15f));
            pen.Display(label, r.X, r.CenterY - 14.5f, 23f, primary ? Pen.Graphite : Pen.Ivory, true, Align.Center, r.W);
            pressable.Add(new Button(r, click));
        }

        /// <summary>Buttons are counted from the bottom, 0 is the lowest.</summary>
        void Press(int fromBottom, string label, Action click, bool primary = false) { Pill(label, new DpRect(buttons, ButtonY(fromBottom), Wide, 50f), click, primary); }
        void Half(int fromBottom, bool right, string label, Action click) { Pill(label, new DpRect(buttons + (right ? Wide / 2f + 4f : 0f), ButtonY(fromBottom), Wide / 2f - 4f, 50f), click); }

        public void Pause() { Close(); Show(DrawPause); }
        public void Map() { Close(); Show(DrawMap); }
        public void Fuel() { Close(); Show(DrawFuel); }

        void Leave(Action next)
        {
            Close();
            next();
        }

        void DrawPause()
        {
            Shift s = source();
            Begin("Berhenti sejenak", s.Clock.DayName + ", " + s.Clock.Text + ", hari ke-" + s.Day);
            Line(s.Demand.Summary, 10f, Pen.Ivory, 30f);
            Row("Setoran", HudState.Setoran(s), Pen.Citrus);
            Row("Uang", Shift.Money(s.Ledger.Cash), Pen.Ivory);
            Row("Reputasi", s.Reputation + "%", s.Reputation < 60 ? Pen.Red : Pen.Ivory);
            Row("Peringatan", s.Law.Warnings + "", s.Law.Warnings > 0 ? Pen.Amber : Pen.Ivory);
            foreach (Violation v in Enum.GetValues(typeof(Violation)))
                if (s.Law.Count(v) > 0 && RuleEngine.Info(v).Reference.Length > 0) Line(RuleEngine.Info(v).Text + ": " + RuleEngine.Info(v).Reference, 9f, Pen.Ivory, 24f);
            Press(2, sideways ? "Layar tegak" : "Layar mendatar", TurnScreen);
            Half(1, false, "Pengaturan", () => Show(DrawSettings));
            Half(1, true, "Ke garasi", Home);
            Press(0, "Lanjutkan", () => Leave(Resume), true);
        }

        void DrawMap()
        {
            Shift s = source();
            Begin("Peta trayek " + s.Map.routeId, s.Map.direction + ", " + s.Map.LengthText + ". Data peta © kontributor OpenStreetMap", 0.86f);
            float wide = Wide + (sideways ? 0f : 28f), h = picture.RouteHeight(wide);
            int number = 0, rows = 0;
            foreach (StopZone stop in s.Map.stops) if (stop.Boarding) rows++;
            rows = (rows + 1) / 2;
            // a route that goes north is taller than wide: it leaves room for the names and the button
            float room = height - y - 8f - (sideways ? 0f : rows * 14f + 13f * s.FuelOptions().Count + 100f);
            if (h > room)
            {
                wide *= room / h;
                h = picture.RouteHeight(wide);
            }
            picture.Route(pen, s, new DpRect(side + Wide / 2f - wide / 2f, y, wide, h));
            y = sideways ? 22f : y + h + 6f;
            // the same numbers as on the map, in two columns
            foreach (StopZone stop in s.Map.stops)
            {
                if (!stop.Boarding) continue;
                bool passed = stop.z + stop.halfZ < s.Car.Z;
                int waiting = passed || stop.Kind == StopKind.End ? 0 : s.Passengers.WaitingAt(stop.id);
                pen.Text(number + 1 + "  " + stop.label.Split(',')[0] + (waiting > 0 ? ", " + waiting + " menunggu" : ""), buttons + number / rows * (Wide / 2f + 4f), y + number % rows * 14f, 9f, passed ? Pen.Fade(Pen.Ivory, 0.5f) : waiting > 0 ? Pen.Citrus : Pen.Ivory);
                number++;
            }
            y += rows * 14f + 8f;
            foreach (StationOption o in s.FuelOptions())
            {
                pen.Text(Hud.Station(o), buttons, y, 9f, o.Station.Modeled ? Pen.Citrus : Pen.Ivory);
                y += 13f;
            }
            Press(0, "Tutup peta", () => Return(), true);
        }

        void DrawFuel()
        {
            Shift s = source();
            int price = s.Rules.fuelPriceRpPerLiter, full = Mathf.FloorToInt(s.Fuel.Room);
            Begin(s.Map.First(StopKind.Fuel).label, "Isi " + Shift.Liters(s.Fuel.Liters) + " dari " + Shift.Liters(s.Rules.tankCapacityL));
            Row("Uang", Shift.Money(s.Ledger.Cash), Pen.Ivory);
            Row("Harga simulasi", Shift.Money(price) + " per liter", Pen.Ivory);
            var amounts = new List<int>();
            foreach (int l in new[] { full, 5, 3 })
                if (l > 0 && l <= full && l * price <= s.Ledger.Cash && !amounts.Contains(l)) amounts.Add(l);
            if (amounts.Count == 0) Line(full < 1 ? "Tangki sudah penuh." : "Uang belum cukup untuk 3 liter.", 11f, Pen.Amber, 20f);
            Press(0, "Tidak jadi", () => Leave(Resume));
            for (int i = 0; i < amounts.Count; i++)
            {
                int l = amounts[i];
                Press(amounts.Count - i, l + " liter, " + Shift.Money(l * price), () => { s.Refuel(l); Leave(Resume); }, i == 0);
            }
        }

        /// <summary>Page for a phase that waits for a choice. False when the shift simply goes on.</summary>
        public bool ForPhase()
        {
            ShiftPhase now = source().Phase;
            if (now != ShiftPhase.RitDone && now != ShiftPhase.Towed && now != ShiftPhase.Incident && now != ShiftPhase.DayDone) return false;
            Close();
            Show(now == ShiftPhase.RitDone && source().Award != null && cheered != TripKey ? Cheer : DrawPhase);
            return true;
        }

        void DrawPhase()
        {
            Shift s = source();
            switch (s.Phase)
            {
                case ShiftPhase.RitDone:
                    Begin("Rit " + s.Rit + " selesai", s.Clock.Text + ", hari ke-" + s.Day);
                    Contest(s);
                    Result(s);
                    Press(1, "Rit berikutnya", () => Do(() => s.NextRit()), true);
                    Press(0, "Pulang, setor", () => Do(() => s.EndDay()));
                    break;
                case ShiftPhase.Towed:
                    Begin("Angkot diderek", "Belum aman untuk jalan");
                    Result(s);
                    Press(1, s.Damage.RepairEstimate > 0 ? "Perbaiki, " + Shift.Money(s.Damage.RepairEstimate) : "Rit berikutnya", () => Do(() => { if (s.Damage.RepairEstimate > 0) s.RepairAtWorkshop(); else s.NextRit(); }), true);
                    Press(0, "Akhiri hari ini", () => Do(() => s.EndDay()));
                    break;
                case ShiftPhase.Incident:
                    Begin("Narik dihentikan", s.IncidentText);
                    Line("Semua orang selamat dan bantuan sudah dipanggil. Kurangi kecepatan di dekat halte dan penyeberangan.", 11f, Pen.Ivory, 56f);
                    Press(0, "Akhiri hari ini", () => Do(() => s.EndDay()), true);
                    break;
                case ShiftPhase.DayDone:
                    Begin("Hari ke-" + s.Day + " selesai", s.Career.Title);
                    Result(s);
                    Press(1, "Garasi", Home);
                    Press(0, "Hari berikutnya", () => Do(() => s.NextDay()), true);
                    break;
            }
        }

        void Do(Action act)
        {
            act();
            Close();
            if (!ForPhase()) Resume();
        }

        /// <summary>Who carried more people this trip, and what that opens.</summary>
        void Contest(Shift s)
        {
            Level next = Level.Of(s.Career.level);
            pen.Display(!s.Won ? "Tetap di level " + s.Level.Number : s.Level.Number == Level.Last ? "Raja trayek " + s.Map.routeId : "Naik ke level " + next.Number, side, y, 27f, s.Won ? Pen.Citrus : Pen.Amber);
            y += 33f;
            Line(!s.Won ? !s.OnTime ? "Terlambat " + HudState.MinSec(-s.TimeLeft) + ". Level hanya naik kalau sampai " + s.Map.call + " sebelum waktu habis." : "Sopir lain membawa penumpang sama banyak atau lebih banyak. Ngetem sebentar di halte ramai bisa menambah penumpang." : s.Level.Number == Level.Last ? "Tidak ada sopir lain yang membawa penumpang sebanyak Anda." : next.Name + ": " + next.Rivals + " angkot saingan di jalan.", 10f, Pen.Ivory, 32f);
            Hud.Rivalry(pen, s, new DpRect(side, y + 13f, Wide, 5f));
            y += 26f;
        }

        void Result(Shift s)
        {
            Ledger l = s.Ledger;
            y += 6f;
            Costs(l);
            Row("Penumpang diantar", s.PassengersServed + "", Pen.Ivory);
            Row("Kondisi angkot", s.Damage.Condition + "%", s.Damage.Condition < 60 ? Pen.Red : Pen.Ivory);
            Row("Reputasi", s.Reputation + "%", s.Reputation < 60 ? Pen.Red : Pen.Ivory);
        }

        /// <summary>Only what really moved today.</summary>
        void Costs(Ledger l)
        {
            Row("Ongkos penumpang", Shift.Money(l.Revenue), Pen.Citrus);
            foreach (KeyValuePair<string, EntryType> cost in new[]
            {
                new KeyValuePair<string, EntryType>("Bensin", EntryType.Fuel), new KeyValuePair<string, EntryType>("Bengkel", EntryType.Repair), new KeyValuePair<string, EntryType>("Derek", EntryType.Tow),
                new KeyValuePair<string, EntryType>("Bantuan jalan", EntryType.Rescue), new KeyValuePair<string, EntryType>("Setoran", EntryType.Setoran), new KeyValuePair<string, EntryType>("Belanja", EntryType.Purchase), new KeyValuePair<string, EntryType>("Ganti rugi", EntryType.Settlement)
            })
                if (l.Total(cost.Value) > 0) Row(cost.Key, "-" + Shift.Money(l.Total(cost.Value)), Pen.Amber);
            if (l.Total(EntryType.FleetIncome) > 0) Row("Setoran armada", Shift.Money(l.Total(EntryType.FleetIncome)), Pen.Citrus);
            if (l.Total(EntryType.Compensation) > 0) Row("Ganti rugi diterima", Shift.Money(l.Total(EntryType.Compensation)), Pen.Citrus);
            if (l.Total(EntryType.Bonus) > 0) Row("Bonus predikat", Shift.Money(l.Total(EntryType.Bonus)), Pen.Citrus);
            Row("Laba bersih", Shift.Money(l.NetProfit), l.NetProfit < 0 ? Pen.Red : Pen.Citrus);
            Row("Uang", Shift.Money(l.Cash), Pen.Ivory);
        }
    }
}
