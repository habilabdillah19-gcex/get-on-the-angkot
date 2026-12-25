using System;

namespace Angkot3D
{
    public enum Weather { Clear, Rain }

    /// <summary>How many people want an angkot now. Fixtures for balance, not statistics.</summary>
    public sealed class Demand
    {
        readonly GameRules rules;
        readonly GameClock clock;
        readonly HolidayTable holidays;
        public Weather Weather;

        public Demand(GameRules rules, GameClock clock, HolidayTable holidays, Weather weather)
        {
            this.rules = rules;
            this.clock = clock;
            this.holidays = holidays;
            Weather = weather;
        }

        public string HolidayName { get { return holidays.NameOf(clock.Now); } }
        public bool DayOff { get { return clock.Weekend || HolidayName.Length > 0; } }

        public bool CommuterPeak
        {
            get
            {
                float h = clock.MinuteOfDay / 60f;
                return !DayOff && (h >= 6f && h < 9f || h >= 16f && h < 19f);
            }
        }

        public bool TrainJustArrived { get { return clock.MinuteOfDay % rules.trainEveryMinutes < rules.trainSurgeMinutes; } }

        /// <summary>1 is a quiet hour.</summary>
        public float Level(bool nearStation)
        {
            float h = clock.MinuteOfDay / 60f, level;
            if (DayOff) level = h >= 9f && h < 20f ? 1.4f : 0.8f;
            else level = CommuterPeak ? 2f : h >= 11f && h < 13f ? 1.4f : h >= 21f || h < 5f ? 0.5f : 1f;
            if (HolidayName.Length > 0) level *= rules.holidayMultiplier;
            if (nearStation && DayOff) level *= rules.weekendStationMultiplier;
            if (nearStation && TrainJustArrived) level *= rules.trainArrivalMultiplier;
            if (Weather == Weather.Rain) level *= rules.rainMultiplier;
            return level;
        }

        /// <summary>Share of the usual people who go out to the road in this weather.</summary>
        public float Outside { get { return Weather == Weather.Rain ? rules.rainMultiplier : 1f; } }

        /// <summary>New people per real second at one stop.</summary>
        public float ArrivalRate(bool nearStation) { return 0.045f * Level(nearStation); }

        /// <summary>1 is free flow. Used for traffic density, fuel use and waiting.</summary>
        public float Congestion { get { return 1f + (CommuterPeak ? 0.45f : DayOff ? 0.25f : 0.1f) + (Weather == Weather.Rain ? 0.15f : 0f); } }

        public string Summary
        {
            get
            {
                string holiday = HolidayName;
                string day = holiday.Length > 0 ? holiday : clock.Weekend ? "akhir pekan" : CommuterPeak ? "jam pulang kerja" : "hari kerja";
                return day + (Weather == Weather.Rain ? ", hujan" : "");
            }
        }
    }
}
