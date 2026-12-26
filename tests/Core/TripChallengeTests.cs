using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Angkot3D.Tests
{
    /// <summary>Waiting for passengers with an open door, the countdown, rain on the way, and the award at the end.</summary>
    [Parallelizable(ParallelScope.All)]
    public sealed class TripChallengeTests
    {
        const float Kerb = -4.3f;

        static Shift At(float z, uint seed = 7, bool people = true)
        {
            Shift s = Fixture.Empty(seed);
            s.Passengers.Restore(new Passenger[0], 1);
            s.Passengers.Spawning = people;
            s.Car.Place(Kerb, z, 0f);
            return s;
        }

        static Shift AtStop(string stop, uint seed = 7, bool people = true)
        {
            Shift s = At(0f, seed, people);
            Fixture.PutAt(s, stop);
            return s;
        }

        static List<string> Told(Shift s, float seconds)
        {
            var list = new List<string>();
            for (float t = 0f; t < seconds; t += 1f)
            {
                Fixture.Run(s, 1f);
                ShiftEvent e;
                while (s.TryNextEvent(out e)) list.Add(e.Text + "|" + e.Detail);
            }
            return list;
        }

        static void Queue(Shift s) { for (int i = 0; i < 2; i++) s.Traffic.Add("north_left", CarKind.Mpv, s.Traffic.Along("north_left", -1.7f, s.Car.Z - 14f - i * 9f), 4f); }

        // ---------------------------------------------------------------- ngetem

        [Test]
        public void WaitingWithAnOpenDoorDrawsPeopleAlsoAwayFromAStop()
        {
            int open = 0, shut = 0;
            for (uint seed = 1; seed <= 6; seed++)
            {
                Shift a = At(Fixture.Quiet, seed), b = At(Fixture.Quiet, seed);
                a.PressSignal(TurnSignal.Left);
                a.ToggleDoor();
                Fixture.Run(a, 60f);
                Fixture.Run(b, 60f);
                open += a.Taken;
                shut += b.Taken;
            }
            Assert.That(shut, Is.Zero);
            Assert.That(open, Is.GreaterThanOrEqualTo(6), "at least one a minute");
        }

        [Test]
        public void CallingOutTheDestinationBringsMorePeople()
        {
            int calling = 0, silent = 0;
            for (uint seed = 1; seed <= 8; seed++)
            {
                Shift a = At(Fixture.Quiet, seed), b = At(Fixture.Quiet, seed);
                a.ToggleDoor();
                b.ToggleDoor();
                for (int i = 0; i < 50; i++) { a.CallOut(); Fixture.Run(a, 1f); Fixture.Run(b, 1f); }
                calling += a.Taken;
                silent += b.Taken;
            }
            Assert.That(calling, Is.GreaterThan(silent * 1.3f));
        }

        [Test]
        public void NobodyIsCalledWithTheDoorShutOrTheAngkotFull()
        {
            Shift s = At(Fixture.Quiet, 7, false);
            Assert.That(s.CanCallOut, Is.False);
            s.ToggleDoor();
            Assert.That(s.CanCallOut, Is.True);
            s.Passengers.StartOnBoard(s.Rules.capacity);
            Assert.That(s.CanCallOut, Is.False);
        }

        [Test]
        public void TheLongerTheWaitTheFasterPeopleOnBoardLosePatience()
        {
            Shift s = AtStop("KATEDRAL", 7, false);
            s.Passengers.StartOnBoard(4);
            foreach (Passenger p in s.Passengers.All) { p.patience = 100f; p.destinationStopId = "END"; }
            s.ToggleDoor();
            Fixture.Run(s, 20f);
            float first = 100f - s.Passengers.AveragePatience, before = s.Passengers.AveragePatience;
            Fixture.Run(s, 20f);
            float second = before - s.Passengers.AveragePatience;
            before = s.Passengers.AveragePatience;
            Fixture.Run(s, 20f);
            Assert.That(second, Is.GreaterThan(first * 1.5f));
            Assert.That(before - s.Passengers.AveragePatience, Is.GreaterThan(second * 1.3f));
            Assert.That(s.Passengers.AveragePatience, Is.InRange(25f, 75f), "a minute hurts, but does not empty the angkot");
        }

        [Test]
        public void AngryPeopleGetOffWhenTheWaitNeverEnds()
        {
            Shift s = AtStop("KATEDRAL", 7, false);
            s.Passengers.StartOnBoard(4);
            foreach (Passenger p in s.Passengers.All) { p.patience = 90f; p.destinationStopId = "END"; }
            s.ToggleDoor();
            Fixture.Run(s, 130f);
            Assert.That(s.Passengers.OnBoard, Is.LessThan(4));
        }

        [Test]
        public void DriversBehindHonkSoonerAndMoreOftenAwayFromAStop()
        {
            Shift stop = AtStop("TUGU_KUJANG", 7, false), road = At(Fixture.Quiet, 7, false);
            foreach (Shift s in new[] { stop, road })
            {
                s.PressSignal(TurnSignal.Left);
                s.ToggleDoor();
                for (int i = 0; i < 45; i++) { if (i % 5 == 0) Queue(s); Fixture.Run(s, 1f); }
            }
            Assert.That(stop.Trip.honks, Is.GreaterThan(0));
            Assert.That(road.Trip.honks, Is.GreaterThan(stop.Trip.honks));
        }

        [Test]
        public void WaitingLongAwayFromAStopIsScoldedAndCostsTheGoodName()
        {
            Shift road = At(Fixture.Quiet, 7, false), stop = AtStop("TUGU_KUJANG", 7, false);
            road.PressSignal(TurnSignal.Left);
            road.ToggleDoor();
            stop.ToggleDoor();
            var told = new List<string>();
            for (int i = 0; i < 6; i++) { Queue(road); told.AddRange(Told(road, 5f)); }
            Fixture.Run(stop, 30f);
            Assert.That(told, Has.Some.Contains("ngetem"));
            Assert.That(road.Law.Count(Violation.Ngetem), Is.EqualTo(1));
            Assert.That(stop.Law.Count(Violation.Ngetem), Is.Zero, "a stop is the place to wait");
            Fixture.Run(stop, 40f);
            Assert.That(stop.Law.Count(Violation.Ngetem), Is.EqualTo(1), "but not for ever");
        }

        [Test]
        public void TheDisplayCountsTheWaitAndOffersToCall()
        {
            Shift s = AtStop("KATEDRAL", 7, false);
            s.Passengers.StartOnBoard(2);
            foreach (Passenger p in s.Passengers.All) p.destinationStopId = "END";
            s.ToggleDoor();
            Fixture.Run(s, 12.5f);
            Tone tone;
            Assert.That(HudState.Goal(s, out tone), Does.StartWith("Ngetem 0:12"));
            Assert.That(HudState.Actions(s), Does.Contain(DriverAction.Call));
            Fixture.Run(s, 50f);
            HudState.Goal(s, out tone);
            Assert.That(tone, Is.EqualTo(Tone.Bad));
        }

        [Test]
        public void InATwoWayStreetDriversEaseRoundAnAngkotAtTheStop()
        {
            Shift s = AtStop("LOJI", 7, false);
            s.PressSignal(TurnSignal.Left);
            var behind = new List<TrafficCar>();
            for (int i = 0; i < 3; i++) behind.Add(s.Traffic.Add("north_left", CarKind.Mpv, s.Traffic.Along("north_left", -2.45f, s.Car.Z - 12f - i * 9f), i == 0 ? 0f : 4f));
            s.ToggleDoor();
            Fixture.Run(s, 30f);
            Assert.That(behind.All(c => c.Z > s.Car.Z), Is.True, "all three have passed");
            Assert.That(behind.All(c => Math.Abs(c.X + 2.45f) < 0.7f), Is.True, "in their own lane");
            Assert.That(s.Damage.Collisions, Is.Zero);
        }

        [TestCase(1f, 4f)] [TestCase(6f, 4.6f)] [TestCase(8f, 6.6f)]
        public void ACarBesideOrCloseBehindTheAngkotHoldsItsLineWhenTheDoorShuts(float metres, float speed)
        {
            Shift s = AtStop("LOJI", 7, false);
            s.PressSignal(TurnSignal.Left);
            s.Car.Place(-4.15f, s.Car.Z, 0f);
            TrafficCar beside = s.Traffic.Add("north_left", CarKind.Mpv, s.Traffic.Along("north_left", -2.45f, s.Car.Z - 28f), speed);
            // as the traffic on the street does in a single lane
            beside.Keep = beside.Lateral = beside.LateralTarget = -0.2f;
            s.ToggleDoor();
            for (int i = 0; i < 1500 && beside.Z < s.Car.Z - metres; i++) Fixture.Run(s, 0.02f);
            Assert.That(beside.Z, Is.EqualTo(s.Car.Z - metres).Within(0.5f));
            s.ToggleDoor();
            // the angkot pulls out as soon as it can
            s.PressSignal(TurnSignal.Right);
            Fixture.Run(s, 8f);
            Assert.That(s.Damage.Collisions, Is.Zero);
            Assert.That(beside.Z, Is.GreaterThan(s.Car.Z + 5f), "has driven on");
        }

        [Test]
        public void StandingAtAStopAngersTheRoadMoreSlowlyThanStandingAnywhere()
        {
            Shift stop = Fixture.Shift(5), road = Fixture.Shift(5);
            Fixture.PutAt(stop, "TUGU_KUJANG");
            road.Car.Place(Kerb, Fixture.Quiet, 0f);
            foreach (Shift s in new[] { stop, road }) { Fixture.Run(s, 6f, new DriverInput(0f, 0f, 1f)); s.PressSignal(TurnSignal.Left); s.ToggleDoor(); Fixture.Run(s, 24f); }
            Assert.That(stop.RoadPressure, Is.LessThan(75f));
            Assert.That(road.RoadPressure, Is.GreaterThan(stop.RoadPressure + 15f));
        }

        [Test]
        public void WhoeverGetsOffInAngerDoesNotPay()
        {
            Shift s = AtStop("KATEDRAL", 7, false);
            s.Passengers.StartOnBoard(2);
            Passenger angry = s.Passengers.All[0], home = s.Passengers.All[1];
            angry.destinationStopId = "END";
            angry.patience = 5f;
            home.destinationStopId = "KATEDRAL";
            home.patience = 5f;
            int cash = s.Ledger.Cash;
            s.ToggleDoor();
            Fixture.Run(s, 8f);
            Assert.That(s.Passengers.OnBoard, Is.Zero);
            Assert.That(s.Ledger.Cash - cash, Is.EqualTo(s.Rules.fareRp), "only the one who is where they wanted to be");
            Assert.That(s.PassengersServed, Is.EqualTo(1));
        }

        [Test]
        public void ClosingTheGameDoesNotEndTheWait()
        {
            Shift s = AtStop("KATEDRAL", 7, false);
            s.ToggleDoor();
            Fixture.Run(s, 50f);
            Shift back = Shift.Load(Fixture.Copy(s.Save()), Fixture.Rules(), Fixture.Map(), Fixture.Stations(), Fixture.Holidays());
            Assert.That(back.NgetemFor, Is.EqualTo(s.NgetemFor));
        }

        // ---------------------------------------------------------------- countdown

        [Test]
        public void TheClockOfTheTripRunsDownAndEverySectionAddsItsTime()
        {
            Shift s = At(Fixture.Quiet, 7, false);
            Assert.That(s.TimeLeft, Is.EqualTo(900f).Within(0.1f));
            Fixture.Run(s, 10f);
            Assert.That(s.TimeLeft, Is.EqualTo(890f).Within(0.1f));
            Assert.That(HudState.Countdown(s), Is.EqualTo("14:50"));
            s.Car.Place(-1.6f, s.Map.Stop("TAMAN_TOPI").z + 8f, 0f);
            Fixture.Run(s, 1f);
            Assert.That(s.TimeLeft, Is.EqualTo(889f + 900f).Within(0.2f));
            Assert.That(s.TripSection, Is.EqualTo(2));
            Fixture.Run(s, 1f);
            Assert.That(s.TimeLeft, Is.LessThan(1789f), "only once");
        }

        [Test]
        public void TooLateMeansNoNextLevel()
        {
            Shift late = AtStop("END", 7, false), early = AtStop("END", 7, false);
            foreach (Shift s in new[] { late, early }) typeof(Shift).GetProperty("Taken").SetValue(s, 9);
            Fixture.Run(early, 1f);
            Fixture.Run(late, 1f);
            late.Trip.timeLeft = -5f;
            Assert.That(HudState.Countdown(late), Is.EqualTo("+0:05"));
            Assert.That(late.FinishRit(), Is.True);
            Assert.That(early.FinishRit(), Is.True);
            Assert.That(late.Career.level, Is.EqualTo(1));
            Assert.That(early.Career.level, Is.EqualTo(2));
        }

        [Test]
        public void TheEndOfTheTimeIsAnnouncedOnce()
        {
            Shift s = At(Fixture.Quiet, 7, false);
            s.Trip.timeLeft = 121f;
            List<string> told = Told(s, 3f);
            Assert.That(told.Count(t => t.StartsWith("Dua menit lagi")), Is.EqualTo(1));
            s.Trip.timeLeft = 1f;
            told = Told(s, 4f);
            Assert.That(told.Count(t => t.StartsWith("Waktu tahap 1 habis")), Is.EqualTo(1));
        }

        // ---------------------------------------------------------------- rain

        static List<bool[]> Trips(uint seed, int trips)
        {
            Shift s = Fixture.Empty(seed);
            var all = new List<bool[]>();
            for (int i = 0; i < trips; i++)
            {
                s.PlanTrip();
                all.Add(Enumerable.Range(0, 88).Select(k => s.Trip.RainsAt(100f + k * 100f)).ToArray());
            }
            return all;
        }

        [Test]
        public void ItRainsInFourOfTenTripsAndNotAlwaysTheWholeWay()
        {
            int whole = 0, spots = 0;
            for (uint seed = 1; seed <= 10; seed++)
            {
                List<bool[]> ten = Trips(seed * 977u, 10);
                Assert.That(ten.Count(t => t.Any(r => r)), Is.EqualTo(4), "seed " + seed);
                whole += ten.Count(t => t.All(r => r));
                spots += ten.Count(t => t.Any(r => r) && !t.All(r => r));
            }
            Assert.That(whole, Is.GreaterThan(0));
            Assert.That(spots, Is.GreaterThan(whole));
        }

        [Test]
        public void RainStartsOnTheWayAndStopsAgain()
        {
            Shift s = At(Fixture.Quiet, 7, false);
            s.Trip.rainFrom = new[] { 700f };
            s.Trip.rainTo = new[] { 1200f };
            Fixture.Run(s, 0.1f);
            Assert.That(s.Demand.Weather, Is.EqualTo(Weather.Clear));
            s.Car.Place(-1.6f, 750f, 0f);
            Assert.That(Told(s, 1f), Has.Some.StartsWith("Hujan turun"));
            Assert.That(s.Demand.Weather, Is.EqualTo(Weather.Rain));
            s.Car.Place(-1.6f, 1250f, 0f);
            Assert.That(Told(s, 1f), Has.Some.StartsWith("Hujan reda"));
            Assert.That(s.Demand.Weather, Is.EqualTo(Weather.Clear));
        }

        [Test]
        public void FewerPeopleWantAnAngkotInTheRain()
        {
            int dry = 0, wet = 0;
            for (uint seed = 1; seed <= 6; seed++)
                foreach (bool rain in new[] { false, true })
                {
                    Shift s = At(150f, seed);
                    if (rain) { s.Trip.rainFrom = new[] { 0f }; s.Trip.rainTo = new[] { 9999f }; }
                    Fixture.Run(s, 0.1f);
                    for (float z = 200f; z < 5000f; z += 60f) { s.Car.Place(-1.6f, z, 0f); Fixture.Run(s, 0.5f); }
                    if (rain) wet += s.Passengers.NextId; else dry += s.Passengers.NextId;
                }
            Assert.That(wet, Is.LessThan(dry * 0.65f));
            Assert.That(wet, Is.GreaterThan(dry * 0.25f));
        }

        [Test]
        public void TheChoiceOfThePlayerIsStrongerThanThePlan()
        {
            Shift s = At(Fixture.Quiet, 7, false);
            s.Sky = Weather.Rain;
            Fixture.Run(s, 0.1f);
            Assert.That(s.Demand.Weather, Is.EqualTo(Weather.Rain));
            s.Sky = null;
            Fixture.Run(s, 0.1f);
            Assert.That(s.Demand.Weather, Is.EqualTo(Weather.Clear));
        }

        // ---------------------------------------------------------------- award

        [Test]
        public void ThePerfectTripIsALegendAndTheWorstIsNot()
        {
            Shift best = AtStop("END", 7, false), worst = AtStop("END", 7, false);
            typeof(Shift).GetProperty("Taken").SetValue(best, 30);
            best.Trip.arrived = 30;
            best.Trip.patience = 30 * 92f;
            best.Trip.full = true;
            typeof(Shift).GetProperty("RivalTaken").SetValue(worst, 30);
            worst.Trip.timeLeft = -400f;
            worst.Trip.hits = 4;
            worst.Trip.offences = 6;
            worst.Trip.arrived = 5;
            worst.Trip.patience = 5 * 10f;
            int cash = best.Ledger.Cash;
            best.FinishRit();
            worst.FinishRit();
            Assert.That(best.Award.Title, Is.EqualTo("Legenda 03"));
            Assert.That(best.Award.Medals.All(m => m.Won || m.Name == "Tembus hujan"), Is.True);
            Assert.That(best.Ledger.Cash - cash, Is.EqualTo(best.Award.BonusRp));
            Assert.That(best.Career.best, Is.EqualTo(best.Award.Points));
            Assert.That(worst.Award.Title, Is.EqualTo("Sopir tembak"));
            Assert.That(worst.Award.BonusRp, Is.Zero);
            Assert.That(worst.Award.Medals.Any(m => m.Won), Is.False);
        }

        [Test]
        public void TheTripRemembersItselfInTheSave()
        {
            Shift s = At(Fixture.Quiet, 7, false);
            s.Trip.rainFrom = new[] { 0f };
            s.Trip.rainTo = new[] { 900f };
            Fixture.Run(s, 5f);
            s.Trip.honks = 3;
            Shift back = Shift.Load(Fixture.Copy(s.Save()), Fixture.Rules(), Fixture.Map(), Fixture.Stations(), Fixture.Holidays());
            Assert.That(back.TimeLeft, Is.EqualTo(s.TimeLeft));
            Assert.That(back.Trip.honks, Is.EqualTo(3));
            Assert.That(back.Demand.Weather, Is.EqualTo(Weather.Rain));
            Assert.That(back.Trip.rainyLeft, Is.EqualTo(s.Trip.rainyLeft));
        }
    }
}
