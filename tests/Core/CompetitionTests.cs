using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Angkot3D.Tests
{
    /// <summary>Levels against the other angkot drivers, and stopping where there is no stop.</summary>
    [Parallelizable(ParallelScope.All)]
    public sealed class CompetitionTests
    {
        const float Kerb = -4.3f;

        static Shift Alone(float z, float x = Kerb)
        {
            Shift s = Fixture.Empty();
            s.Passengers.Restore(new Passenger[0], 1);
            s.Car.Place(x, z, 0f);
            return s;
        }

        static List<string> Told(Shift s)
        {
            var list = new List<string>();
            ShiftEvent e;
            while (s.TryNextEvent(out e)) list.Add(e.Text);
            return list;
        }

        static TrafficCar Rival(Shift s, float z)
        {
            TrafficCar car = s.Traffic.Add("north_left", CarKind.Angkot, s.Traffic.Along("north_left", -4.15f, z), 5f);
            car.Rival = true;
            car.Free = 3;
            return car;
        }

        [Test]
        public void EveryLevelIsHarderThanTheOneBefore()
        {
            for (int i = 2; i <= Level.Last; i++)
            {
                Level easy = Level.Of(i - 1), hard = Level.Of(i);
                Assert.That(hard.Rivals, Is.GreaterThanOrEqualTo(easy.Rivals));
                Assert.That(hard.Density, Is.GreaterThan(easy.Density));
                Assert.That(hard.People, Is.LessThan(easy.People));
                Assert.That(hard.Courtesy, Is.LessThan(easy.Courtesy));
                Assert.That(hard.Patience, Is.LessThan(easy.Patience));
                Assert.That(hard.ParkedEvery, Is.LessThan(easy.ParkedEvery));
            }
            Assert.That(Level.Of(1).Rivals, Is.EqualTo(1));
            Assert.That(Level.Of(20).Rivals, Is.EqualTo(5));
        }

        [Test]
        public void SomebodyAtTheKerbGetsOnBetweenTwoStops()
        {
            Shift s = Alone(Fixture.Quiet);
            s.Passengers.AddRoadside(Fixture.Quiet + 5f, "KATEDRAL");
            s.PressSignal(TurnSignal.Left);
            Assert.That(s.ToggleDoor(), Is.True);
            Fixture.Run(s, 10f);
            Assert.That(s.Passengers.OnBoard, Is.EqualTo(1));
            Assert.That(s.Taken, Is.EqualTo(1));
            Assert.That(s.Law.Count(Violation.RoadsideStop), Is.Zero, "far from any stop");
        }

        [Test]
        public void TheDoorStaysShutAwayFromTheKerb()
        {
            Shift s = Alone(Fixture.Quiet, -1.55f);
            Assert.That(s.ToggleDoor(), Is.False);
            Assert.That(Told(s), Does.Contain("Belum di tepi kiri"));
        }

        [Test]
        public void StoppingShortBeforeAStopIsAnOffence()
        {
            Shift s = Alone(372f - 60f);
            s.PressSignal(TurnSignal.Left);
            int name = s.Reputation;
            Assert.That(s.ToggleDoor(), Is.True);
            Assert.That(s.Law.Count(Violation.RoadsideStop), Is.EqualTo(1));
            Assert.That(s.Reputation, Is.LessThan(name));
        }

        [Test]
        public void PullingInWithoutAnIndicatorRaisesThePressure()
        {
            Shift s = Alone(Fixture.Quiet), polite = Alone(Fixture.Quiet);
            polite.PressSignal(TurnSignal.Left);
            s.ToggleDoor();
            polite.ToggleDoor();
            Assert.That(s.RoadPressure, Is.GreaterThan(polite.RoadPressure));
            Assert.That(s.UnsafeManoeuvre, Is.True);
            Assert.That(polite.UnsafeManoeuvre, Is.False);
        }

        [Test]
        public void StandingInTheLaneBlocksTheDriversBehindWhoShout()
        {
            Shift s = Alone(6230f, -3.7f);
            s.PressSignal(TurnSignal.Left);
            for (int i = 0; i < 3; i++) s.Traffic.Add("north_left", CarKind.Mpv, s.Traffic.Along("north_left", -2.45f, 6230f - 14f - i * 9f), 4f);
            s.ToggleDoor();
            var told = new List<string>();
            for (int i = 0; i < 25; i++) { Fixture.Run(s, 1f); told.AddRange(Told(s)); }
            Assert.That(s.RoadPressure, Is.GreaterThan(40f));
            Assert.That(told, Has.Some.Contains("jalan dong"));
            Assert.That(s.Law.Count(Violation.Blocking), Is.EqualTo(1));
        }

        [Test]
        public void SomebodyCallsOutAndGetsOffAtTheKerb()
        {
            Shift s = Alone(Fixture.Quiet);
            s.Passengers.StartOnBoard(1);
            Passenger p = s.Passengers.All[0];
            p.destinationStopId = "KATEDRAL";
            p.dropZ = Fixture.Quiet + 10f;
            Fixture.Run(s, 0.1f);
            Assert.That(Told(s), Does.Contain("\u201cKiri, Bang!\u201d"));
            s.PressSignal(TurnSignal.Left);
            s.ToggleDoor();
            Fixture.Run(s, 4f);
            Assert.That(s.Passengers.OnBoard, Is.Zero);
            Assert.That(s.Ledger.Revenue, Is.EqualTo(s.Rules.fareRp));
        }

        [Test]
        public void DrivingPastTheCallCostsPatienceButNotTheFare()
        {
            Shift s = Alone(Fixture.Quiet + 100f);
            s.Passengers.StartOnBoard(1);
            Passenger p = s.Passengers.All[0];
            float before = p.patience;
            p.destinationStopId = "KATEDRAL";
            p.dropZ = Fixture.Quiet;
            Fixture.Run(s, 0.1f);
            Assert.That(p.missed, Is.True);
            Assert.That(p.patience, Is.LessThan(before - 20f));
            Fixture.PutAt(s, "TUGU_KUJANG");
            s.ToggleDoor();
            Fixture.Run(s, 4f);
            Assert.That(s.PassengersServed, Is.EqualTo(1), "gets off at the next chance");
        }

        [Test]
        public void ARivalTakesPeopleThePlayerHasLeft()
        {
            Shift s = Alone(Fixture.Quiet - 60f, -1.55f);
            s.Passengers.AddRoadside(Fixture.Quiet + 30f, "KATEDRAL");
            s.Passengers.AddRoadside(Fixture.Quiet + 29f, "KATEDRAL");
            TrafficCar rival = Rival(s, Fixture.Quiet - 20f);
            float far = 0f;
            Passenger walker = s.Passengers.All[0];
            float x = walker.x, z = walker.z;
            for (int i = 0; i < 1500; i++)
            {
                HeadlessPhysics.Step(s, default(DriverInput));
                far = Math.Max(far, new Pt(walker.x - x, walker.z - z).Length);
                x = walker.x;
                z = walker.z;
            }
            Assert.That(s.RivalTaken, Is.EqualTo(2));
            Assert.That(rival.Z, Is.GreaterThan(Fixture.Quiet + 45f), "drives on afterwards");
            Assert.That(far, Is.LessThan(0.05f), "walks to the door");
            Assert.That(Told(s), Does.Contain("Penumpang direbut sopir lain"));
        }

        [Test]
        public void ARivalLeavesThePeopleBesideThePlayerAlone()
        {
            Shift s = Alone(Fixture.Quiet);
            s.Passengers.AddRoadside(Fixture.Quiet + 4f, "KATEDRAL");
            Rival(s, Fixture.Quiet - 35f);
            Fixture.Run(s, 25f);
            Assert.That(s.RivalTaken, Is.Zero);
        }

        [Test]
        public void WinningTheTripOpensTheNextLevel()
        {
            Shift s = Alone(100f);
            Fixture.PutAt(s, "KATEDRAL");
            s.Passengers.AddWaiting("KATEDRAL", "END");
            s.ToggleDoor();
            Fixture.Run(s, 10f);
            s.ToggleDoor();
            Fixture.Run(s, 1f);
            Fixture.PutAt(s, "END");
            s.ToggleDoor();
            Fixture.Run(s, 5f);
            s.ToggleDoor();
            Fixture.Run(s, 1f);
            Assert.That(s.FinishRit(), Is.True);
            Assert.That(s.Won, Is.True);
            Assert.That(s.Career.level, Is.EqualTo(2));
            Assert.That(s.Level.Number, Is.EqualTo(1), "the page still shows the level that was driven");
            s.NextRit();
            Assert.That(s.Level.Number, Is.EqualTo(2));
            Assert.That(s.Taken, Is.Zero);
        }

        [Test]
        public void WithoutMorePassengersTheLevelStays()
        {
            Shift s = Alone(100f);
            Fixture.PutAt(s, "END");
            Assert.That(s.FinishRit(), Is.True);
            Assert.That(s.Won, Is.False);
            Assert.That(s.Career.level, Is.EqualTo(1));
        }

        [Test]
        public void ParkedCarsLeaveTheLaneFreeAndKeepAwayFromStops()
        {
            Shift s = Fixture.Shift(3);
            s.Career.level = 20;
            s.Traffic.Level = Level.Of(20);
            s.Car.Place(-2.45f, 6000f, 0f);
            s.Traffic.Clear();
            s.Traffic.Step(0.02f, s.Lights, s.Car, s.Signals, s.People, 1f);
            TrafficCar[] parked = s.Traffic.Cars.Where(c => c.Parked).ToArray();
            Assert.That(parked.Length, Is.GreaterThan(1));
            foreach (TrafficCar c in parked)
            {
                Assert.That(c.X + c.Width / 2f, Is.LessThan(-2.45f - VehicleModel.Width / 2f - 0.2f));
                foreach (StopZone z in s.Map.stops) Assert.That(Math.Abs(z.z - c.Z), Is.GreaterThan(35f));
            }
        }

        [Test]
        public void TheLevelSurvivesASave()
        {
            Shift s = Fixture.Shift(5);
            s.Career.level = 7;
            Shift again = Shift.Load(Fixture.Copy(s.Save()), Fixture.Rules(), Fixture.Map(), Fixture.Stations(), Fixture.Holidays());
            Assert.That(again.Level.Number, Is.EqualTo(7));
        }
    }
}
