using System;
using System.Linq;
using NUnit.Framework;

namespace Angkot3D.Tests
{
    /// <summary>Route 07 beside 03: its map, and moving the angkot from one route to the other.</summary>
    [Parallelizable(ParallelScope.All)]
    public sealed class RouteChoiceTests
    {
        [Test]
        public void Route07LiesInItsTrueOrderAndLength()
        {
            RouteMap map = Fixture.Map("07");
            string[] streets = { "Perintis", "Sumeru", "Mawar", "Merdeka", "Martadinata", "Pemuda", "Dadali", "Ahmad Yani", "Tubun", "Kedung Halang" };
            Assert.That(map.sections.Length, Is.EqualTo(streets.Length));
            for (int i = 0; i < streets.Length; i++)
            {
                Assert.That(map.sections[i].name, Does.Contain(streets[i]));
                if (i > 0) Assert.That(map.sections[i].minZ, Is.EqualTo(map.sections[i - 1].maxZ));
            }
            Assert.That(map.RouteLength, Is.EqualTo(8370f).Within(5f));
            Assert.That(map.start + ", " + map.finish, Is.EqualTo("Terminal Merdeka, Ciparigi"));
            float heading;
            Pt from = map.TruePlace(map.startZ, out heading), to = map.TruePlace(map.endZ, out heading);
            Assert.That(to.z - from.z, Is.GreaterThan(5000f), "Ciparigi lies in the north");
        }

        [Test]
        public void EveryMapIsFitToDrive([Values("03", "07")] string route)
        {
            RouteMap map = Fixture.Map(route);
            Assert.That(map.routeId, Is.EqualTo(route));
            Assert.That(map.legs.Last(), Is.EqualTo("END"));
            Assert.That(map.legs.Select(l => map.Stop(l).z), Is.Ordered.Ascending);
            foreach (string busy in map.busy) Assert.That(map.Stop(busy).Boarding, busy);
            foreach (StopZone s in map.stops)
            {
                Assert.That(map.roads.Concat(map.forecourts).Any(r => r.Contains(s.x, s.z)), s.id);
                Pt push;
                var parked = new Box(new Pt(s.x, s.z), 0f, VehicleModel.Length, VehicleModel.Width);
                Assert.That(map.walls.Any(w => parked.Overlaps(w.Box, out push)), Is.False, s.id);
                if (s.Boarding) Assert.That(map.sidewalks.Any(w => w.Contains(s.waitX, s.waitZ)), "people wait on the pavement at " + s.id);
            }
            foreach (MapRect b in map.buildings) Assert.That(Math.Min(Math.Abs(b.minX), Math.Abs(b.maxX)), Is.GreaterThan(map.roadHalfWidth + 2.5f), b.id);
            StopZone fuel = map.First(StopKind.Fuel);
            FuelStation own = Fixture.Stations(route).stations.Single(s => s.stopId == fuel.id);
            Assert.That(own.referenceKm, Is.EqualTo((fuel.z - map.startZ) / 1000f).Within(0.1f));
            foreach (TrafficPath p in map.traffic) foreach (Halt h in p.halts) Assert.That(map.signals.Any(s => s.id == h.signal), p.id);
        }

        [Test]
        public void SideTrafficOfRoute07FindsItsWayWithoutTouching([Values(1200f, 2700f, 5480f, 5950f)] float z)
        {
            Shift s = Fixture.Shift(5, null, Weather.Clear, "07");
            s.Passengers.Spawning = false;
            // the angkot is out of the way
            s.Car.Place(-14f, z, 0f);
            int gone = 0;
            var seen = new System.Collections.Generic.HashSet<string>();
            Fixture.Run(s, 1f, new DriverInput(0f, 0f, 1f));
            for (int i = 0; i < 9000; i++)
            {
                HeadlessPhysics.Step(s, new DriverInput(0f, 0f, 1f));
                TrafficCar[] all = s.Traffic.Cars.Where(c => c.Kind != CarKind.Motor).ToArray();
                foreach (TrafficCar c in all) if (seen.Add(c.Id)) gone++;
                if (i % 25 > 0) continue;
                for (int a = 0; a < all.Length; a++)
                    for (int b = a + 1; b < all.Length; b++)
                    {
                        Pt push;
                        if (all[a].Box.Overlaps(all[b].Box, out push) && push.Length > 0.35f) Assert.Fail(all[a].Path.id + " in " + all[b].Path.id + " at " + all[a].X.ToString("0.0") + ", " + all[a].Z.ToString("0") + " and " + all[b].X.ToString("0.0") + ", " + all[b].Z.ToString("0"));
                    }
            }
            Assert.That(gone, Is.GreaterThan(80), "the street keeps moving");
        }

        static Shift Move(Shift s, string route) { return s.OnRoute(Fixture.Map(route), Fixture.Stations(route), Fixture.Holidays()); }

        [Test]
        public void AnotherRouteKeepsTheDriverAndHisMoney()
        {
            SaveData data = Fixture.Shift(4).Save();
            data.condition = 80;
            Shift s = Shift.Load(data, Fixture.Rules(), Fixture.Map(), Fixture.Stations(), Fixture.Holidays());
            s.Career.level = 6;
            s.Career.engine = true;
            s.Car.Place(-4.15f, 3000f, 0f);
            int cash = s.Ledger.Cash, condition = s.Damage.Condition;
            float fuel = s.Fuel.Liters;
            Shift next = Move(s, "07");
            Assert.That(next.Map.routeId, Is.EqualTo("07"));
            Assert.That(next.Car.Z, Is.EqualTo(next.Map.startZ));
            Assert.That(next.RouteProgress, Is.Zero);
            Assert.That(new[] { next.Ledger.Cash, next.Career.level, next.Damage.Condition, next.Day, next.Rit }, Is.EqualTo(new[] { cash, 6, condition, s.Day, s.Rit }));
            Assert.That(next.Career.engine, Is.True);
            Assert.That(next.Fuel.Liters, Is.EqualTo(fuel).Within(0.001f));
            Assert.That(next.Clock.Now, Is.GreaterThan(s.Clock.Now), "the drive to the other terminal takes time");
            Assert.That(next.TimeLeft, Is.EqualTo(next.Rules.sectionSeconds));
            Assert.That(next.Phase, Is.EqualTo(ShiftPhase.Driving));
            foreach (Passenger p in next.Passengers.All) Assert.DoesNotThrow(() => next.Map.Stop(p.destinationStopId), p.destinationStopId);
            Assert.That(Move(next, "03").Map.routeId, Is.EqualTo("03"), "and back");
        }

        [Test]
        public void TheRouteIsInTheSaveAndOldSavesAreOn03()
        {
            Assert.That(new SaveData().route, Is.EqualTo("03"));
            SaveData data = Fixture.Copy(Fixture.Shift(4, null, Weather.Clear, "07").Save());
            Assert.That(data.route, Is.EqualTo("07"));
            Assert.That(Shift.Load(data, Fixture.Rules(), Fixture.Map("07"), Fixture.Stations("07"), Fixture.Holidays()).Map.routeId, Is.EqualTo("07"));
            Assert.Throws<InvalidOperationException>(() => Shift.Load(data, Fixture.Rules(), Fixture.Map(), Fixture.Stations(), Fixture.Holidays()));
        }

        [Test]
        public void NobodyChangesRouteToGetAwayFromAnAccident()
        {
            SaveData data = Fixture.Shift(4).Save();
            data.mustInspect = true;
            Shift s = Shift.Load(data, Fixture.Rules(), Fixture.Map(), Fixture.Stations(), Fixture.Holidays());
            Assert.That(s.CanChangeRoute, Is.False);
            Assert.Throws<InvalidOperationException>(() => Move(s, "07"));
        }

        [Test]
        public void TheDriverCallsOutTheRightPlace()
        {
            Shift s = Fixture.Shift(4, null, Weather.Clear, "07");
            s.Traffic.Spawning = s.Passengers.Spawning = false;
            s.Passengers.Restore(new Passenger[0], 1);
            Fixture.PutAt(s, "MAWAR");
            Fixture.Run(s, 1f, new DriverInput(0f, 0f, 1f));
            s.PressSignal(TurnSignal.Left);
            s.ToggleDoor();
            Fixture.Run(s, 3f, new DriverInput(0f, 0f, 1f));
            ShiftEvent e;
            while (s.TryNextEvent(out e)) { }
            s.CallOut();
            Assert.That(s.TryNextEvent(out e) ? e.Text : "", Does.Contain("Ciparigi"));
            Assert.That(s.SectionGoal, Is.EqualTo("GOR Pajajaran"));
        }
    }
}
