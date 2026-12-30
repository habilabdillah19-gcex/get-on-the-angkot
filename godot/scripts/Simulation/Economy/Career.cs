using System;

namespace Angkot3D
{
    public enum Upgrade { OwnAngkot, Brakes, Engine, Seats, FleetAngkot }

    /// <summary>From a rented angkot to an own one, better parts and a small fleet.</summary>
    [Serializable]
    public sealed class Career
    {
        public bool owned, brakes, engine, seats;
        public int fleet;
        /// <summary>Step of the competition with the other drivers, 1 to 20. Rises when a trip is won.</summary>
        public int level = 1;
        /// <summary>Trips won against the other drivers, and the highest level is done.</summary>
        public int wins;
        public bool champion;
        /// <summary>Most points in the award of a trip.</summary>
        public int best;

        public string Title { get { return fleet > 0 ? "Juragan, " + (fleet + 1) + " angkot" : owned ? "Angkot sendiri" : "Angkot sewa"; } }
        /// <summary>Rent owed to the owner per day. None once the angkot is the player's own.</summary>
        public int DailyRent(GameRules rules) { return owned ? 0 : rules.setoranTargetRp; }

        public bool Has(Upgrade item)
        {
            switch (item)
            {
                case Upgrade.OwnAngkot: return owned;
                case Upgrade.Brakes: return brakes;
                case Upgrade.Engine: return engine;
                case Upgrade.Seats: return seats;
                default: return false;
            }
        }

        public static int Price(Upgrade item, GameRules rules)
        {
            switch (item)
            {
                case Upgrade.OwnAngkot: return rules.ownAngkotRp;
                case Upgrade.Brakes: return rules.brakeUpgradeRp;
                case Upgrade.Engine: return rules.engineUpgradeRp;
                case Upgrade.Seats: return rules.seatUpgradeRp;
                default: return rules.fleetAngkotRp;
            }
        }

        public bool Buy(Upgrade item, GameRules rules, Ledger ledger, string time)
        {
            if (Has(item) || item == Upgrade.FleetAngkot && !owned) return false;
            string id = "BUY:" + item + (item == Upgrade.FleetAngkot ? ":" + (fleet + 1) : "");
            if (!ledger.Post(id, EntryType.Purchase, -Price(item, rules), time)) return false;
            switch (item)
            {
                case Upgrade.OwnAngkot: owned = true; break;
                case Upgrade.Brakes: brakes = true; break;
                case Upgrade.Engine: engine = true; break;
                case Upgrade.Seats: seats = true; break;
                case Upgrade.FleetAngkot: fleet++; break;
            }
            return true;
        }
    }
}
