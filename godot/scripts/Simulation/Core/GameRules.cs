using System;

namespace Angkot3D
{
    /// <summary>Balance values from game_rules.json. All of them are simulation parameters.</summary>
    [Serializable]
    public sealed class GameRules
    {
        public string version = "";
        public int capacity, startingCashRp, fareRp, setoranTargetRp, fuelPriceRpPerLiter;
        public float startingFuelL, tankCapacityL, warnLiters, reserveLiters, nominalKmPerLiter, idleLitersPerMinute;
        /// <summary>One metre in the scene counts as this many metres of the real trip.</summary>
        public float distanceCompression;
        public float refuelSecondsPerLiter;
        public string clockStart = "", duskStart = "", nightFull = "", shiftEnd = "";
        public float minutesPerRealSecond, returnMinutes;
        public float hornCooldownSec, hornSpamWindowSec;
        public int hornSpamCount;
        public float ngetemSec, ngetemStopSec, blockingGraceSec;
        /// <summary>Real seconds for each of the three sections of a trip.</summary>
        public float sectionSeconds;
        public float collisionThresholdMps, settlementRpPerMps, speedToleranceKmh, damagePerMps, inspectionSec, maxSpeedKmh;
        public int repairRpPerPoint, minDrivableCondition;
        public float rescueLiters, rescueMinutes;
        public int rescueCostRp, towCostRp;
        public float weekendStationMultiplier, holidayMultiplier, rainMultiplier, trainArrivalMultiplier, trainEveryMinutes, trainSurgeMinutes;
        public int ownAngkotRp, brakeUpgradeRp, engineUpgradeRp, seatUpgradeRp, fleetAngkotRp;

        public void Validate()
        {
            Require(capacity > 0, "capacity");
            Require(tankCapacityL > 0f && startingFuelL >= 0f && startingFuelL <= tankCapacityL, "fuel tank");
            Require(nominalKmPerLiter > 0f && distanceCompression > 0f, "fuel economy");
            Require(minutesPerRealSecond > 0f && maxSpeedKmh > 0f, "clock or speed");
            Require(sectionSeconds > 0f, "countdown");
            Require(fareRp >= 0 && fuelPriceRpPerLiter >= 0 && setoranTargetRp >= 0, "prices");
        }

        static void Require(bool ok, string what)
        {
            if (!ok) throw new InvalidOperationException("game_rules.json: invalid " + what);
        }
    }
}
