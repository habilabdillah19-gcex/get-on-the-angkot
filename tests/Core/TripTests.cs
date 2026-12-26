using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Angkot3D.Tests
{
    /// <summary>Whole trips with traffic, lights, crossings and passengers.</summary>
    [Parallelizable(ParallelScope.All)]
    public sealed class TripTests
    {
        [TestCase(1u)] [TestCase(2u)] [TestCase(3u)] [TestCase(4u)] [TestCase(5u)] [TestCase(6u)] [TestCase(7u)] [TestCase(8u)]
        [TestCase(1u, "07")] [TestCase(2u, "07")] [TestCase(3u, "07")] [TestCase(4u, "07")] [TestCase(5u, "07")] [TestCase(6u, "07")]
        public void T17_CompleteTripFromTheFirstTerminalToTheLast(uint seed, string route = "03")
        {
            Shift s = Fixture.Shift(seed, null, Weather.Clear, route);
            var visited = new HashSet<string>();
            var log = new List<string>();
            new BotDriver(s) { WantsFuel = true }.Drive(3600f, () =>
            {
                if (s.Zone != null && s.Car.Stopped) visited.Add(s.Zone.id);
                ShiftEvent e;
                while (s.TryNextEvent(out e)) log.Add(s.Clock.Text + " z=" + s.Car.Z.ToString("0") + " " + e.Text + " | " + e.Detail);
            });
            foreach (TrafficCar c in s.Traffic.Cars) if (Math.Abs(c.Z - s.Car.Z) < 40f) log.Add(c.Id + " " + c.Path.id + " " + c.Kind + " x=" + c.X.ToString("0.0") + " z=" + c.Z.ToString("0.0") + " v=" + c.Speed.ToString("0.0") + " " + c.State);
            string story = string.Join("\n", log);
            TestContext.WriteLine("x=" + s.Car.X + " z=" + s.Car.Z + " phase=" + s.Phase + " time=" + s.Clock.Text + "\n" + story);
            Assert.That(s.Phase, Is.EqualTo(ShiftPhase.RitDone), story);
            Assert.That(visited, Is.SupersetOf(new[] { "SPBU", "END" }));
            Assert.That(visited.Count, Is.GreaterThanOrEqualTo(6), "stops served on the way");
            Assert.That(s.Damage.Collisions, Is.Zero);
            Assert.That(s.Passengers.SeatsTaken, Is.Zero);
            Assert.That(s.Ledger.Revenue, Is.EqualTo(s.PassengersServed * s.Rules.fareRp).And.GreaterThanOrEqualTo(60000));
            Assert.That(s.Ledger.Total(EntryType.Fuel), Is.EqualTo(30000));
            Assert.That(s.Law.Count(Violation.RedLight), Is.Zero);
            Assert.That(s.Law.Count(Violation.LaneChangeWithoutSignal), Is.Zero);
        }
    }
}
