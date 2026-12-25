using System;
using System.IO;

namespace Angkot3D.Tests
{
    /// <summary>Loads the shipped data files, in the Unity test runner and with plain dotnet.</summary>
    static class Fixture
    {
        /// <summary>A quiet place on Jalan Pajajaran: two lanes each way, no stop, crossing or side street near.</summary>
        public const float Quiet = 230f;
        /// <summary>Two-way street with a broken middle line.</summary>
        public const float Broken = 6230f;
        public static readonly DateTime Weekday = new DateTime(2026, 12, 22), Saturday = new DateTime(2026, 12, 26), Christmas = new DateTime(2026, 12, 25);

        public static GameRules Rules() { return Read<GameRules>("game_rules.json"); }
        public static RouteMap Map() { return Read<RouteMap>("route_map.json"); }
        public static FuelStationTable Stations() { return Read<FuelStationTable>("fuel_stations.json"); }
        public static HolidayTable Holidays() { return Read<HolidayTable>("calendar.json"); }

        public static Shift Shift(uint seed = 7, DateTime? day = null, Weather weather = Weather.Clear)
        {
            return new Shift(Rules(), Map(), Stations(), Holidays(), day ?? Weekday, seed, weather);
        }

        /// <summary>A shift without other road users, so only the tested rule can act.</summary>
        public static Shift Empty(uint seed = 7)
        {
            Shift s = Shift(seed);
            s.Traffic.Spawning = false;
            s.People.Spawning = false;
            s.Passengers.Spawning = false;
            return s;
        }

        public static void Run(Shift s, float seconds, DriverInput input = default(DriverInput))
        {
            for (float t = 0f; t < seconds; t += Angkot3D.Shift.FixedStep) HeadlessPhysics.Step(s, input);
        }

        public static void PutAt(Shift s, string stop)
        {
            StopZone z = s.Map.Stop(stop);
            s.Car.Place(z.x, z.z, 0f);
        }

        public static T Copy<T>(T value) { return FromJson<T>(ToJson(value)); }

        static T Read<T>(string file) { return FromJson<T>(File.ReadAllText(Path.Combine(Root(), "Assets/Angkot3D/Resources/Angkot3D/Data", file))); }

        static string Root()
        {
            string dir = Directory.GetCurrentDirectory();
            while (dir != null && !Directory.Exists(Path.Combine(dir, "Assets/Angkot3D"))) dir = Path.GetDirectoryName(dir);
            return dir ?? throw new DirectoryNotFoundException("Project root not found");
        }

#if HEADLESS
        static readonly System.Text.Json.JsonSerializerOptions Options = new System.Text.Json.JsonSerializerOptions { IncludeFields = true };
        static T FromJson<T>(string text) { return System.Text.Json.JsonSerializer.Deserialize<T>(text, Options); }
        static string ToJson<T>(T value) { return System.Text.Json.JsonSerializer.Serialize(value, Options); }
#else
        static T FromJson<T>(string text) { return UnityEngine.JsonUtility.FromJson<T>(text); }
        static string ToJson<T>(T value) { return UnityEngine.JsonUtility.ToJson(value); }
#endif
    }
}
