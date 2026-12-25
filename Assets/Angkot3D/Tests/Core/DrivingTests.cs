using System;
using NUnit.Framework;

namespace Angkot3D.Tests
{
    [Parallelizable(ParallelScope.All)]
    public sealed class DrivingTests
    {
        static readonly DriverInput Gas = new DriverInput(0f, 1f, 0f), Brake = new DriverInput(0f, 0f, 1f);

        [Test]
        public void GasBrakeAndSteeringWork()
        {
            Shift s = Fixture.Empty();
            Fixture.Run(s, 5f, Gas);
            Assert.That(s.Car.Kmh, Is.InRange(20f, 46f));
            float x = s.Car.X;
            Fixture.Run(s, 0.6f, new DriverInput(1f, 0f, 0f));
            Assert.That(s.Car.X, Is.GreaterThan(x), "steering right moves right");
            Fixture.Run(s, 3f, Brake);
            Assert.That(s.Car.Stopped, Is.True);
        }

        [Test]
        public void BadInputIsIgnored()
        {
            Shift s = Fixture.Empty();
            Fixture.Run(s, 1f, new DriverInput(float.NaN, float.PositiveInfinity, float.NaN));
            Assert.That(Mathx.Finite(s.Car.X) && Mathx.Finite(s.Car.Speed), Is.True);
        }

        [Test]
        public void ReverseOnlyFromStandstill()
        {
            Shift s = Fixture.Empty();
            Fixture.Run(s, 2f, Gas);
            Assert.That(s.ToggleReverse(), Is.False);
            Fixture.Run(s, 3f, Brake);
            Assert.That(s.ToggleReverse(), Is.True);
            float z = s.Car.Z;
            Fixture.Run(s, 2f, Gas);
            Assert.That(s.Car.Z, Is.LessThan(z));
        }

        [Test]
        public void T07_SignalBlinksAndCancelsAfterTheLaneChange()
        {
            Shift s = Fixture.Empty();
            Fixture.Run(s, 3f, Gas);
            s.PressSignal(TurnSignal.Right);
            bool lit = false, dark = false;
            for (int i = 0; i < 60; i++)
            {
                HeadlessPhysics.Step(s, Gas);
                lit |= s.Signals.Lit;
                dark |= !s.Signals.Lit;
            }
            Assert.That(lit && dark, Is.True);
            Assert.That(s.Signals.State, Is.EqualTo(TurnSignal.Right), "stays on until the manoeuvre is done");
            for (int i = 0; i < 400 && s.Signals.State != TurnSignal.Off; i++)
                HeadlessPhysics.Step(s, new DriverInput(Mathx.Clamp((-1.4f - s.Car.X) * 0.5f - s.Car.Heading * 3f, -1f, 1f), 0.5f, 0f));
            Assert.That(s.Signals.State, Is.EqualTo(TurnSignal.Off));
            Assert.That(s.Car.X, Is.GreaterThan(-2.7f));
            Assert.That(s.Law.Count(Violation.LaneChangeWithoutSignal), Is.Zero);
        }

        [Test]
        public void T07_LeftAndRightAreSeparateAndCanBeSwitchedOff()
        {
            Shift s = Fixture.Empty();
            s.PressSignal(TurnSignal.Left);
            Assert.That(s.Signals.State, Is.EqualTo(TurnSignal.Left));
            s.PressSignal(TurnSignal.Right);
            Assert.That(s.Signals.State, Is.EqualTo(TurnSignal.Right));
            s.PressSignal(TurnSignal.Right);
            Assert.That(s.Signals.State, Is.EqualTo(TurnSignal.Off));
        }

        /// <summary>Same seed, same steering. Only the signal and the gap to the car behind differ.</summary>
        static Shift ChangeLane(bool signal, float behind, float speedBehind, uint seed)
        {
            Shift s = Fixture.Empty(seed);
            s.Car.Place(-4f, -40f, 0f);
            s.Car.Speed = 5f;
            s.Traffic.Add("north_right", CarKind.Suv, s.Traffic.Along("north_right", -1.4f, -40f - behind), speedBehind);
            if (signal) s.PressSignal(TurnSignal.Right);
            Fixture.Run(s, 1.5f, new DriverInput(0f, 0.3f, 0f));
            for (int i = 0; i < 250; i++)
                HeadlessPhysics.Step(s, new DriverInput(Mathx.Clamp((-1.4f - s.Car.X) * 0.6f - s.Car.Heading * 3f, -1f, 1f), 0.3f, 0f));
            return s;
        }

        [Test]
        public void T07_NoSignalInAFreeLaneNeverCausesACollision([Range(1, 10)] int seed)
        {
            Shift s = ChangeLane(false, 38f, 8f, (uint)seed);
            Assert.That(s.Damage.Collisions, Is.Zero);
            Assert.That(s.Damage.Condition, Is.EqualTo(100));
            Assert.That(s.Law.Count(Violation.LaneChangeWithoutSignal), Is.EqualTo(1), "it is still an offence");
        }

        [Test]
        public void T07_SignalLowersTheRiskButDoesNotRemoveIt()
        {
            int with = 0, without = 0;
            for (uint seed = 1; seed <= 40; seed++)
            {
                with += ChangeLane(true, 12f, 10f, seed).Damage.Collisions > 0 ? 1 : 0;
                without += ChangeLane(false, 12f, 10f, seed).Damage.Collisions > 0 ? 1 : 0;
            }
            TestContext.WriteLine("collisions of 40: with signal " + with + ", without " + without);
            Assert.That(without, Is.GreaterThan(with));
            Assert.That(without, Is.LessThan(40), "not every careless move ends in contact");
            Assert.That(with, Is.GreaterThan(0), "the signal is not a shield");
        }

        [Test]
        public void T06_PassingTheStopLineOnRedCountsOnce()
        {
            Shift s = Fixture.Empty();
            while (s.Lights.Main != Light.Red) s.Lights.Step(0.1f);
            s.Car.Place(-1.4f, 143f, 0f);
            s.Car.Speed = 6f;
            Fixture.Run(s, 1.5f, new DriverInput(0f, 0f, 0f));
            Assert.That(s.Law.Count(Violation.RedLight), Is.EqualTo(1));
            Assert.That(s.Reputation, Is.LessThan(100));
        }

        [Test]
        public void T06_PassingOnGreenIsFineAndNpcStopsOnRed()
        {
            Shift s = Fixture.Empty();
            s.Car.Place(-4f, 0f, 0f);
            while (s.Lights.Main != Light.Red || s.Lights.MainRedFor > 0.5f) s.Lights.Step(0.1f);
            TrafficCar npc = s.Traffic.Add("north_right", CarKind.Sedan, s.Traffic.Along("north_right", -1.4f, 110f), 9f);
            Fixture.Run(s, 14f, Brake);
            Assert.That(npc.Z + npc.Length / 2f, Is.LessThan(150.3f).And.GreaterThan(140f));
            Fixture.Run(s, 14f, Brake);
            Assert.That(npc.Z, Is.GreaterThan(152f), "drives on once it is green");
        }

        [Test]
        public void T06_CarsWaitForPeopleStillOnTheCrossing()
        {
            Shift s = Fixture.Empty();
            s.Car.Place(-4f, 0f, 0f);
            while (s.Lights.Main != Light.Green || s.Lights.Time > 0.5f) s.Lights.Step(0.1f);
            Pedestrian p = s.People.Add(true);
            p.X = -3.4f;
            TrafficCar npc = s.Traffic.Add("north_right", CarKind.Sedan, s.Traffic.Along("north_right", -1.4f, 135f), 6f);
            bool hit = false;
            Pt push;
            for (int i = 0; i < 400; i++)
            {
                HeadlessPhysics.Step(s, Brake);
                hit |= npc.Box.Overlaps(new Box(new Pt(p.X, p.Z), 0f, 0.5f, 0.5f), out push);
            }
            Assert.That(hit, Is.False);
        }

        [Test]
        public void PedestrianContactEndsTheShiftSafely()
        {
            Shift s = Fixture.Empty();
            s.Touch(new Contact("W1", ImpactZone.Front, 3f, true));
            Assert.That(s.Phase, Is.EqualTo(ShiftPhase.Incident));
            Assert.That(s.Ledger.Cash, Is.EqualTo(60000), "no reward and no invented fine");
        }

        [Test]
        public void HornHasACooldownAndSpamCostsReputation()
        {
            Shift s = Fixture.Empty();
            Assert.That(s.Horn(), Is.True);
            Assert.That(s.Horn(), Is.False);
            int before = s.Reputation;
            for (int i = 0; i < 5; i++)
            {
                Fixture.Run(s, 2.1f, Brake);
                Assert.That(s.Horn(), Is.True);
            }
            Assert.That(s.Law.Count(Violation.HornSpam), Is.GreaterThanOrEqualTo(1));
            Assert.That(s.Reputation, Is.LessThan(before));
        }

        [Test]
        public void T13_StayingInTheForbiddenZoneIsWarnedOncePerEpisode()
        {
            Shift s = Fixture.Empty();
            Fixture.PutAt(s, "LARANGAN");
            Fixture.Run(s, 60f, Brake);
            Assert.That(s.Law.Count(Violation.RestrictedStop), Is.EqualTo(1));
            Assert.That(RuleEngine.Info(Violation.RestrictedStop).Authority, Is.EqualTo(Authority.SatpolPp));
            Assert.That(RuleEngine.Info(Violation.RedLight).Authority, Is.EqualTo(Authority.Polisi));
        }

        [Test]
        public void T13_RepeatedReportsOfOneEpisodeCountOnce()
        {
            var law = new RuleEngine();
            for (int i = 0; i < 500; i++)
            {
                law.Watch(Violation.RestrictedStop, true);
                law.Step(0.02f);
            }
            Assert.That(law.Count(Violation.RestrictedStop), Is.EqualTo(1));
            law.Step(5f);
            law.Watch(Violation.RestrictedStop, true);
            Assert.That(law.Count(Violation.RestrictedStop), Is.EqualTo(2));
        }
    }

    [Parallelizable(ParallelScope.All)]
    public sealed class CollisionTests
    {
        [Test]
        public void T08_PlayerHitsAnotherCarAndIsHitFromBehind()
        {
            Shift s = Fixture.Empty();
            s.Car.Place(-4f, 0f, 0f);
            s.Car.Speed = 7f;
            TrafficCar ahead = s.Traffic.Add("north_left", CarKind.Sedan, s.Traffic.Along("north_left", -4f, 10f), 0f);
            ahead.HeldFor = 60f;
            Fixture.Run(s, 3f, new DriverInput(0f, 0.6f, 0f));
            Assert.That(s.Damage.Collisions, Is.EqualTo(1));
            Assert.That(s.LastImpact, Is.EqualTo(ImpactZone.Front));
            Assert.That(s.Damage.Zone(ImpactZone.Front), Is.GreaterThan(0.2f));

            Shift t = Fixture.Empty();
            t.Car.Place(-4f, 0f, 0f);
            TrafficCar behind = t.Traffic.Add("north_left", CarKind.Mpv, t.Traffic.Along("north_left", -4f, -7f), 9f);
            Fixture.Run(t, 2f, new DriverInput(0f, 0f, 1f));
            Assert.That(t.Damage.Collisions, Is.EqualTo(1), "too close and too fast to stop");
            Assert.That(t.LastImpact, Is.EqualTo(ImpactZone.Rear));
            Assert.That(behind.Speed, Is.Zero);
        }

        [Test]
        public void T08_NearMissDoesNoDamage()
        {
            Shift s = Fixture.Empty();
            s.Car.Place(-4f, 0f, 0f);
            s.Traffic.Add("north_right", CarKind.Motor, s.Traffic.Along("north_right", -1.4f, -20f), 9f);
            Fixture.Run(s, 5f, new DriverInput(0f, 0f, 1f));
            Assert.That(s.Damage.Condition, Is.EqualTo(100));
        }

        [Test]
        public void MotorcyclesFilterPastAQueueWithoutTouchingAnyone()
        {
            Shift s = Fixture.Empty();
            s.Car.Place(-4.25f, 0f, 0f);
            for (int i = 1; i < 8; i++) // the player stands in place 0
            {
                TrafficCar car = s.Traffic.Add(i < 4 ? "north_left" : "north_right", CarKind.Sedan, s.Traffic.Along(i < 4 ? "north_left" : "north_right", -2.7f, i % 4 * 7f), 0f);
                car.HeldFor = 60f;
                car.Lateral = car.LateralTarget = car.Keep = i < 4 ? -0.16f : 0.16f;
                car.Locate();
            }
            TrafficCar motor = s.Traffic.Add("north_left", CarKind.Motor, s.Traffic.Along("north_left", -4f, -35f), 8f);
            bool between = false;
            for (int i = 0; i < 900; i++)
            {
                Fixture.Run(s, Shift.FixedStep, new DriverInput(0f, 0f, 1f));
                between |= motor.Filtering && motor.X > -3.2f && motor.X < -2.2f;
                Pt push;
                foreach (TrafficCar c in s.Traffic.Cars) Assert.That(c == motor || !c.Box.Overlaps(motor.Box, out push), Is.True, "touches " + c.Id + " at z " + motor.Z);
            }
            Assert.That(between, Is.True);
            Assert.That(motor.Z, Is.GreaterThan(23f), "past the queue");
            Assert.That(s.Damage.Condition, Is.EqualTo(100));
        }

        [Test]
        public void T08_OneEpisodeCountsOnceAndStaysVisible()
        {
            var damage = new VehicleDamage(Fixture.Rules());
            var hit = new Contact("N1", ImpactZone.Right, 2f, true);
            Assert.That(damage.Register(hit), Is.True);
            for (int i = 0; i < 100; i++)
            {
                Assert.That(damage.Register(hit), Is.False);
                damage.Step(0.02f);
            }
            Assert.That(damage.Condition, Is.EqualTo(88));
            Assert.That(damage.RepairEstimate, Is.EqualTo(12000));
            damage.Step(5f);
            Assert.That(damage.Zone(ImpactZone.Right), Is.GreaterThan(0f), "dents stay until the repair");
            Assert.That(damage.Register(new Contact("N1", ImpactZone.Rear, 3f, false)), Is.True, "a later contact is a new one");
            Assert.That(damage.Condition, Is.EqualTo(70));
        }

        [TestCase(0.5f)] [TestCase(float.NaN)] [TestCase(float.NegativeInfinity)]
        public void T08_WeakOrInvalidContactsAreIgnored(float speed)
        {
            var damage = new VehicleDamage(Fixture.Rules());
            Assert.That(damage.Register(new Contact("N1", ImpactZone.Front, speed, true)), Is.False);
            Assert.That(damage.Condition, Is.EqualTo(100));
        }

        [Test]
        public void T09_InspectionIsNeededBeforeDrivingOn()
        {
            Shift s = Fixture.Empty();
            s.Touch(new Contact("N9", ImpactZone.Rear, 3f, false));
            Assert.That(s.Phase, Is.EqualTo(ShiftPhase.MustInspect));
            float z = s.Car.Z;
            Fixture.Run(s, 2f, new DriverInput(0f, 1f, 0f));
            Assert.That(s.Car.Z, Is.EqualTo(z));
            Assert.That(s.Inspect(), Is.True);
            Fixture.Run(s, 4f, new DriverInput(0f, 1f, 0f));
            Assert.That(s.Phase, Is.EqualTo(ShiftPhase.Driving));
            Assert.That(s.Car.Z, Is.GreaterThan(z));
            Assert.That(s.Ledger.Total(EntryType.Repair), Is.Zero, "the estimate is not paid automatically");
        }

        [Test]
        public void T09_BadlyDamagedAngkotIsTowedAndWorkshopChargesOnce()
        {
            Shift s = Fixture.Empty();
            s.Ledger.Post("FARE:test", EntryType.Fare, 100000, "17:35");
            s.Touch(new Contact("N1", ImpactZone.Front, 9f, true));
            s.Inspect();
            Fixture.Run(s, 4f);
            s.Touch(new Contact("N2", ImpactZone.Left, 5f, true));
            Assert.That(s.Damage.Drivable, Is.False);
            s.Inspect();
            Fixture.Run(s, 4f);
            Assert.That(s.Phase, Is.EqualTo(ShiftPhase.Towed));
            Assert.That(s.NextRit(), Is.False, "not road worthy");
            int bill = s.Damage.RepairEstimate, cash = s.Ledger.Cash;
            Assert.That(s.RepairAtWorkshop(), Is.True);
            Assert.That(s.RepairAtWorkshop(), Is.False);
            Assert.That(s.Ledger.Cash, Is.EqualTo(cash - bill));
            Assert.That(s.Damage.Condition, Is.EqualTo(100));
            Assert.That(s.NextRit(), Is.True);
        }

        [Test]
        public void WorkshopOnTheRouteRepairsAStandingAngkot()
        {
            Shift s = Fixture.Empty();
            s.Touch(new Contact("N1", ImpactZone.Rear, 2f, false));
            s.Inspect();
            Fixture.Run(s, 4f);
            Assert.That(s.RepairAtWorkshop(), Is.False);
            Fixture.PutAt(s, "BENGKEL");
            Assert.That(s.RepairAtWorkshop(), Is.True);
            Assert.That(s.Ledger.Total(EntryType.Repair), Is.EqualTo(12000));
        }
    }
}
