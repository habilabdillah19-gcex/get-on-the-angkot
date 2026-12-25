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
        public void Table([Values(1, 5, 10, 15, 20)] int level, [Values(false, true)] bool everywhere, [Values(1u, 2u)] uint seed)
        {
            Shift start = Fixture.Shift(seed);
            start.Career.level = level;
            Shift s = Shift.Load(Fixture.Copy(start.Save()), Fixture.Rules(), Fixture.Map(), Fixture.Stations(), Fixture.Holidays());
            float t = 0f, still = 0f;
            var log = new System.Collections.Generic.List<string>();
            new BotDriver(s) { WantsFuel = true, Everywhere = everywhere }.Drive(4200f, () => { t += Shift.FixedStep; still = s.Car.Stopped ? still + Shift.FixedStep : 0f; if (still > 150f && still < 150f + Shift.FixedStep) Stuck(s); ShiftEvent e; while (s.TryNextEvent(out e)) log.Add(s.Car.Z.ToString("0") + " " + e.Text + "|" + e.Detail); });
            Console.WriteLine("LEVEL " + level + (everywhere ? " all  " : " stops") + " seed " + seed + ": " + s.Phase + " z=" + s.Car.Z.ToString("0") + " min=" + (t / 60f).ToString("0") + " mine=" + s.Taken + " rivals=" + s.RivalTaken + " rp=" + s.Ledger.Revenue + " rep=" + s.Reputation + " hits=" + s.Damage.Collisions + " laws=" + string.Join(",", s.Law.Counts));
        }

        static void Stuck(Shift s)
        {
            string near = string.Join("; ", s.Traffic.Cars.Where(c => Math.Abs(c.Z - s.Car.Z) < 30f && c.X < 0.5f).OrderBy(c => -c.Z).Select(c => c.Id + " " + c.Path.id + " " + c.Kind + (c.Rival ? " RIVAL" : "") + (c.Parked ? " PARKED" : "") + " " + c.X.ToString("0.0") + "," + c.Z.ToString("0") + " v" + c.Speed.ToString("0.0") + " " + c.State));
            Console.WriteLine("STUCK level " + s.Level.Number + " x=" + s.Car.X.ToString("0.0") + " z=" + s.Car.Z.ToString("0") + " " + s.Phase + " door " + s.DoorOpen + " sig " + s.Signals.State + " | " + near);
        }
    }
}
