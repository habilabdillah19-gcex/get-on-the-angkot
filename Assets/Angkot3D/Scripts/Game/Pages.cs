using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Angkot3D
{
    /// <summary>Full-screen pages over the frozen street: start, pause, map, fuel, results, purchases.</summary>
    public sealed class Pages : MonoBehaviour
    {
        const float Side = 28f, Wide = 304f;
        RectTransform parent, page;
        GameObject veil;
        float height, y;
        Func<Shift> source;

        public Action Resume = delegate { }, NewGame = delegate { }, SettingsChanged = delegate { };
        public Settings Settings;
        public bool Open { get { return veil != null; } }

        public void Use(RectTransform root, float dpHeight, Func<Shift> current)
        {
            Close();
            parent = root;
            height = dpHeight;
            source = current;
        }

        public void Close()
        {
            if (veil != null) Destroy(veil);
            veil = null;
            page = null;
        }

        void Begin(string title, string sub, float dark = 0.72f)
        {
            Close();
            RectTransform cover = UiKit.Veil(title, parent, dark).rectTransform;
            veil = cover.gameObject;
            // the veil also covers the screen outside the safe area
            cover.offsetMin = new Vector2(-200f, -200f);
            cover.offsetMax = new Vector2(200f, 200f);
            page = UiKit.Fill("Content", cover);
            page.offsetMin = new Vector2(200f, 200f);
            page.offsetMax = new Vector2(-200f, -200f);
            y = 64f;
            Line(title, 20f, UiKit.Ivory, true, 28f);
            if (sub.Length > 0) Line(sub, 10f, UiKit.Citrus, false, 24f);
        }

        Text Line(string text, float size, Color color, bool bold = false, float step = 20f)
        {
            Text label = UiKit.Label("Line", page, new DpRect(Side, y, Wide, step), size, color, bold);
            label.text = text;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            y += step;
            return label;
        }

        void Row(string name, string value, Color color)
        {
            UiKit.Label("Name", page, new DpRect(Side, y, Wide, 15f), 11f, UiKit.Ivory).text = name;
            UiKit.Label("Value", page, new DpRect(Side, y, Wide, 15f), 11f, color, true, TextAnchor.UpperRight).text = value;
            y += 21f;
        }

        /// <summary>Buttons are counted from the bottom, 0 is the lowest.</summary>
        void Press(int fromBottom, string label, Action click, bool primary = false)
        {
            UiKit.Pill(label, page, new DpRect(Side, height - 84f - 62f * fromBottom, Wide, 50f), click, primary);
        }

        public void Welcome(bool canContinue)
        {
            Begin("Get On The Angkot", "Trayek 03, Baranangsiang ke Bubulak", 0.38f);
            Line("Senja di Terminal Baranangsiang. Jemput penumpang di sepanjang 8,7 km sampai Terminal Bubulak, dan bawa pulang setoran.", 11f, UiKit.Ivory, false, 50f);
            Press(canContinue ? 1 : 0, canContinue ? "Lanjutkan" : "Mulai narik", () => Leave(Resume), true);
            if (canContinue) Press(0, "Mulai dari awal", () => Leave(NewGame));
        }

        void Leave(Action next)
        {
            Close();
            next();
        }

        public void Pause()
        {
            Shift s = source();
            Begin("Berhenti sejenak", s.Clock.DayName + ", " + s.Clock.Text + ", hari ke-" + s.Day);
            Line(s.Demand.Summary, 10f, UiKit.Ivory, false, 30f);
            Row("Setoran", HudState.Setoran(s), UiKit.Citrus);
            Row("Uang", Shift.Money(s.Ledger.Cash), UiKit.Ivory);
            Row("Reputasi", s.Reputation + "%", s.Reputation < 60 ? UiKit.Red : UiKit.Ivory);
            Row("Peringatan", s.Law.Warnings + "", s.Law.Warnings > 0 ? UiKit.Amber : UiKit.Ivory);
            foreach (Violation v in Enum.GetValues(typeof(Violation)))
                if (s.Law.Count(v) > 0 && RuleEngine.Info(v).Reference.Length > 0) Line(RuleEngine.Info(v).Text + ": " + RuleEngine.Info(v).Reference, 9f, UiKit.Ivory, false, 24f);
            Press(3, Settings.leftHanded ? "Kendali: kidal" : "Kendali: biasa", () => Change(() => Settings.leftHanded = !Settings.leftHanded));
            Press(2, Settings.reducedMotion ? "Goyangan kamera: mati" : "Goyangan kamera: hidup", () => Change(() => Settings.reducedMotion = !Settings.reducedMotion));
            Press(1, Settings.highFrameRate ? "Gambar: 60 fps" : "Gambar: 30 fps, hemat baterai", () => Change(() => Settings.highFrameRate = !Settings.highFrameRate));
            Press(0, "Lanjutkan", () => Leave(Resume), true);
        }

        void Change(Action edit)
        {
            edit();
            SettingsChanged();
            Pause();
        }

        public void Map()
        {
            Shift s = source();
            Begin("Peta trayek 03", "Baranangsiang ke Bubulak, 8,7 km. Data peta © kontributor OpenStreetMap", 0.86f);
            const float wide = Wide + 28f;
            float h = RouteView.Height(s.Map, wide);
            new RouteView(page, s, new DpRect(180f - wide / 2f, y, wide, h));
            y += h + 6f;
            // the same numbers as on the map, in two columns
            int number = 0, rows = 0;
            foreach (StopZone stop in s.Map.stops) if (stop.Boarding) rows++;
            rows = (rows + 1) / 2;
            foreach (StopZone stop in s.Map.stops)
            {
                if (!stop.Boarding) continue;
                bool passed = stop.z + stop.halfZ < s.Car.Z;
                int waiting = passed || stop.Kind == StopKind.End ? 0 : s.Passengers.WaitingAt(stop.id);
                Text label = UiKit.Label("Stop", page, new DpRect(Side + number / rows * (Wide / 2f + 4f), y + number % rows * 14f, Wide / 2f, 13f), 9f, passed ? new Color(UiKit.Ivory.r, UiKit.Ivory.g, UiKit.Ivory.b, 0.5f) : waiting > 0 ? UiKit.Citrus : UiKit.Ivory);
                number++;
                label.text = number + "  " + stop.label.Split(',')[0] + (waiting > 0 ? ", " + waiting + " menunggu" : "");
            }
            y += rows * 14f + 8f;
            foreach (StationOption o in s.FuelOptions()) Line(Hud.Station(o), 9f, o.Station.Modeled ? UiKit.Citrus : UiKit.Ivory, false, 13f);
            Press(0, "Tutup peta", () => Leave(Resume), true);
        }

        public void Fuel()
        {
            Shift s = source();
            int price = s.Rules.fuelPriceRpPerLiter, full = Mathf.FloorToInt(s.Fuel.Room);
            Begin(s.Map.First(StopKind.Fuel).label, "Isi " + Shift.Liters(s.Fuel.Liters) + " dari " + Shift.Liters(s.Rules.tankCapacityL));
            Row("Uang", Shift.Money(s.Ledger.Cash), UiKit.Ivory);
            Row("Harga simulasi", Shift.Money(price) + " per liter", UiKit.Ivory);
            var amounts = new List<int>();
            foreach (int l in new[] { full, 5, 3 })
                if (l > 0 && l <= full && l * price <= s.Ledger.Cash && !amounts.Contains(l)) amounts.Add(l);
            if (amounts.Count == 0) Line(full < 1 ? "Tangki sudah penuh." : "Uang belum cukup untuk 3 liter.", 11f, UiKit.Amber);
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
            Shift s = source();
            switch (s.Phase)
            {
                case ShiftPhase.RitDone:
                    Begin("Rit " + s.Rit + " selesai", s.Clock.Text + ", hari ke-" + s.Day);
                    Result(s);
                    Press(1, "Rit berikutnya", () => Do(() => s.NextRit()), true);
                    Press(0, "Pulang, setor", () => Do(() => s.EndDay()));
                    return true;
                case ShiftPhase.Towed:
                    Begin("Angkot diderek", "Belum aman untuk jalan");
                    Result(s);
                    Press(1, s.Damage.RepairEstimate > 0 ? "Perbaiki, " + Shift.Money(s.Damage.RepairEstimate) : "Rit berikutnya", () => Do(() => { if (s.Damage.RepairEstimate > 0) s.RepairAtWorkshop(); else s.NextRit(); }), true);
                    Press(0, "Akhiri hari ini", () => Do(() => s.EndDay()));
                    return true;
                case ShiftPhase.Incident:
                    Begin("Narik dihentikan", "Ada pejalan kaki tersenggol");
                    Line("Semua orang selamat dan bantuan sudah dipanggil. Kurangi kecepatan di dekat halte dan penyeberangan.", 11f, UiKit.Ivory, false, 56f);
                    Press(0, "Akhiri hari ini", () => Do(() => s.EndDay()), true);
                    return true;
                case ShiftPhase.DayDone:
                    Begin("Hari ke-" + s.Day + " selesai", s.Career.Title);
                    Result(s);
                    Press(1, "Belanja dan armada", Shop);
                    Press(0, "Hari berikutnya", () => Do(() => s.NextDay()), true);
                    return true;
                default: return false;
            }
        }

        void Do(Action act)
        {
            act();
            Close();
            if (!ForPhase()) Resume();
        }

        void Result(Shift s)
        {
            Ledger l = s.Ledger;
            y += 6f;
            Row("Ongkos penumpang", Shift.Money(l.Revenue), UiKit.Citrus);
            foreach (KeyValuePair<string, EntryType> cost in new[]
            {
                new KeyValuePair<string, EntryType>("Bensin", EntryType.Fuel), new KeyValuePair<string, EntryType>("Bengkel", EntryType.Repair), new KeyValuePair<string, EntryType>("Derek", EntryType.Tow),
                new KeyValuePair<string, EntryType>("Bantuan jalan", EntryType.Rescue), new KeyValuePair<string, EntryType>("Setoran", EntryType.Setoran), new KeyValuePair<string, EntryType>("Belanja", EntryType.Purchase)
            })
                if (l.Total(cost.Value) > 0) Row(cost.Key, "-" + Shift.Money(l.Total(cost.Value)), UiKit.Amber);
            if (l.Total(EntryType.FleetIncome) > 0) Row("Setoran armada", Shift.Money(l.Total(EntryType.FleetIncome)), UiKit.Citrus);
            Row("Laba bersih", Shift.Money(l.NetProfit), l.NetProfit < 0 ? UiKit.Red : UiKit.Citrus);
            Row("Uang", Shift.Money(l.Cash), UiKit.Ivory);
            Row("Penumpang diantar", s.PassengersServed + "", UiKit.Ivory);
            Row("Kondisi angkot", s.Damage.Condition + "%", s.Damage.Condition < 60 ? UiKit.Red : UiKit.Ivory);
            Row("Reputasi", s.Reputation + "%", s.Reputation < 60 ? UiKit.Red : UiKit.Ivory);
        }

        void Shop()
        {
            Shift s = source();
            Begin("Belanja dan armada", s.Career.Title + ", uang " + Shift.Money(s.Ledger.Cash));
            var names = new[] { "Beli angkot sendiri", "Rem lebih pakem", "Servis mesin, lebih irit", "Jok lebih nyaman", "Tambah angkot armada" };
            for (int i = 0; i < names.Length; i++)
            {
                var item = (Upgrade)i;
                bool has = s.Career.Has(item);
                UiKit.Pill(names[i] + (has ? ", sudah ada" : ", " + Shift.Money(Career.Price(item, s.Rules))), page, new DpRect(Side, y, Wide, 48f), () => { if (!has && s.Buy(item)) Shop(); });
                y += 58f;
            }
            Press(0, "Kembali", () => { Close(); ForPhase(); }, true);
        }
    }
}
