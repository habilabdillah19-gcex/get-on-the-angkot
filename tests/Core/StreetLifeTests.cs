using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Angkot3D.Tests
{
    /// <summary>What other people on the street do to the angkot, and that nobody appears or vanishes in view.</summary>
    [Parallelizable(ParallelScope.All)]
    public sealed class StreetLifeTests
    {
        static readonly DriverInput Brake = new DriverInput(0f, 0f, 1f);

        static List<string> News(Shift s)
        {
            var list = new List<string>();
            ShiftEvent e;
            while (s.TryNextEvent(out e)) list.Add(e.Text);
            return list;
        }

        /// <summary>True when a house or hedge stands between two points.</summary>
        static bool Hidden(RouteMap map, Pt a, Pt b)
        {
            Pt d = b - a;
            foreach (MapRect r in map.buildings)
            {
                float t0 = 0f, t1 = 1f;
                if (Cut(a.x, d.x, r.minX, r.maxX, ref t0, ref t1) && Cut(a.z, d.z, r.minZ, r.maxZ, ref t0, ref t1)) return true;
            }
            return false;
        }

        static bool Cut(float a, float d, float min, float max, ref float t0, ref float t1)
        {
            if (Math.Abs(d) < 1e-5f) return a >= min && a <= max;
            float p = (min - a) / d, q = (max - a) / d;
            t0 = Math.Max(t0, Math.Min(p, q));
            t1 = Math.Min(t1, Math.Max(p, q));
            return t0 <= t1;
        }

        /// <summary>The far plane of the game camera. Nothing further away is drawn.</summary>
        const float FarPlane = 320f;

        [TestCase(1u, 100f)] [TestCase(2u, 1500f)] [TestCase(3u, 2150f)] [TestCase(4u, 3400f)] [TestCase(5u, 3850f)] [TestCase(6u, 7900f)]
        [TestCase(1u, 140f, "07")] [TestCase(2u, 900f, "07")] [TestCase(3u, 2500f, "07")] [TestCase(4u, 5250f, "07")] [TestCase(5u, 5760f, "07")] [TestCase(6u, 8000f, "07")]
        public void NobodyVanishesOrAppearsInView(uint seed, float from, string route = "03")
        {
            Shift s = Fixture.Shift(seed, null, Weather.Clear, route);
            s.Car.Place(s.Map.Section(from).own[0], from, 0f);
            var known = new Dictionary<string, Pt>();
            bool started = false;
            Func<Pt, bool> unseen = p => Math.Abs(p.z - s.Car.Z) > (p.z > s.Car.Z ? FarPlane : 160f) || Hidden(s.Map, s.Car.Position, p);
            new BotDriver(s).Drive(150f, () =>
            {
                var now = s.Traffic.Cars.ToDictionary(c => c.Id, c => c.Position);
                foreach (KeyValuePair<string, Pt> c in now)
                {
                    Pt before;
                    if (known.TryGetValue(c.Key, out before)) Assert.That((c.Value - before).Length, Is.LessThan(0.6f), c.Key + " jumps");
                    else if (started) Assert.That(unseen(c.Value), Is.True, c.Key + " appears at " + c.Value.x + ", " + c.Value.z + " seen from " + s.Car.Z);
                }
                foreach (KeyValuePair<string, Pt> c in known)
                    if (!now.ContainsKey(c.Key)) Assert.That(unseen(c.Value), Is.True, c.Key + " vanishes at " + c.Value.x + ", " + c.Value.z + " seen from " + s.Car.Z);
                known = now;
                started = true;
            });
            // Jl. RE. Martadinata is a quiet one-way street
            Assert.That(known.Count, Is.GreaterThan(route == "03" ? 30 : 15));
        }

        [Test]
        public void PeopleCrossTheRoadAndNobodyIsHit()
        {
            RouteMap map = Fixture.Map();
            Assert.That(map.crossings.Length, Is.GreaterThanOrEqualTo(15));
            Assert.That(map.crossings.Count(c => c.z > 4100f), Is.GreaterThanOrEqualTo(5), "also on the western half of the route");
            foreach (Crossing c in map.crossings.Where(q => q.signal.Length == 0))
            {
                Shift s = Fixture.Shift(3);
                s.Passengers.Spawning = false;
                // the angkot waits at the kerb and watches
                s.Car.Place(-4.25f, c.z - 40f, 0f);
                var crossed = new HashSet<string>();
                for (int i = 0; i < 2500; i++)
                {
                    HeadlessPhysics.Step(s, Brake);
                    foreach (Pedestrian p in s.People.People)
                    {
                        if (p.At != c && Math.Abs(p.Z - c.z) > 8f) continue;
                        if (Math.Abs(p.X) < 0.3f) crossed.Add(p.Id);
                        Pt push;
                        var body = new Box(new Pt(p.X, p.Z), 0f, 0.4f, 0.4f);
                        foreach (TrafficCar car in s.Traffic.Cars)
                            if (Math.Abs(car.Z - p.Z) < 8f && Math.Abs(p.X) < 5f) Assert.That(car.Box.Overlaps(body, out push) && car.Speed > 0.5f, Is.False, p.Id + " is hit by " + car.Kind + " at " + p.Z);
                    }
                }
                Assert.That(crossed.Count, Is.GreaterThan(1), "people get across at " + c.z);
            }
        }

        [Test]
        public void NobodyStepsInFrontOfAnAngkotThatCannotStop()
        {
            for (uint seed = 1; seed < 30; seed++)
            {
                Shift s = Fixture.Empty(seed);
                Crossing zebra = Array.Find(s.Map.crossings, c => c.z == 2163f);
                s.Car.Place(-4.1f, zebra.z - 10f - seed, 0f);
                s.Car.Speed = 10f;
                for (int i = 0; i < 3; i++) s.People.Add(zebra, i != 1);
                Fixture.Run(s, 6f, new DriverInput(0f, 0.6f, 0f));
                Assert.That(s.Phase, Is.EqualTo(ShiftPhase.Driving), "seed " + seed);
            }
        }

        [Test]
        public void SatpolPpWalksUpAndSendsTheAngkotAway()
        {
            Shift s = Fixture.Empty();
            Fixture.PutAt(s, "LARANGAN");
            News(s);
            int cash = s.Ledger.Cash;
            Fixture.Run(s, 1f, Brake);
            Assert.That(s.Patrol.State, Is.EqualTo(PatrolState.Post));
            Fixture.Run(s, 8f, Brake);
            Assert.That(s.Patrol.State, Is.EqualTo(PatrolState.Ordering));
            Assert.That((new Pt(s.Patrol.X, s.Patrol.Z) - s.Car.Position).Length, Is.LessThan(6f), "a few steps ahead of the windscreen");
            Assert.That(Math.Abs(s.Patrol.X), Is.GreaterThan(s.Map.roadHalfWidth), "stays off the road");
            Assert.That(News(s), Has.Some.Contains("Satpol PP"));
            Assert.That(s.Ledger.Cash, Is.EqualTo(cash), "no invented fine");
            Fixture.Run(s, 5f, new DriverInput(0f, 1f, 0f));
            Assert.That(s.Patrol.State, Is.Not.EqualTo(PatrolState.Ordering));
            Fixture.Run(s, 20f, Brake);
            Assert.That(s.Patrol.State, Is.EqualTo(PatrolState.Post));
        }

        [Test]
        public void SatpolPpLeavesAnAngkotInAQueueAlone()
        {
            Shift s = Fixture.Empty();
            Fixture.PutAt(s, "LARANGAN");
            float z = s.Car.Z + 6f;
            s.Traffic.Add("north_left", CarKind.Mpv, s.Traffic.Along("north_left", -4.15f, z), 0f).HeldFor = 60f;
            Fixture.Run(s, 10f, Brake);
            Assert.That(s.Patrol.State, Is.EqualTo(PatrolState.Post));
            Assert.That(s.Law.Count(Violation.RestrictedStop), Is.Zero);
        }

        static Shift Overtake(float z, float oncoming, out List<string> news)
        {
            Shift s = Fixture.Empty();
            float lane = s.Map.Section(z).own[s.Map.Section(z).own.Length - 1];
            s.Car.Place(1.9f, z, 0f);
            s.Car.Speed = 8f;
            TrafficCar slow = s.Traffic.Add("north_right", CarKind.Truck, s.Traffic.Along("north_right", lane, z + 8f), 0f);
            slow.HeldFor = 60f;
            if (oncoming > 0f) s.Traffic.Add("back_right", CarKind.Mpv, s.Traffic.Along("back_right", 2.45f, z + oncoming), 8f);
            Fixture.Run(s, 2.4f, new DriverInput(0f, 0.5f, 0f));
            s.Car.Place(lane, s.Car.Z, 0f);
            Fixture.Run(s, 0.2f);
            news = News(s);
            return s;
        }

        [Test]
        public void OvertakingOverTheBrokenLineIsAllowedWhenNobodyComes()
        {
            List<string> news;
            Shift s = Overtake(Fixture.Broken, 0f, out news);
            Assert.That(s.Law.Count(Violation.WrongSide), Is.Zero);
            Assert.That(news, Has.Some.EqualTo("Berhasil menyalip"));
            s = Overtake(7360f, 0f, out news);
            Assert.That(s.Law.Count(Violation.WrongSide), Is.EqualTo(1), "solid line at the place where people cross");
        }

        [Test]
        public void OncomingDriverBrakesAndShouts()
        {
            List<string> news;
            Shift s = Overtake(Fixture.Broken, 45f, out news);
            Assert.That(s.Law.Count(Violation.WrongSide), Is.EqualTo(1));
            Assert.That(news, Has.Some.Contains("jalur saya"));
            Assert.That(news, Has.None.EqualTo("Berhasil menyalip"));
        }

        [Test]
        public void DriversBehindAStandingAngkotShoutOnceInAWhile()
        {
            Shift s = Fixture.Empty();
            s.Car.Place(-1.55f, Fixture.Quiet, 0f);
            TrafficCar behind = s.Traffic.Add("north_right", CarKind.Sedan, s.Traffic.Along("north_right", -1.55f, Fixture.Quiet - 14f), 5f);
            Fixture.Run(s, 14f, Brake);
            Assert.That(News(s).Count(t => t.Contains("jalan dong")), Is.EqualTo(1));
            Assert.That(behind.AngryFor, Is.GreaterThan(0f));
            Assert.That(s.RoadPressure, Is.GreaterThan(0f));
        }

        /// <summary>Lanes that turn the same corner must not cross or squeeze into one line, or the street jams for good.</summary>
        [TestCase(1u, 2300f)] [TestCase(2u, 2300f)] [TestCase(1u, 520f)] [TestCase(2u, 520f)]
        public void T06_TheBigJunctionsNeverJamForGood(uint seed, float z)
        {
            Shift s = Fixture.Shift(seed);
            // the angkot is out of the way
            s.Car.Place(-30f, z, 0f);
            s.Traffic.Clear();
            var still = new Dictionary<string, float>();
            for (float t = 0f; t < 500f; t += Shift.FixedStep)
            {
                s.Lights.Step(Shift.FixedStep);
                s.People.Step(Shift.FixedStep, s.Lights, s.Car, s.Traffic.Cars);
                s.Traffic.Step(Shift.FixedStep, s.Lights, s.Car, s.Signals, s.People, 1.4f);
                foreach (TrafficCar c in s.Traffic.Cars)
                {
                    float waited;
                    still.TryGetValue(c.Id, out waited);
                    still[c.Id] = waited = c.Speed < 0.1f ? waited + Shift.FixedStep : 0f;
                    Assert.That(waited, Is.LessThan(100f), c.Path.id + " " + c.Kind + " x=" + c.X + " z=" + c.Z);
                }
            }
        }
    }
}
