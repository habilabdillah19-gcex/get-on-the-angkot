using System;
using System.Text.Json;
using Godot;

namespace Angkot3D
{
    /// <summary>Reads the JSON tables that are shared by the game, the minimap, the Blender scripts and the tests.</summary>
    public static class GameData
    {
        public static readonly JsonSerializerOptions Format = new JsonSerializerOptions { IncludeFields = true, IgnoreReadOnlyProperties = true };

        public sealed class Prop
        {
            public string model = "", signal = "";
            /// <summary>For traffic lights: this pole stands in the side street.</summary>
            public bool cross;
            /// <summary>stretch and deep fit a model of the building kit to the width and depth of a real outline.</summary>
            /// <summary>up is below zero where the ground lies lower than the road, beside a flyover.</summary>
            public float x, z, up, yaw, scale = 1f, stretch = 1f, deep = 1f;
        }

        /// <summary>Lamp in the yard of one of the buildings along the street.</summary>
        public sealed class Flood
        {
            public float x, y, z;
            public bool cool;
        }

        public sealed class PropTable
        {
            public Prop[] props = new Prop[0];
            public Flood[] floods = new Flood[0];
        }

        public static GameRules Rules()
        {
            var rules = Read<GameRules>("data/game_rules");
            rules.Validate();
            return rules;
        }

        public static readonly string[] Routes = { "03", "07" };
        /// <summary>The route whose files are read when none is named.</summary>
        public static string Route = Routes[0];

        static string File(string name, string route) { return "data/" + name + ((route ?? Route) == Routes[0] ? "" : "_" + (route ?? Route)); }

        public static RouteMap Map(string route = null) { return Read<RouteMap>(File("route_map", route)); }
        public static FuelStationTable Stations(string route = null) { return Read<FuelStationTable>(File("fuel_stations", route)); }
        public static HolidayTable Holidays() { return Read<HolidayTable>("data/calendar"); }
        public static PropTable Props() { return Read<PropTable>(File("props", null)); }

        public static T Read<T>(string file) where T : class
        {
            string path = "res://" + file + ".json", text = FileAccess.GetFileAsString(path);
            if (text.Length == 0) throw new InvalidOperationException("Data file missing: " + path);
            return JsonSerializer.Deserialize<T>(text, Format);
        }
    }
}
