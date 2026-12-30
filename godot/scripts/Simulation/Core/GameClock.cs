using System;
using System.Globalization;

namespace Angkot3D
{
    [Serializable]
    public sealed class HolidayTable
    {
        [Serializable]
        public sealed class Holiday { public string date = "", name = ""; }

        public string version = "";
        public Holiday[] holidays = new Holiday[0];

        public string NameOf(DateTime day)
        {
            string key = day.ToString("MM-dd", CultureInfo.InvariantCulture);
            foreach (Holiday h in holidays) if (h.date == key) return h.name;
            return "";
        }
    }

    /// <summary>Local date and time of the shift, and how far the evening has turned into night.</summary>
    public sealed class GameClock
    {
        public DateTime Now { get; private set; }
        readonly float dusk, night;

        public GameClock(DateTime start, string duskStart, string nightFull)
        {
            Now = start;
            dusk = Minutes(duskStart);
            night = Minutes(nightFull);
            if (night <= dusk) throw new InvalidOperationException("nightFull must be later than duskStart");
        }

        public static float Minutes(string time)
        {
            return (float)TimeSpan.ParseExact(time, "hh\\:mm", CultureInfo.InvariantCulture).TotalMinutes;
        }

        public float MinuteOfDay { get { return (float)Now.TimeOfDay.TotalMinutes; } }
        public bool Weekend { get { return Now.DayOfWeek == DayOfWeek.Saturday || Now.DayOfWeek == DayOfWeek.Sunday; } }

        /// <summary>0 in the peach evening, 1 at night.</summary>
        public float Night
        {
            get
            {
                float m = MinuteOfDay;
                if (m < 360f) return 1f;
                return Math.Min(1f, Math.Max(0f, (m - dusk) / (night - dusk)));
            }
        }

        public void Advance(float minutes)
        {
            if (minutes > 0f) Now = Now.AddSeconds(minutes * 60.0);
        }

        public void NextDay(string startTime) { Now = Now.Date.AddDays(1).AddMinutes(Minutes(startTime)); }

        static readonly string[] Days = { "Minggu", "Senin", "Selasa", "Rabu", "Kamis", "Jumat", "Sabtu" };
        public string DayName { get { return Days[(int)Now.DayOfWeek]; } }
        public string Text { get { return Now.ToString("HH\\:mm", CultureInfo.InvariantCulture); } }
    }
}
