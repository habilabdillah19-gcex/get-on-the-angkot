using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Angkot3D.Tests
{
    /// <summary>What follows from speeding, touching somebody, honking and saying sorry, and how the passengers take it.</summary>
    [Parallelizable(ParallelScope.All)]
    public sealed class ConsequenceTests
    {
        static readonly DriverInput Brake = new DriverInput(0f, 0f, 1f), Gas = new DriverInput(0f, 1f, 0f);

        static List<string> News(Shift s)
        {
            var list = new List<string>();
            ShiftEvent e;
            while (s.TryNextEvent(out e)) list.Add(e.Text + " | " + e.Detail);
            return list;
        }

        static void Seat(Shift s, int n)
        {
            s.Passengers.Restore(new Passenger[0], 1);
            s.Passengers.StartOnBoard(n);
        }

        static void Until(Shift s, Func<bool> done, float seconds = 40f, DriverInput input = default(DriverInput))
        {
            for (float t = 0f; t < seconds && !done(); t += Shift.FixedStep) HeadlessPhysics.Step(s, input);
            Assert.That(done(), Is.True, "still " + s.Phase + " after " + seconds + " s");
        }

        /// <summary>A quiet street with one vehicle beside or in front of the angkot, and a contact with it.</summary>
        static Shift Hit(CarKind kind, float speed, bool fault = true, float aside = 0f)
        {
            Shift s = Fixture.Empty();
            Seat(s, 3);
            s.Car.Place(-1.55f, Fixture.Quiet, 0f);
            // long enough that the change of lane by placing it is forgotten
            Fixture.Run(s, 8f, Brake);
            TrafficCar other = s.Traffic.Add(aside < 0f ? "north_left" : "north_right", kind, s.Traffic.Along(aside < 0f ? "north_left" : "north_right", -1.55f + aside, Fixture.Quiet + (aside == 0f ? 5.4f : 0.5f)), 0f);
            other.HeldFor = 1f;
            News(s);
            s.Touch(new Contact(other.Id, ImpactZone.Front, speed, fault));
            return s;
        }

        // ---------------------------------------------------------------- speed

        [Test]
        public void SpeedingFrightensThePassengersAndIsCountedOnce()
        {
            Shift s = Fixture.Empty();
            Seat(s, 4);
            s.Car.Place(-1.55f, 500f, 0f);
            int reputation = s.Reputation;
            for (float t = 0f; t < 5f; t += Shift.FixedStep)
            {
                s.Car.Speed = 68f / 3.6f;
                HeadlessPhysics.Step(s, Gas);
            }
            Assert.That(s.Law.Count(Violation.Speeding), Is.EqualTo(1));
            Assert.That(s.Reputation, Is.LessThan(reputation));
            Assert.That(s.Passengers.Mood, Is.EqualTo(Feeling.Scared));
            Assert.That(News(s), Has.Some.Contains("\u201c"), "somebody says something");
        }

        [Test]
        public void TheLimitIsLowerBesideASchool()
        {
            RouteMap map = Fixture.Map();
            Assert.That(map.LimitAt(500f), Is.EqualTo(50));
            Assert.That(map.LimitAt(map.Stop("SD_GUNUNG_BATU").z), Is.EqualTo(30));
            Assert.That(map.LimitAt(map.Stop("PESAT").z), Is.EqualTo(30));
        }

        [Test]
        public void AQuietRideKeepsPeopleCalmAndFearFades()
        {
            Shift s = Fixture.Empty();
            Seat(s, 3);
            s.Car.Place(-1.55f, 500f, 0f);
            s.Passengers.Scare(60f);
            Assert.That(s.Passengers.Mood, Is.EqualTo(Feeling.Scared));
            for (float t = 0f; t < 12f; t += Shift.FixedStep)
            {
                s.Car.Speed = 8f;
                HeadlessPhysics.Step(s, new DriverInput(0f, 0.3f, 0f));
            }
            Assert.That(s.Passengers.Mood, Is.Not.EqualTo(Feeling.Scared));
            Assert.That(s.Law.Count(Violation.Speeding), Is.Zero);
        }

        // ---------------------------------------------------------------- after a contact

        [Test]
        public void ScrapingAMotorcycleLetsTheDriverStopAndApologise()
        {
            Shift s = Hit(CarKind.Motor, 0.5f);
            Assert.That(s.Phase, Is.EqualTo(ShiftPhase.Driving), "a scrape does not stop the game");
            Assert.That(s.Encounter, Is.Not.Null);
            int cash = s.Ledger.Cash, reputation = s.Reputation;
            Assert.That(HudState.Actions(s), Has.Member(DriverAction.Inspect));
            Assert.That(s.Inspect(), Is.True);
            Assert.That(s.Phase, Is.EqualTo(ShiftPhase.OnFoot));
            Assert.That(s.ToggleEngine(), Is.False, "nobody is behind the wheel");
            Until(s, () => s.Encounter.Step == EncounterStep.Talking);
            Assert.That((new Pt(s.Encounter.X, s.Encounter.Z) - s.Encounter.Other.Position).Length, Is.LessThan(2.2f), "stands beside the motorcycle");
            Until(s, () => s.Phase == ShiftPhase.Driving);
            Assert.That(s.Encounter, Is.Null);
            Assert.That(s.EngineOn, Is.True);
            Assert.That(s.Ledger.Cash, Is.EqualTo(cash), "an apology is enough");
            Assert.That(s.Reputation, Is.GreaterThanOrEqualTo(reputation));
        }

        [TestCase(-1.6f)] [TestCase(1.6f)] [TestCase(0f)]
        public void TheTalkIsSeenBetweenTheQueueingVehicles(float aside)
        {
            Shift s = Hit(aside == 0f ? CarKind.Mpv : CarKind.Motor, aside == 0f ? 3f : 0.5f, true, aside);
            // the jam closes up behind, and beside where there is a free lane
            foreach (float z in new[] { -4.6f, -9.5f })
                s.Traffic.Add("north_right", CarKind.Angkot, s.Traffic.Along("north_right", -1.55f, Fixture.Quiet + z), 0f).HeldFor = 60f;
            if (aside >= 0f)
                foreach (float z in new[] { -4f, 1f, 6f })
                    s.Traffic.Add("north_left", CarKind.Mpv, s.Traffic.Along("north_left", -4f, Fixture.Quiet + z), 0f).HeldFor = 60f;
            Assert.That(s.Inspect(), Is.True);
            Until(s, () => s.Encounter.Step == EncounterStep.Talking);
            Pt eye, look, driver = new Pt(s.Encounter.X, s.Encounter.Z), push;
            s.Encounter.Seen(out eye, out look);
            Assert.That((eye - driver).Length, Is.InRange(1.2f, 5.5f));
            foreach (TrafficCar c in s.Traffic.Cars)
                for (float t = 0f; t < 0.85f; t += 0.05f)
                    Assert.That(new Box(eye + (driver - eye) * t, 0f, 0.1f, 0.1f).Overlaps(c.Box, out push), Is.False, c.Id + " hides the driver");
        }

        [Test]
        public void DrivingAwayFromAScrapeIsHitAndRun()
        {
            Shift s = Hit(CarKind.Motor, 0.5f, true, -1.6f);
            int reputation = s.Reputation;
            Until(s, () => s.Encounter == null, 30f, new DriverInput(0f, 0.6f, 0f));
            Assert.That(s.Law.Count(Violation.HitAndRun), Is.EqualTo(1));
            Assert.That(s.Reputation, Is.LessThan(reputation - 10));
        }

        [TestCase(true)] [TestCase(false)]
        public void AHarderHitEndsInCompensationOrRefusal(bool pay)
        {
            Shift s = Hit(CarKind.Mpv, 3f);
            Assert.That(s.Phase, Is.EqualTo(ShiftPhase.MustInspect));
            int cash = s.Ledger.Cash;
            s.Inspect();
            Until(s, () => s.Phase == ShiftPhase.Settling);
            int asked = s.Encounter.AmountRp, reputation = s.Reputation;
            Assert.That(asked, Is.GreaterThan(0));
            Assert.That(HudState.Actions(s), Is.EquivalentTo(new[] { DriverAction.PayDamage, DriverAction.RefusePay }));
            Assert.That(pay ? s.PayDamage() : s.RefusePay(), Is.True);
            Until(s, () => s.Phase == ShiftPhase.Driving);
            Assert.That(s.Ledger.Cash, Is.EqualTo(pay ? cash - asked : cash));
            Assert.That(s.Ledger.Total(EntryType.Settlement), Is.EqualTo(pay ? asked : 0));
            if (!pay) Assert.That(s.Reputation, Is.LessThan(reputation));
        }

        [Test]
        public void MeetingSomebodyOnTheirLaneIsAlwaysTheDriversFaultAndCostsDouble()
        {
            Shift s = Fixture.Empty();
            Seat(s, 2);
            s.Car.Place(1.9f, Fixture.Broken, 0f);
            TrafficCar other = s.Traffic.Add("back_right", CarKind.Mpv, s.Traffic.Along("back_right", 1.9f, Fixture.Broken + 5.6f), 0f);
            other.HeldFor = 1f;
            s.Touch(new Contact(other.Id, ImpactZone.Front, 3f, false));
            Assert.That(s.Encounter.WrongWay && s.Encounter.Fault, Is.True);
            Assert.That(s.Law.Count(Violation.WrongSide), Is.EqualTo(1));
            Assert.That(s.Passengers.Mood, Is.EqualTo(Feeling.Scared));
            s.Inspect();
            Until(s, () => s.Phase == ShiftPhase.Settling);
            Assert.That(s.Encounter.AmountRp, Is.EqualTo(50000).Within(5000));
        }

        [Test]
        public void WhoeverHitsTheAngkotApologisesAndPays()
        {
            Shift s = Hit(CarKind.Sedan, 2f, false);
            int cash = s.Ledger.Cash, reputation = s.Reputation;
            s.Inspect();
            Until(s, () => s.Phase == ShiftPhase.Driving);
            Assert.That(s.Ledger.Cash, Is.EqualTo(cash + s.Damage.RepairEstimate));
            Assert.That(s.Reputation, Is.EqualTo(reputation), string.Join("\n", News(s)));
        }

        [Test]
        public void AHardHitOnAMotorcycleEndsTheDay()
        {
            Shift s = Hit(CarKind.Motor, 8f);
            Assert.That(s.Phase, Is.EqualTo(ShiftPhase.Incident));
        }

        [Test]
        public void TouchingSomebodyWhoCrossesMeansHelpingFirst()
        {
            foreach (float speed in new[] { 1f, 6f })
            {
                Shift s = Fixture.Empty();
                Seat(s, 2);
                Crossing zebra = Array.Find(s.Map.crossings, c => c.z == 2163f);
                s.People.Add(zebra, true);
                Pedestrian p = s.People.People[0];
                p.Started = true;
                p.X = -1.55f;
                s.Car.Place(-1.55f, p.Z - 2.6f, 0f);
                s.Touch(new Contact(p.Id, ImpactZone.Front, speed, true));
                Assert.That(s.Phase, Is.EqualTo(ShiftPhase.MustInspect));
                Assert.That(s.DriveOn(), Is.False, "nobody drives away from that");
                Assert.That(HudState.Actions(s), Is.EqualTo(new[] { DriverAction.Inspect }));
                Assert.That(s.Inspect(), Is.True);
                Until(s, () => s.Phase == (speed < 3f ? ShiftPhase.Driving : ShiftPhase.Incident));
                if (speed < 3f) Until(s, () => !s.People.People.Contains(p), 30f, Brake);
                Assert.That(s.Reputation, Is.LessThan(90));
            }
        }

        [Test]
        public void TrafficStopsForTheDriverOnFoot()
        {
            Shift s = Hit(CarKind.Motor, 0.5f, true, 1.7f - 3.3f);
            s.Inspect();
            HeadlessPhysics.Step(s, default(DriverInput));
            TrafficCar next = s.Traffic.Add("north_left", CarKind.Mpv, s.Traffic.Along("north_left", -4.2f, Fixture.Quiet - 35f), 8f);
            Until(s, () =>
            {
                if (s.Encounter == null) return true;
                Pt push;
                Assert.That(next.Speed > 0.3f && next.Box.Overlaps(new Box(new Pt(s.Encounter.X, s.Encounter.Z), 0f, 0.3f, 0.3f), out push), Is.False, "the driver is hit");
                return false;
            });
        }

        // ---------------------------------------------------------------- horn and hand

        [Test]
        public void HornMakesAMotorcycleGiveWay()
        {
            Shift s = Fixture.Empty();
            s.Car.Place(-3f, Fixture.Quiet, 0f);
            TrafficCar motor = s.Traffic.Add("north_right", CarKind.Motor, s.Traffic.Along("north_right", -2.4f, Fixture.Quiet + 10f), 3f);
            Assert.That(Math.Abs(motor.X - s.Car.X), Is.LessThan(1.3f), "in the way");
            Assert.That(s.Horn(), Is.True);
            Fixture.Run(s, 3f, Brake);
            Assert.That(Math.Abs(motor.X - s.Car.X), Is.GreaterThan(1.6f), "the angkot fits past");
            Assert.That(News(s), Has.Some.Contains("memberi jalan"));
        }

        [Test]
        public void HornCallsPeopleAtTheNextStop()
        {
            Shift s = Fixture.Empty();
            StopZone stop = s.Map.Stop("OTISTA");
            s.Car.Place(-4.15f, stop.z - 60f, 0f);
            Passenger p = s.Passengers.AddWaiting("OTISTA", "END");
            Fixture.Run(s, 0.5f, Brake);
            Assert.That(p.state, Is.Not.EqualTo(PassengerState.Hailing));
            s.Horn();
            Fixture.Run(s, 0.5f, Brake);
            Assert.That(p.state, Is.EqualTo(PassengerState.Hailing));
        }

        [Test]
        public void HornMakesPeopleOnTheRoadHurryAndOthersWait()
        {
            Shift s = Fixture.Empty();
            Crossing zebra = Array.Find(s.Map.crossings, c => c.z == 2163f);
            s.Car.Place(-4.1f, zebra.z - 14f, 0f);
            s.People.Add(zebra, true);
            s.People.Add(zebra, false);
            Pedestrian walks = s.People.People[0], waits = s.People.People[1];
            walks.Started = true;
            walks.X = 0f;
            s.Horn();
            HeadlessPhysics.Step(s, Brake);
            Assert.That(walks.HurryFor, Is.GreaterThan(2f));
            Assert.That(waits.Started, Is.False);
        }

        [Test]
        public void ARaisedHandCalmsAngryDrivers()
        {
            Shift s = Fixture.Empty();
            s.Car.Place(-1.55f, Fixture.Quiet, 0f);
            TrafficCar behind = s.Traffic.Add("north_right", CarKind.Sedan, s.Traffic.Along("north_right", -1.55f, Fixture.Quiet - 14f), 5f);
            Until(s, () => behind.AngryFor > 0f, 20f, Brake);
            float pressure = s.RoadPressure;
            Assert.That(HudState.Actions(s), Has.Member(DriverAction.Sorry));
            Assert.That(s.SaySorry(), Is.True);
            Assert.That(behind.AngryFor, Is.Zero);
            Assert.That(s.RoadPressure, Is.LessThan(pressure));
            Assert.That(s.SaySorry(), Is.False, "once in a while");
        }

        // ---------------------------------------------------------------- pavements

        [Test]
        public void PeopleWalkAlongBothPavementsOfTheWholeRoute()
        {
            foreach (float z in new[] { 230f, 1300f, 2650f, 4600f, 6230f, 8700f })
            {
                Shift s = Fixture.Empty();
                s.Car.Place(-1.55f, z, 0f);
                HeadlessPhysics.Step(s, Brake);
                Assert.That(s.Strollers.People.Count(p => p.X < 0f), Is.GreaterThan(3), "left at " + z);
                Assert.That(s.Strollers.People.Count(p => p.X > 0f), Is.GreaterThan(3), "right at " + z);
                Dictionary<string, float> start = s.Strollers.People.ToDictionary(p => p.Id, p => p.Z);
                int step = 0;
                for (float t = 0f; t < 40f; t += Shift.FixedStep)
                {
                    HeadlessPhysics.Step(s, Brake);
                    if (++step % 10 != 0) continue;
                    foreach (Pedestrian p in s.Strollers.People)
                    {
                        Assert.That(Math.Abs(p.X), Is.InRange(s.Map.roadHalfWidth + 0.2f, 8f), p.Id + " stays on the pavement");
                        foreach (Pt cart in s.Map.stalls) Assert.That(Math.Abs(cart.z - p.Z) < 0.6f && Math.Abs(cart.x - p.X) < 0.75f, Is.False, p.Id + " walks through a cart at " + cart.z);
                    }
                }
                Assert.That(s.Strollers.People.Count(p => start.ContainsKey(p.Id) && Math.Abs(p.Z - start[p.Id]) > 5f), Is.GreaterThan(5));
            }
        }

        [Test]
        public void ReputationDecidesHowManyPeopleWait()
        {
            Shift s = Fixture.Empty();
            HeadlessPhysics.Step(s, Brake);
            Assert.That(s.Passengers.Appeal, Is.EqualTo(0.5f + 0.5f * s.Reputation / 100f).Within(0.01f));
        }

        [Test]
        public void SavingInTheMiddleOfAnApologyKeepsTheDuty()
        {
            Shift s = Hit(CarKind.Mpv, 3f);
            s.Inspect();
            Shift again = Shift.Load(Fixture.Copy(s.Save()), Fixture.Rules(), Fixture.Map(), Fixture.Stations(), Fixture.Holidays());
            Assert.That(again.Phase, Is.EqualTo(ShiftPhase.MustInspect));
            Assert.That(again.Encounter, Is.Null);
            Assert.That(again.Inspect(), Is.True);
        }
    }
}
