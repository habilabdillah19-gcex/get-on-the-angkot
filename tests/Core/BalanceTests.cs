using System;
using System.Linq;
using NUnit.Framework;

namespace Angkot3D.Tests
{
    /// <summary>What a careful driver gets out of a trip at each level. Run by name, it prints a table.</summary>
    [Parallelizable(ParallelScope.All)]
    public sealed class BalanceTests
    {
        [Test, Explicit]
        public void Table([Values(1, 5, 10, 15, 20)] int level, [Values(true)] bool everywhere, [Values(1u, 2u)] uint seed)
        {
            Shift start = Fixture.Shift(seed);
            start.Career.level = level;
            Shift s = Shift.Load(Fixture.Copy(start.Save()), Fixture.Rules(), Fixture.Map(), Fixture.Stations(), Fixture.Holidays());
            float t = 0f, still = 0f;
            var log = new System.Collections.Generic.List<string>();
            new BotDriver(s) { WantsFuel = true, Everywhere = everywhere }.Drive(4200f, () => { t += Shift.FixedStep; still = s.Car.Stopped ? still + Shift.FixedStep : 0f; if (still > 150f) { Stuck(s); throw new Exception("STUCK"); } ShiftEvent e; while (s.TryNextEvent(out e)) log.Add(s.Car.Z.ToString("0") + " " + e.Text + "|" + e.Detail); });
            Console.WriteLine("LEVEL " + level + (everywhere ? " all  " : " stops") + " seed " + seed + ": " + s.Phase + " z=" + s.Car.Z.ToString("0") + " min=" + (t / 60f).ToString("0") + " left=" + (s.TimeLeft / 60f).ToString("0.0") + " honks=" + s.Trip.honks + " waited=" + s.Trip.waited + " award=" + (s.Award == null ? "" : s.Award.Points + " " + s.Award.Title) + " mine=" + s.Taken + " rivals=" + s.RivalTaken + " rp=" + s.Ledger.Revenue + " rep=" + s.Reputation + " hits=" + s.Damage.Collisions + " laws=" + string.Join(",", s.Law.Counts));
        }

        static void Stuck(Shift s)
        {
            // the first vehicle of the queue that stands, and whoever is round it
            TrafficCar first = null;
            foreach (TrafficCar c in s.Traffic.Cars.Where(c => !c.Parked && c.Path.way > 0 && Math.Abs(c.X) < 6f && c.Z > s.Car.Z).OrderBy(c => c.Z))
            {
                if (c.Speed > 1f || c.Z - (first == null ? s.Car.Z : first.Z) > 25f) break;
                first = c;
            }
            float at = first == null ? s.Car.Z : first.Z;
            string near = string.Join("; ", s.Traffic.Cars.Where(c => Math.Abs(c.Z - at) < 14f).OrderBy(c => -c.Z).Select(c => c.Id + " " + c.Path.id + " " + c.Kind + (c.Rival ? " RIVAL" + c.PullTo : "") + (c.Parked ? " PARKED" : "") + " " + c.X.ToString("0.0") + "," + c.Z.ToString("0") + " v" + c.Speed.ToString("0.0") + " " + c.State));
            Console.WriteLine("STUCK level " + s.Level.Number + " x=" + s.Car.X.ToString("0.0") + " z=" + s.Car.Z.ToString("0") + " " + s.Phase + " door " + s.DoorOpen + " sig " + s.Signals.State + " | " + near);
        }
    }
}
