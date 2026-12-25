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

        [Test]
        public void TrafficComesAndGoesOnlyWhereThePlayerCannotSeeIt()
        {
            RouteMap map = Fixture.Map();
            var eyes = new List<Pt>();
            for (float z = map.start.z - 7f; z <= 163f; z += 3f) eyes.AddRange(new[] { -4.2f, -1.4f, 2f }.Select(x => new Pt(x, z)));
            for (float x = -4f; x <= 78f; x += 3f) eyes.AddRange(new[] { 162.3f, 164.8f }.Select(z => new Pt(x, z)));
            for (float z = 92f; z < 118f; z += 3f) eyes.Add(new Pt(-10.4f, z));
            foreach (TrafficPath path in map.traffic)
                foreach (Pt end in new[] { path.points[0], path.points[path.points.Length - 1] })
                    foreach (Pt eye in eyes)
                        Assert.That(Hidden(map, eye, end), Is.True, path.id + " end " + end.x + ", " + end.z + " seen from " + eye.x + ", " + eye.z);
        }

        [TestCase(1u)] [TestCase(2u)] [TestCase(3u)] [TestCase(4u)]
        public void NobodyVanishesOrAppearsDuringATrip(uint seed)
        {
            Shift s = Fixture.Shift(seed);
            var known = new Dictionary<string, Pt>();
            bool started = false;
            new BotDriver(s).Drive(240f, () =>
            {
                var now = s.Traffic.Cars.ToDictionary(c => c.Id, c => c.Position);
                foreach (KeyValuePair<string, Pt> c in now)
                {
                    Pt before;
                    if (known.TryGetValue(c.Key, out before)) Assert.That((c.Value - before).Length, Is.LessThan(0.6f), c.Key + " jumps");
                    else if (started) Assert.That(Hidden(s.Map, s.Car.Position, c.Value), Is.True, c.Key + " appears at " + c.Value.x + ", " + c.Value.z);
                }
                foreach (KeyValuePair<string, Pt> c in known)
                    if (!now.ContainsKey(c.Key)) Assert.That(Hidden(s.Map, s.Car.Position, c.Value), Is.True, c.Key + " vanishes at " + c.Value.x + ", " + c.Value.z);
                known = now;
                started = true;
            });
            Assert.That(known.Count, Is.GreaterThan(20));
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
            s.Traffic.Add("north_left", CarKind.Mpv, s.Traffic.Along("north_left", -4f, z), 0f).HeldFor = 60f;
            Fixture.Run(s, 10f, Brake);
            Assert.That(s.Patrol.State, Is.EqualTo(PatrolState.Post));
            Assert.That(s.Law.Count(Violation.RestrictedStop), Is.Zero);
        }

        static Shift Overtake(float z, float oncoming, out List<string> news)
        {
            Shift s = Fixture.Empty();
            s.Car.Place(1.6f, z, 0f);
            s.Car.Speed = 8f;
            TrafficCar slow = s.Traffic.Add("north_right", CarKind.Truck, s.Traffic.Along("north_right", -1.4f, z + 8f), 0f);
            slow.HeldFor = 60f;
            if (oncoming > 0f) s.Traffic.Add("back_right", CarKind.Mpv, s.Traffic.Along("back_right", 1.4f, z + oncoming), 8f);
            Fixture.Run(s, 2.4f, new DriverInput(0f, 0.5f, 0f));
            s.Car.Place(-1.4f, s.Car.Z, 0f);
            Fixture.Run(s, 0.2f);
            news = News(s);
            return s;
        }

        [Test]
        public void OvertakingOverTheBrokenLineIsAllowedWhenNobodyComes()
        {
            List<string> news;
            Shift s = Overtake(-20f, 0f, out news);
            Assert.That(s.Law.Count(Violation.WrongSide), Is.Zero);
            Assert.That(news, Has.Some.EqualTo("Berhasil menyalip"));
            s = Overtake(-240f, 0f, out news);
            Assert.That(s.Law.Count(Violation.WrongSide), Is.EqualTo(1), "solid line at the station");
        }

        [Test]
        public void OncomingDriverBrakesAndShouts()
        {
            List<string> news;
            Shift s = Overtake(-20f, 45f, out news);
            Assert.That(s.Law.Count(Violation.WrongSide), Is.EqualTo(1));
            Assert.That(news, Has.Some.Contains("jalur saya"));
            Assert.That(news, Has.None.EqualTo("Berhasil menyalip"));
        }

        [Test]
        public void DriversBehindAStandingAngkotShoutOnceInAWhile()
        {
            Shift s = Fixture.Empty();
            s.Car.Place(-1.4f, 0f, 0f);
            while (s.Lights.Main != Light.Green) s.Lights.Step(0.1f);
            TrafficCar behind = s.Traffic.Add("north_right", CarKind.Sedan, s.Traffic.Along("north_right", -1.4f, -14f), 5f);
            Fixture.Run(s, 14f, Brake);
            Assert.That(News(s).Count(t => t.Contains("jalan dong")), Is.EqualTo(1));
            Assert.That(behind.AngryFor, Is.GreaterThan(0f));
            Assert.That(s.RoadPressure, Is.GreaterThan(0f));
        }
    }
}
