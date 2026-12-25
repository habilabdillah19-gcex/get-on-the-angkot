using System.Linq;
using NUnit.Framework;

namespace Angkot3D.Tests
{
    [Parallelizable(ParallelScope.All)]
    public sealed class PassengerTests
    {
        static Shift AtStop(int onBoard)
        {
            Shift s = Fixture.Empty();
            s.Passengers.Restore(new Passenger[0], 1);
            s.Passengers.StartOnBoard(onBoard);
            foreach (Passenger p in s.Passengers.All) p.destinationStopId = "END";
            Fixture.PutAt(s, "KATEDRAL");
            return s;
        }

        [Test]
        public void T03_TenthPassengerIsAcceptedAndEleventhRefused()
        {
            Shift s = AtStop(9);
            s.Passengers.AddWaiting("KATEDRAL", "TAMAN_TOPI");
            s.Passengers.AddWaiting("KATEDRAL", "TAMAN_TOPI");
            int refused = 0;
            s.Passengers.Refused += p => refused++;
            Assert.That(s.ToggleDoor(), Is.True);
            Fixture.Run(s, 14f);
            Assert.That(s.Passengers.OnBoard, Is.EqualTo(10));
            Assert.That(refused, Is.EqualTo(1));
            Assert.That(s.Passengers.WaitingAt("KATEDRAL"), Is.GreaterThanOrEqualTo(1));
            int[] seats = s.Passengers.All.Where(p => p.Inside).Select(p => p.seatIndex).ToArray();
            Assert.That(seats, Is.Unique.And.All.InRange(0, 9));
        }

        [Test]
        public void PassengerWalksToTheDoorInsteadOfTeleporting()
        {
            Shift s = AtStop(0);
            Passenger p = s.Passengers.AddWaiting("KATEDRAL", "TAMAN_TOPI");
            s.ToggleDoor();
            float lastX = p.x, lastZ = p.z, longest = 0f;
            while (p.state != PassengerState.Boarding)
            {
                HeadlessPhysics.Step(s, default(DriverInput));
                longest = System.Math.Max(longest, new Pt(p.x - lastX, p.z - lastZ).Length);
                lastX = p.x;
                lastZ = p.z;
            }
            Assert.That(longest, Is.LessThan(0.05f));
            Assert.That(s.Passengers.OnBoard, Is.Zero, "The seat is reserved but not taken yet");
            Assert.That(s.Passengers.SeatsTaken, Is.EqualTo(1));
        }

        [Test]
        public void ClosingTheDoorFreesTheReservedSeat()
        {
            Shift s = AtStop(0);
            s.Passengers.AddWaiting("KATEDRAL", "TAMAN_TOPI");
            s.ToggleDoor();
            Fixture.Run(s, 1.2f);
            Assert.That(s.Passengers.SeatsTaken, Is.EqualTo(1));
            s.ToggleDoor();
            Fixture.Run(s, 0.1f);
            Assert.That(s.DoorOpen, Is.False);
            Assert.That(s.Passengers.SeatsTaken, Is.Zero);
        }

        [Test]
        public void T04_DoorOpensOnlyWhenStoppedAtALegalStop()
        {
            Shift s = Fixture.Empty();
            Assert.That(s.ToggleDoor(), Is.False, "not at a stop");
            Fixture.PutAt(s, "KATEDRAL");
            s.Car.Speed = 2f;
            Assert.That(s.ToggleDoor(), Is.False, "moving");
            s.Car.Speed = 0f;
            Fixture.PutAt(s, "LARANGAN");
            Assert.That(s.ToggleDoor(), Is.False, "no waiting zone");
            Fixture.PutAt(s, "SPBU");
            Assert.That(s.ToggleDoor(), Is.False, "fuel station");
            Fixture.PutAt(s, "KATEDRAL");
            Assert.That(s.ToggleDoor(), Is.True);
        }

        [Test]
        public void T04_AngkotCannotMoveWithTheDoorOpen()
        {
            Shift s = AtStop(0);
            s.ToggleDoor();
            float z = s.Car.Z;
            Fixture.Run(s, 3f, new DriverInput(0f, 1f, 0f));
            Assert.That(s.Car.Z, Is.EqualTo(z).Within(0.001f));
            s.ToggleDoor();
            Fixture.Run(s, 3f, new DriverInput(0f, 1f, 0f));
            Assert.That(s.Car.Z, Is.GreaterThan(z + 3f));
        }

        [Test]
        public void T04_FareIsPaidExactlyOnceAtTheDestination()
        {
            Shift s = AtStop(2);
            s.Passengers.All[0].destinationStopId = "KATEDRAL";
            Assert.That(s.Ledger.Revenue, Is.Zero);
            for (int i = 0; i < 3; i++)
            {
                s.ToggleDoor();
                Fixture.Run(s, 4f);
                s.ToggleDoor();
                Fixture.Run(s, 1f);
            }
            Assert.That(s.Ledger.Revenue, Is.EqualTo(5000));
            Assert.That(s.Ledger.Entries.Count(e => e.type == EntryType.Fare), Is.EqualTo(1));
            Assert.That(s.Passengers.OnBoard, Is.EqualTo(1));
        }

        [Test]
        public void ImpatientPassengerAsksToLeaveAtTheNextStop()
        {
            Shift s = AtStop(1);
            s.Passengers.All[0].patience = 5f;
            Fixture.Run(s, 0.1f);
            Assert.That(s.Passengers.All[0].askedToLeaveEarly, Is.True);
            s.ToggleDoor();
            Fixture.Run(s, 4f);
            Assert.That(s.Passengers.OnBoard, Is.Zero);
        }

        [Test]
        public void PatienceAndRoadPressureAreSeparate()
        {
            Shift s = AtStop(5);
            float patience = s.Passengers.AveragePatience;
            s.Traffic.Add("north_left", CarKind.Mpv, s.Traffic.Along("north_left", -4.15f, Fixture.Quiet - 22f), 5f);
            s.Car.Place(-4.15f, Fixture.Quiet, 0f);
            Fixture.Run(s, 8f);
            Assert.That(s.RoadPressure, Is.GreaterThan(0f));
            Assert.That(s.Passengers.AveragePatience, Is.GreaterThan(patience - 15f));
        }
    }

    [Parallelizable(ParallelScope.All)]
    public sealed class DemandTests
    {
        static Demand At(System.DateTime day, string time, Weather weather = Weather.Clear)
        {
            GameRules rules = Fixture.Rules();
            return new Demand(rules, new GameClock(day.Date.AddMinutes(GameClock.Minutes(time)), rules.duskStart, rules.nightFull), Fixture.Holidays(), weather);
        }

        [Test]
        public void T12_EachKindOfDayHasItsOwnPattern()
        {
            float peak = At(Fixture.Weekday, "17:00").Level(false), noon = At(Fixture.Weekday, "12:00").Level(false), quiet = At(Fixture.Weekday, "14:00").Level(false);
            Assert.That(peak, Is.GreaterThan(noon));
            Assert.That(noon, Is.GreaterThan(quiet));
            Assert.That(At(Fixture.Saturday, "17:00").CommuterPeak, Is.False);
            Assert.That(At(Fixture.Saturday, "14:00").Level(true), Is.GreaterThan(At(Fixture.Saturday, "14:00").Level(false)));
            Assert.That(At(Fixture.Christmas, "14:00").HolidayName, Is.EqualTo("Hari Raya Natal"));
            Assert.That(At(Fixture.Christmas, "14:00").Level(false), Is.GreaterThan(At(Fixture.Saturday, "14:00").Level(false)));
            Assert.That(At(Fixture.Weekday, "14:00", Weather.Rain).Level(false), Is.EqualTo(quiet * 1.3f).Within(0.001f));
        }

        [Test]
        public void TrainArrivalFillsTheStopNearTheStation()
        {
            Demand arrived = At(Fixture.Weekday, "14:24"), between = At(Fixture.Weekday, "14:40");
            Assert.That(arrived.TrainJustArrived, Is.True);
            Assert.That(between.TrainJustArrived, Is.False);
            Assert.That(arrived.Level(true), Is.GreaterThan(between.Level(true)));
            Assert.That(arrived.Level(false), Is.EqualTo(between.Level(false)));
        }

        [Test]
        public void EveningTurnsIntoNight()
        {
            GameRules rules = Fixture.Rules();
            var clock = new GameClock(Fixture.Weekday.AddMinutes(GameClock.Minutes("17:35")), rules.duskStart, rules.nightFull);
            Assert.That(clock.Night, Is.Zero);
            clock.Advance(40f);
            Assert.That(clock.Night, Is.EqualTo(0.5f).Within(0.01f));
            clock.Advance(60f);
            Assert.That(clock.Night, Is.EqualTo(1f));
        }
    }
}
