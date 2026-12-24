using System.Collections.Generic;
using System.Globalization;

namespace Angkot3D
{
    public enum DriverAction { Door, Engine, Reverse, Inspect, Refuel, Repair, Rescue, FinishRit }

    /// <summary>All HUD texts, read from the shift. The view only puts them on screen.</summary>
    public static class HudState
    {
        public static string Capacity(Shift s) { return s.Passengers.OnBoard + "/" + s.Rules.capacity; }
        public static string Fuel(Shift s) { return Shift.Liters(s.Fuel.Liters); }
        public static string Range(Shift s) { return "±" + s.RangeKm.ToString("0", CultureInfo.InvariantCulture) + " km"; }
        public static string Setoran(Shift s) { return Shift.Money(s.Ledger.Revenue) + " / " + Shift.Money(s.Rules.setoranTargetRp); }
        public static string Speed(Shift s) { return s.Car.Kmh.ToString("0", CultureInfo.InvariantCulture); }

        /// <summary>Up to three buttons that make sense right now, the most useful first.</summary>
        public static List<DriverAction> Actions(Shift s)
        {
            var list = new List<DriverAction>();
            if (!s.Car.Stopped) return list;
            if (s.Phase == ShiftPhase.MustInspect) list.Add(DriverAction.Inspect);
            if (s.Phase != ShiftPhase.Driving) return list;
            StopZone zone = s.Zone;
            if (s.Fuel.Empty) list.Add(DriverAction.Rescue);
            if (s.DoorOpen)
            {
                list.Add(DriverAction.Door);
                return list;
            }
            if (s.AtEnd && s.Passengers.SeatsTaken == 0) list.Add(DriverAction.FinishRit);
            else if (s.CanOpenDoor) list.Add(DriverAction.Door);
            if (zone != null && zone.Kind == StopKind.Fuel && !s.EngineOn) list.Add(DriverAction.Refuel);
            if (zone != null && zone.Kind == StopKind.Workshop && s.Damage.RepairEstimate > 0) list.Add(DriverAction.Repair);
            if (!s.Fuel.Empty) list.Add(DriverAction.Engine);
            if (s.EngineOn && list.Count < 3) list.Add(DriverAction.Reverse);
            return list;
        }

        public static string Label(DriverAction a, Shift s)
        {
            switch (a)
            {
                case DriverAction.Door: return s.DoorOpen ? "Tutup pintu" : "Buka pintu";
                case DriverAction.Engine: return s.EngineOn ? "Matikan" : "Nyalakan";
                case DriverAction.Reverse: return s.Car.Reverse ? "Maju" : "Mundur";
                case DriverAction.Inspect: return "Periksa";
                case DriverAction.Refuel: return "Isi bensin";
                case DriverAction.Repair: return "Perbaiki";
                case DriverAction.Rescue: return "Bantuan";
                default: return "Selesai rit";
            }
        }

        /// <summary>The one thing to do next.</summary>
        public static string Goal(Shift s, out Tone tone)
        {
            tone = Tone.Info;
            switch (s.Phase)
            {
                case ShiftPhase.MustInspect: tone = Tone.Bad; return "Berhenti dan periksa kendaraan";
                case ShiftPhase.Inspecting: return "Memeriksa kendaraan";
                case ShiftPhase.Refuelling: return "Mengantre dan mengisi bensin";
                case ShiftPhase.WaitingForRescue: return "Menunggu bensin darurat";
            }
            if (s.Fuel.Empty) { tone = Tone.Bad; return "Bensin habis, panggil bantuan"; }
            StopZone zone = s.Zone;
            if (s.DoorOpen) return s.Passengers.DoorBusy ? "Penumpang naik turun" : "Tutup pintu sebelum jalan";
            MapSignal line = s.Map.Signal("main");
            float toLine = line.z - s.Car.Z;
            if (s.Lights.Main == Light.Red && toLine > 0f && toLine < 45f) { tone = Tone.Bad; return "Lampu merah, berhenti"; }
            if (s.People.OnRoad && toLine > 0f && toLine < 30f) { tone = Tone.Warn; return "Dahulukan penyeberang"; }
            if (toLine > 0f && toLine < 48f && s.Car.X < -(s.Map.laneCentres[0] + s.Map.laneCentres[1]) / 2f) return "Sein kanan, pindah ke lajur kanan";
            if (zone != null && zone.Kind == StopKind.Restricted) { tone = Tone.Warn; return "Dilarang ngetem di sini"; }
            if (zone != null && zone.Kind == StopKind.Fuel) return s.EngineOn ? "Berhenti dan matikan mesin" : "Pilih jumlah bensin";
            foreach (string id in new[] { "A", "B", "END" })
            {
                float d = s.Graph.DistanceTo(id, s.Car.X, s.Car.Z);
                if (d < 0f) continue;
                int leave = s.Passengers.LeavingAt(id), wait = id == "END" ? 0 : s.Passengers.WaitingAt(id);
                if (id != "END" && leave + wait == 0) continue;
                if (d < 0.1f) return s.CanOpenDoor ? "Buka pintu" : "Berhenti di halte";
                string what = id == "END" ? "Menuju ujung segmen" : leave > 0 ? "Antar " + leave + " penumpang" : "Jemput penumpang";
                return what + ", " + d.ToString("0", CultureInfo.InvariantCulture) + " m";
            }
            return "Lewat dari ujung segmen, mundur perlahan";
        }
    }
}
