using System;
using System.Collections.Generic;
using System.Globalization;

namespace Angkot3D
{
    public enum DriverAction { Door, Engine, Reverse, Inspect, Refuel, Repair, Rescue, FinishRit, DriveOn, PayDamage, RefusePay, Sorry, Call }

    /// <summary>One status bar: how full it is, how good that is, and a short value beside the name.</summary>
    public readonly struct HudBar
    {
        public readonly string Name, Value;
        public readonly float Share;
        public readonly Tone Tone;
        public HudBar(string name, string value, float share, Tone tone) { Name = name; Value = value; Share = Mathx.Clamp01(share); Tone = tone; }
    }

    /// <summary>All HUD texts, read from the shift. The view only puts them on screen.</summary>
    public static class HudState
    {
        public static string Capacity(Shift s) { return s.Passengers.OnBoard + "/" + s.Rules.capacity; }
        public static string Fuel(Shift s) { return Shift.Liters(s.Fuel.Liters); }
        public static string Range(Shift s) { return "±" + s.RangeKm.ToString("0", CultureInfo.InvariantCulture) + " km"; }
        public static string Setoran(Shift s) { return Shift.Money(s.Ledger.Revenue) + " / " + Shift.Money(s.Rules.setoranTargetRp); }
        /// <summary>The face beside the patience bar, and its colour.</summary>
        public static Feeling Mood(Shift s, out Tone tone)
        {
            Feeling f = s.Passengers.Mood;
            tone = f == Feeling.Angry ? Tone.Bad : f == Feeling.Scared ? Tone.Warn : f == Feeling.Happy ? Tone.Good : Tone.Info;
            return f;
        }

        /// <summary>Colour of the speed: amber at the limit, red above it.</summary>
        public static Tone SpeedTone(Shift s) { return s.Speeding ? Tone.Bad : s.Car.Kmh > s.SpeedLimit ? Tone.Warn : Tone.Info; }

        public const int BarCount = 6;

        /// <summary>The status bars, row by row in two columns.</summary>
        public static void Bars(Shift s, HudBar[] bars)
        {
            float calm = s.Passengers.AveragePatience, push = s.RoadPressure, target = s.Rules.setoranTargetRp;
            int whole = s.Damage.Condition, cost = s.Damage.RepairEstimate;
            bars[0] = new HudBar("Penumpang", Capacity(s), s.Passengers.OnBoard / (float)s.Rules.capacity, s.Passengers.OnBoard >= s.Rules.capacity ? Tone.Warn : Tone.Good);
            bars[1] = new HudBar("Kesabaran", "", calm / 100f, calm < 50f ? Tone.Bad : calm < 70f ? Tone.Warn : Tone.Good);
            bars[2] = new HudBar("Bensin", Range(s), s.Fuel.Liters / s.Rules.tankCapacityL, s.Fuel.Liters <= s.Rules.reserveLiters ? Tone.Bad : s.Fuel.Low || s.Fuel.Liters < 0.1f * s.Rules.tankCapacityL ? Tone.Warn : Tone.Good);
            bars[3] = new HudBar("Kondisi angkot", cost > 0 ? Shift.Money(cost) : "", whole / 100f, whole < 60 ? Tone.Bad : whole < 90 ? Tone.Warn : Tone.Good);
            bars[4] = new HudBar("Tekanan jalan", "", push / 100f, push > 75f ? Tone.Bad : push > 45f ? Tone.Warn : Tone.Good);
            bars[5] = new HudBar("Setoran", "", target > 0f ? s.Ledger.Revenue / target : 1f, Tone.Good);
        }

        public static string Speed(Shift s) { return s.Car.Kmh.ToString("0", CultureInfo.InvariantCulture); }

        /// <summary>The street and the landmark beside the angkot.</summary>
        public static string Place(Shift s)
        {
            Landmark near = null;
            float best = 70f;
            foreach (Landmark mark in s.Map.landmarks)
            {
                float d = Math.Abs(mark.z - s.Car.Z);
                if (d >= best) continue;
                best = d;
                near = mark;
            }
            return s.Map.Section(s.Car.Z).name + (near == null ? "" : ", " + near.label + (near.x < 0f ? " di kiri" : " di kanan"));
        }

        public static string Metres(float m) { return m < 950f ? m.ToString("0", CultureInfo.InvariantCulture) + " m" : (m / 1000f).ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " km"; }

        /// <summary>Up to three buttons that make sense right now, the most useful first.</summary>
        public static List<DriverAction> Actions(Shift s)
        {
            var list = new List<DriverAction>();
            if (s.CanStepOut) list.Add(DriverAction.Inspect);
            if (s.CanSaySorry && !s.CanStepOut) list.Add(DriverAction.Sorry);
            if (!s.Car.Stopped) return list;
            if (s.Phase == ShiftPhase.MustInspect) {
                if (s.Encounter == null) list.Add(DriverAction.Inspect);
                else if (s.Encounter.Person == null) list.Add(DriverAction.DriveOn);
            }
            if (s.Phase == ShiftPhase.Settling)
            {
                list.Add(DriverAction.PayDamage);
                list.Add(DriverAction.RefusePay);
            }
            if (s.Phase != ShiftPhase.Driving) return list;
            StopZone zone = s.Zone;
            if (s.Fuel.Empty) list.Add(DriverAction.Rescue);
            if (s.DoorOpen)
            {
                list.Add(DriverAction.Door);
                if (s.CanCallOut) list.Add(DriverAction.Call);
                return list;
            }
            if (s.AtEnd && s.Passengers.SeatsTaken == 0) list.Add(DriverAction.FinishRit);
            else if (s.CanOpenDoor) list.Add(DriverAction.Door);
            if (zone != null && zone.Kind == StopKind.Fuel && !s.EngineOn && list.Count < 3) list.Add(DriverAction.Refuel);
            if (zone != null && zone.Kind == StopKind.Workshop && s.Damage.RepairEstimate > 0 && list.Count < 3) list.Add(DriverAction.Repair);
            if (!s.Fuel.Empty && list.Count < 3) list.Add(DriverAction.Engine);
            if (s.EngineOn && list.Count < 3) list.Add(DriverAction.Reverse);
            return list;
        }

        public static string Label(DriverAction a, Shift s)
        {
            switch (a)
            {
                case DriverAction.Door: return s.DoorOpen ? "Tutup pintu" : "Buka pintu";
                case DriverAction.Engine: return s.EngineOn ? "Matikan" : "Nyalakan";
                case DriverAction.Reverse: return ""; // the button shows an R, lit while reverse is in
                case DriverAction.Inspect: return s.CanStepOut ? "Turun" : "Periksa";
                case DriverAction.DriveOn: return "Jalan terus";
                case DriverAction.PayDamage: return "Bayar " + (s.Encounter == null ? "" : s.Encounter.AmountRp / 1000 + " rb");
                case DriverAction.RefusePay: return "Tolak";
                case DriverAction.Sorry: return "Maaf";
                case DriverAction.Call: return "Panggil";
                case DriverAction.Refuel: return "Isi bensin";
                case DriverAction.Repair: return "Perbaiki";
                case DriverAction.Rescue: return "Bantuan";
                default: return "Selesai rit";
            }
        }

        /// <summary>Minutes and seconds.</summary>
        public static string MinSec(float seconds) { int s = (int)Math.Max(0f, seconds); return s / 60 + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture); }

        /// <summary>The countdown at the top: what is left of the section, or with a plus how late it is.</summary>
        public static string Countdown(Shift s) { return s.TimeLeft >= 0f ? MinSec((float)Math.Ceiling(s.TimeLeft - 0.01f)) : "+" + MinSec((float)Math.Round(-s.TimeLeft)); }
        public static Tone CountdownTone(Shift s) { return s.TimeLeft < 30f ? Tone.Bad : s.TimeLeft < 120f ? Tone.Warn : Tone.Info; }

        static string Waiting(Shift s, out Tone tone)
        {
            tone = Tone.Info;
            if (s.AtEnd) return s.Passengers.SeatsTaken > 0 ? "Semua penumpang turun" : "Tutup pintu";
            if (s.Passengers.DoorBusy) return "Penumpang naik turun";
            if (s.NgetemFor < 4f) return "Tunggu penumpang atau tutup pintu";
            int walking = s.Passengers.Walking;
            bool over = s.NgetemFor > s.NgetemLimit;
            tone = s.NgetemStage == 2 || over ? Tone.Bad : s.NgetemStage == 1 ? Tone.Warn : Tone.Info;
            string how = s.Passengers.SeatsTaken >= s.Rules.capacity ? "sudah penuh, jalan" : walking > 0 ? walking + " orang mendekat" : s.Passengers.OnBoard == 0 ? "angkot kosong" : s.NgetemStage == 2 ? "isi angkot marah" : s.NgetemStage == 1 ? "isi angkot gelisah" : "isi angkot masih sabar";
            return "Ngetem " + MinSec(s.NgetemFor) + ", " + how;
        }

        /// <summary>The one thing to do next.</summary>
        public static string Goal(Shift s, out Tone tone)
        {
            tone = Tone.Info;
            switch (s.Phase)
            {
                case ShiftPhase.MustInspect: tone = Tone.Bad; return s.Encounter == null ? "Berhenti dan periksa kendaraan" : s.Encounter.Person != null ? "Turun dan tolong penyeberang" : "Turun dan selesaikan baik-baik";
                case ShiftPhase.OnFoot: return s.Encounter == null || s.Encounter.Step == EncounterStep.Returning ? "Kembali ke angkot" : s.Encounter.Step == EncounterStep.Walking ? s.Encounter.Person != null ? "Menolong penyeberang" : "Menghampiri pengemudi lain" : "Bicara baik-baik";
                case ShiftPhase.Settling: tone = Tone.Warn; return "Bayar ganti rugi atau tolak";
                case ShiftPhase.Inspecting: return "Memeriksa kendaraan";
                case ShiftPhase.Refuelling: return "Mengantre dan mengisi bensin";
                case ShiftPhase.WaitingForRescue: return "Menunggu bensin darurat";
            }
            if (s.Fuel.Empty) { tone = Tone.Bad; return "Bensin habis, panggil bantuan"; }
            if (s.Encounter != null && s.Encounter.Fault) { tone = Tone.Bad; return s.Car.Stopped ? "Turun dan minta maaf" : "Berhenti, ada yang terserempet"; }
            if (s.Speeding) { tone = Tone.Bad; return "Kurangi kecepatan, batas " + s.SpeedLimit + " km/jam"; }
            StopZone zone = s.Zone;
            Passenger caller = s.Passengers.Caller;
            if (s.DoorOpen) return Waiting(s, out tone);
            if (zone != null && zone.Kind == StopKind.Restricted) { tone = Tone.Warn; return "Dilarang ngetem di sini"; }
            if (zone != null && zone.Kind == StopKind.Fuel) return s.EngineOn ? "Berhenti dan matikan mesin" : "Pilih jumlah bensin";
            if (s.Car.Stopped && s.AtKerb && !s.AtStop && s.Passengers.InReach(s.Car) > 0) return "Buka pintu, ada penumpang";
            if (caller != null)
            {
                float left = caller.dropZ - s.Car.Z;
                if (left > 30f) return "\u201cKiri, Bang!\u201d Menepi dalam " + Metres(left);
                return s.Car.Stopped && s.CanOpenDoor ? "Buka pintu, penumpang turun" : "Sein kiri, menepi, lalu berhenti";
            }
            foreach (StopZone stop in s.Map.stops)
            {
                if (!stop.Boarding) continue;
                float d = s.Map.DistanceTo(stop.id, s.Car.X, s.Car.Z);
                if (d < 0f) continue;
                bool end = stop.Kind == StopKind.End;
                int leave = s.Passengers.LeavingAt(stop.id), wait = end ? 0 : s.Passengers.WaitingAt(stop.id);
                if (!end && leave + wait == 0) continue;
                if (d < 0.1f) return s.CanOpenDoor ? "Buka pintu" : end ? "Berhenti di terminal" : "Berhenti di halte";
                string what = end ? "Menuju Terminal Bubulak" : leave > 0 ? "Antar " + leave + " ke " + stop.label : "Jemput di " + stop.label;
                return what + ", " + Metres(d);
            }
            return "Terminal terlewat, mundur perlahan";
        }
    }
}
