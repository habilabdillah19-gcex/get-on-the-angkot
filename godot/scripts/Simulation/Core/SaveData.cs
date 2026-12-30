using System;

namespace Angkot3D
{
    /// <summary>Everything needed to continue a shift. Other traffic is not saved, it is spawned again.</summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 2;

        public int schemaVersion = CurrentVersion;
        /// <summary>Saves from before there was a second route are on 03.</summary>
        public string route = "03";
        public string time = "";
        public int rit, day, reputation, openingCash, condition, repairEstimate, collisions, nextPassenger, passengersServed, taken, rivalTaken;
        public uint random;
        public float x, z, heading, fuel, roadPressure, signalTime, ngetem;
        public float[] damageZones = new float[4];
        public int[] violations = new int[0];
        public bool rain, doorOpen, engineOn, mustInspect;
        public string phase = "";
        public LedgerEntry[] ledger = new LedgerEntry[0];
        public Passenger[] passengers = new Passenger[0];
        public Career career = new Career();
        public TripLog trip = new TripLog();
    }
}
