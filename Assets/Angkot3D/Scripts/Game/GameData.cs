using System;
using UnityEngine;

namespace Angkot3D
{
    /// <summary>Reads the JSON tables that are shared by the game, the scene builder, the minimap and the tests.</summary>
    public static class GameData
    {
        const string Folder = "Angkot3D/Data/";

        [Serializable]
        public sealed class Prop
        {
            public string model = "", signal = "";
            public float x, z, yaw, scale = 1f;
        }

        [Serializable]
        public sealed class PropTable { public Prop[] props = new Prop[0]; }

        public static GameRules Rules()
        {
            var rules = Read<GameRules>("game_rules");
            rules.Validate();
            return rules;
        }

        public static RouteMap Map() { return Read<RouteMap>("route_map"); }
        public static FuelStationTable Stations() { return Read<FuelStationTable>("fuel_stations"); }
        public static HolidayTable Holidays() { return Read<HolidayTable>("calendar"); }
        public static PropTable Props() { return Read<PropTable>("props"); }

        static T Read<T>(string file) where T : class
        {
            var asset = Resources.Load<TextAsset>(Folder + file);
            if (asset == null) throw new InvalidOperationException("Data file missing: " + file);
            return JsonUtility.FromJson<T>(asset.text);
        }
    }
}
