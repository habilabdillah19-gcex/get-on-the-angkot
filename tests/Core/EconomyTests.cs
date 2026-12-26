using System;
using System.Linq;
using NUnit.Framework;

namespace Angkot3D.Tests
{
    [Parallelizable(ParallelScope.All)]
    public sealed class EconomyTests
    {
        [Test]
        public void T10_DistanceAndIdlingBurnFuelOnlyWhileTheEngineRuns()
        {
            var tank = new FuelTank(Fixture.Rules(), 1.7f);
            tank.Burn(7f, 0f, 1f);
            Assert.That(tank.Liters, Is.EqualTo(0.7f).Within(0.001f));
            tank.Burn(0f, 10f, 1f);
            Assert.That(tank.Liters, Is.EqualTo(0.58f).Within(0.001f));
            tank.Burn(-5f, -5f, 1f);
            tank.Burn(float.NaN, 0f, 1f);
            Assert.That(tank.Liters, Is.EqualTo(0.58f).Within(0.001f));

            Shift s = Fixture.Empty();
            s.ToggleEngine();
            float before = s.Fuel.Liters;
            Fixture.Run(s, 20f);
            Assert.That(s.Fuel.Liters, Is.EqualTo(before));
        }

        [Test]
        public void T10_WarningRangeAndReserve()
        {
            var tank = new FuelTank(Fixture.Rules(), 1.4f);
            Assert.That(tank.Low, Is.True);
            Assert.That(tank.RangeKm(), Is.EqualTo(9.8f).Within(0.01f));
            Assert.That(tank.SafeRangeKm(), Is.EqualTo(6.3f).Within(0.01f));
        }

        [Test]
        public void T10_EmptyTankStopsTheEngineAndHelpComesToTheAngkot()
        {
            Shift s = Fixture.Empty();
            s.Fuel.Burn(15.38f, 0f, 1f);
            Fixture.Run(s, 12f, new DriverInput(0f, 1f, 0f));
            Assert.That(s.Fuel.Empty, Is.True);
            Assert.That(s.EngineOn, Is.False);
            Fixture.Run(s, 12f, new DriverInput(0f, 0f, 1f));
            float x = s.Car.X, z = s.Car.Z;
            Assert.That(s.ToggleEngine(), Is.False);
            Assert.That(s.CallRescue(), Is.True);
            Fixture.Run(s, 15f);
            Assert.That(s.Fuel.Liters, Is.EqualTo(1f).Within(0.001f));
            Assert.That(s.Car.X, Is.EqualTo(x));
            Assert.That(s.Car.Z, Is.EqualTo(z), "no teleport");
            Assert.That(s.ToggleEngine(), Is.True);
        }

        [Test]
        public void T11_RefuelNeedsStationStopEngineOffCashAndRoom()
        {
            Shift s = Fixture.Empty();
            s.ToggleEngine();
            Assert.That(s.Refuel(3), Is.False, "not at a station");
            s.ToggleEngine();
            Fixture.PutAt(s, "SPBU");
            Assert.That(s.Refuel(3), Is.False, "engine runs");
            s.ToggleEngine();
            Assert.That(s.Refuel(34), Is.False, "tank too small");
            Assert.That(s.Refuel(7), Is.False, "costs more than the cash");
            Assert.That(s.Refuel(0), Is.False);
            Assert.That(s.Refuel(3), Is.True);
            Assert.That(s.Refuel(3), Is.False, "already filling");
            Fixture.Run(s, 12f);
            Assert.That(s.Fuel.Liters, Is.EqualTo(5.2f).Within(0.001f));
            Assert.That(s.Ledger.Cash, Is.EqualTo(30000));
            Assert.That(s.Ledger.Entries.Count, Is.EqualTo(1));
            Assert.That(s.Ledger.Entries[0].amountRp, Is.EqualTo(-30000));
        }

        [Test]
        public void T11_OnlyTheModeledStationCanBeReached()
        {
            Shift s = Fixture.Empty();
            var options = s.FuelOptions();
            Assert.That(options.Count, Is.EqualTo(3));
            Assert.That(options.Single(o => o.Reachable).Station.id, Is.EqualTo("SINDANG_BARANG_LOJI"));
            Assert.That(options.Where(o => !o.Station.Modeled).Select(o => o.Station.id), Is.EquivalentTo(new[] { "VETERAN", "SINDANG_BARANG" }));
            s.Car.Place(-2.45f, s.Map.Stop("SPBU").z + 40f, 0f);
            Assert.That(s.FuelOptions().Any(o => o.Reachable), Is.False, "one way road, the station lies behind");
        }

        /// <summary>The 45 second example of the handover, section 8.</summary>
        [Test]
        public void T14_HandoverSnapshotReconciles()
        {
            GameRules rules = Fixture.Rules();
            var ledger = new Ledger(rules.startingCashRp);
            var damage = new VehicleDamage(rules);
            Assert.That(ledger.Post("FARE:P1", EntryType.Fare, 5000, "18:51"), Is.True);
            Assert.That(ledger.Post("FARE:P1", EntryType.Fare, 5000, "18:51"), Is.False, "same id");
            Assert.That(ledger.Post("FARE:P2", EntryType.Fare, 5000, "18:51"), Is.True);
            Assert.That(ledger.Post("Fuel:1", EntryType.Fuel, -30000, "18:40"), Is.True);
            damage.Register(new Contact("N1", ImpactZone.Right, 2f, true));
            damage.Register(new Contact("N2", ImpactZone.Rear, 3f, false));
            Assert.That(ledger.Cash, Is.EqualTo(40000));
            Assert.That(ledger.Revenue, Is.EqualTo(10000));
            Assert.That(rules.setoranTargetRp - ledger.Revenue, Is.EqualTo(90000));
            Assert.That(damage.Condition, Is.EqualTo(70));
            Assert.That(damage.RepairEstimate, Is.EqualTo(30000));
            Assert.That(ledger.NetProfit, Is.EqualTo(-20000), "the estimate is not in the books");
        }

        [Test]
        public void T14_LedgerRefusesOverdraftAndWrongSigns()
        {
            var ledger = new Ledger(1000);
            Assert.That(ledger.Post("a", EntryType.Fuel, -2000, ""), Is.False);
            Assert.That(ledger.Post("b", EntryType.Fuel, 500, ""), Is.False);
            Assert.That(ledger.Post("c", EntryType.Fare, -500, ""), Is.False);
            Assert.That(ledger.Post("", EntryType.Fare, 500, ""), Is.False);
            Assert.That(ledger.Cash, Is.EqualTo(1000));
        }

        [Test]
        public void RentIsPaidOnceAtTheEndOfTheDay()
        {
            Shift s = Fixture.Empty();
            s.Ledger.Post("FARE:x", EntryType.Fare, 100000, "18:00");
            Fixture.PutAt(s, "END");
            s.Passengers.Restore(new Passenger[0], 1);
            Assert.That(s.FinishRit(), Is.True);
            Assert.That(s.EndDay(), Is.True);
            Assert.That(s.EndDay(), Is.False);
            Assert.That(s.Ledger.Cash, Is.EqualTo(60000));
            Assert.That(s.Ledger.NetProfit, Is.EqualTo(0));
            Assert.That(s.NextDay(), Is.True);
            Assert.That(s.Clock.Text, Is.EqualTo("17:35"));
            Assert.That(s.Ledger.OpeningCash, Is.EqualTo(60000));
        }

        [Test]
        public void ProgressFromRentedToOwnToFleet()
        {
            GameRules rules = Fixture.Rules();
            var ledger = new Ledger(5000000);
            var career = new Career();
            Assert.That(career.DailyRent(rules), Is.EqualTo(100000));
            Assert.That(career.Buy(Upgrade.FleetAngkot, rules, ledger, ""), Is.False, "own one first");
            Assert.That(career.Buy(Upgrade.OwnAngkot, rules, ledger, ""), Is.True);
            Assert.That(career.Buy(Upgrade.OwnAngkot, rules, ledger, ""), Is.False);
            Assert.That(career.DailyRent(rules), Is.Zero);
            Assert.That(career.Buy(Upgrade.FleetAngkot, rules, ledger, ""), Is.True);
            Assert.That(career.Title, Is.EqualTo("Juragan, 2 angkot"));
        }
    }

    public sealed class SaveTests
    {
        static Shift Reload(Shift s) { return Shift.Load(Fixture.Copy(s.Save()), Fixture.Rules(), Fixture.Map(), Fixture.Stations(), Fixture.Holidays()); }

        [Test]
        public void T15_SaveKeepsMoneyFuelPeopleDamageRulesAndPosition()
        {
            Shift s = Fixture.Shift(5);
            new BotDriver(s).Drive(150f);
            s.Touch(new Contact("N99", ImpactZone.Right, 2f, true));
            s.Law.Watch(Violation.RestrictedStop, true);
            Shift t = Reload(s);
            Assert.That(t.Ledger.Cash, Is.EqualTo(s.Ledger.Cash));
            Assert.That(t.Ledger.Revenue, Is.EqualTo(s.Ledger.Revenue).And.GreaterThan(0));
            Assert.That(t.Fuel.Liters, Is.EqualTo(s.Fuel.Liters).Within(0.0001f));
            Assert.That(t.Passengers.OnBoard, Is.EqualTo(s.Passengers.OnBoard));
            Assert.That(t.Passengers.All.Select(p => p.id + p.state + p.destinationStopId + p.seatIndex), Is.EqualTo(s.Passengers.All.Select(p => p.id + p.state + p.destinationStopId + p.seatIndex)));
            Assert.That(t.Damage.Condition, Is.EqualTo(s.Damage.Condition));
            Assert.That(t.Damage.Zones, Is.EqualTo(s.Damage.Zones));
            Assert.That(t.Damage.RepairEstimate, Is.EqualTo(s.Damage.RepairEstimate));
            Assert.That(t.Law.Counts, Is.EqualTo(s.Law.Counts));
            Assert.That(t.Reputation, Is.EqualTo(s.Reputation));
            Assert.That(t.RouteProgress, Is.EqualTo(s.RouteProgress).Within(0.0001f));
            Assert.That(t.Clock.Text, Is.EqualTo(s.Clock.Text));
            Assert.That(t.Lights.Time, Is.EqualTo(s.Lights.Time).Within(0.001f));
            Assert.That(t.Phase, Is.EqualTo(ShiftPhase.MustInspect));
        }

        [Test]
        public void T15_ReloadedPassengersDoNotPayTwice()
        {
            Shift s = Fixture.Empty();
            Fixture.PutAt(s, "KATEDRAL");
            s.ToggleDoor();
            Fixture.Run(s, 6f);
            int paid = s.Ledger.Revenue;
            Assert.That(paid, Is.GreaterThan(0));
            Shift t = Reload(s);
            t.Traffic.Spawning = false;
            Fixture.Run(t, 30f);
            Assert.That(t.Ledger.Entries.Select(e => e.id), Is.Unique);
            Assert.That(t.Ledger.Revenue, Is.EqualTo(t.PassengersServed * 5000));
        }

        [Test]
        public void T15_UnknownSaveFormatIsRejected()
        {
            SaveData data = Fixture.Shift().Save();
            data.schemaVersion = 99;
            Assert.Throws<InvalidOperationException>(() => Shift.Load(data, Fixture.Rules(), Fixture.Map(), Fixture.Stations(), Fixture.Holidays()));
        }
    }
}
