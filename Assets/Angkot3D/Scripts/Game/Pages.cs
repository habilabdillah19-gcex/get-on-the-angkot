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
        MapPicture picture;
        MapView map;

        public Action Resume = delegate { }, NewGame = delegate { }, SettingsChanged = delegate { };
        public Settings Settings;
        public bool Open { get { return veil != null; } }

        public void Use(RectTransform root, float dpHeight, Func<Shift> current, MapPicture mapPicture)
        {
            Close();
            parent = root;
            height = dpHeight;
            source = current;
            picture = mapPicture;
        }

        public void Close()
        {
            if (veil != null) Destroy(veil);
            veil = null;
            page = null;
            map = null;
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
            Begin("Get On The Angkot", "Trayek 03, Bubulak ke Baranangsiang", 0.38f);
            Line("Senja di Kapten Muslihat. Jemput penumpang di halte, antar sampai ujung segmen, dan bawa pulang setoran.", 11f, UiKit.Ivory, false, 50f);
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
            Begin("Peta segmen", "Jl. Kapten Muslihat, Bogor. Data peta © kontributor OpenStreetMap", 0.80f);
            // the whole street fits, from Jalan Merdeka at the bottom to Jalan Juanda at the top
            const float tall = 650f, wide = Wide + 28f;
            float h = Mathf.Max(260f, height - y - 170f);
            map = new MapView(page, picture, s.Map, new DpRect(180f - wide / 2f, y, wide, h), wide * tall / h, false, false, new Pt(0f, -132f));
            map.Refresh(s);
            y += h + 8f;
            foreach (StationOption o in s.FuelOptions()) Line(Hud.Station(o), 9f, o.Station.Modeled ? UiKit.Citrus : UiKit.Ivory, false, 13f);
            Press(0, "Tutup peta", () => Leave(Resume), true);
        }

        public void Fuel()
        {
            Shift s = source();
            int price = s.Rules.fuelPriceRpPerLiter, full = Mathf.FloorToInt(s.Fuel.Room);
            Begin("SPBU Veteran", "Isi " + Shift.Liters(s.Fuel.Liters) + " dari " + Shift.Liters(s.Rules.tankCapacityL));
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
