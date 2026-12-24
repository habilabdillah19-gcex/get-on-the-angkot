using System;

namespace Angkot3D
{
    [Serializable]
    public sealed class FuelStation
    {
        public string id = "", name = "", number = "", address = "", stopId = "";
        public float referenceKm, queueSeconds;
        /// <summary>False for stations that are listed for reference but are not part of this segment.</summary>
        public bool Modeled { get { return !string.IsNullOrEmpty(stopId); } }
    }

    [Serializable]
    public sealed class FuelStationTable
    {
        public string source = "";
        public FuelStation[] stations = new FuelStation[0];
    }

    /// <summary>One line in the list of stations.</summary>
    public readonly struct StationOption
    {
        public readonly FuelStation Station;
        /// <summary>Simulated kilometres along the road, -1 when the station lies behind the angkot.</summary>
        public readonly float Km;
        public readonly bool Reachable;
        public StationOption(FuelStation station, float km, bool reachable) { Station = station; Km = km; Reachable = reachable; }
    }
}
