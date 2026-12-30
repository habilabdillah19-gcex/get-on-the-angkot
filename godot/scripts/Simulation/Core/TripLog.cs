using System;

namespace Angkot3D
{
    /// <summary>What one trip has to remember: its countdown, where it rains, and what counts for the award.</summary>
    [Serializable]
    public sealed class TripLog
    {
        /// <summary>Real seconds left. Every section of the route adds its own time, so what is saved is carried on.</summary>
        public float timeLeft;
        /// <summary>1 to 3.</summary>
        public int section = 1;
        /// <summary>Stretches of the route with rain, metres along the road.</summary>
        public float[] rainFrom = new float[0], rainTo = new float[0];
        /// <summary>The round of ten trips: how many are left, and how many of those get rain.</summary>
        public int tripsLeft, rainyLeft;

        public int offences, hits, arrived, angry, honks, waited;
        /// <summary>Sum of the patience of everybody who arrived.</summary>
        public float patience;
        public bool full, soaked;

        public bool RainsAt(float z)
        {
            for (int i = 0; i < rainFrom.Length; i++) if (z >= rainFrom[i] && z <= rainTo[i]) return true;
            return false;
        }
    }

    /// <summary>One thing to be proud of after a trip, or the reason why not.</summary>
    public readonly struct Medal
    {
        public readonly string Name, Detail;
        public readonly bool Won;
        public Medal(string name, bool won, string detail) { Name = name; Won = won; Detail = detail; }
    }

    /// <summary>Points, title and bonus of a finished trip. All of it is read from what really happened.</summary>
    public sealed class Award
    {
        public readonly int Points, BonusRp;
        public readonly string Title, Praise;
        public readonly Medal[] Medals;
        /// <summary>More points than on any trip before.</summary>
        public bool Record;

        static readonly int[] From = { 0, 40, 60, 75, 90 }, Bonus = { 0, 0, 10000, 20000, 40000 };
        // "sopir tembak" and "sopir serep" are what drivers call a stand-in without a car of his own
        static readonly string[] Titles = { "Sopir tembak", "Sopir serep", "Sopir andalan", "Sopir jempolan", "Legenda " };
        static readonly string[] Praises =
        {
            "Baru belajar pegang setir. Rit berikutnya pasti lebih baik.", "Sudah bisa jalan, tinggal rapikan caranya.", "Penumpang mulai hafal angkot ini.",
            "Satu terminal mengacungkan jempol.", "semua kenal Anda."
        };

        public Award(Shift s)
        {
            TripLog t = s.Trip;
            int riders = s.Taken + s.RivalTaken;
            float share = riders == 0 ? 0f : s.Taken / (float)riders, happy = t.arrived == 0 ? 0f : t.patience / t.arrived / 100f;
            float points = (s.OnTime ? 25f : Math.Max(0f, 15f + t.timeLeft / 20f)) + 25f * Mathx.Clamp01(share / 0.6f) + 20f * Mathx.Clamp01(happy / 0.8f)
                + Math.Max(0f, 15f - 7f * t.hits) + Math.Max(0f, 15f - 4f * t.offences);
            Points = (int)Math.Round(points);
            int rank = 0;
            while (rank + 1 < From.Length && Points >= From[rank + 1]) rank++;
            bool legend = rank == Titles.Length - 1;
            Title = Titles[rank] + (legend ? s.Map.routeId : "");
            Praise = legend ? "Dari " + s.Map.direction.Replace(" ke ", " sampai ") + ", " + Praises[rank] : Praises[rank];
            BonusRp = Bonus[rank];
            Medals = new[]
            {
                new Medal("Tepat waktu", s.OnTime, s.OnTime ? "sisa " + HudState.MinSec(t.timeLeft) : "telat " + HudState.MinSec(-t.timeLeft)),
                new Medal("Juara rebutan", s.Taken > s.RivalTaken, s.Taken + " lawan " + s.RivalTaken),
                new Medal("Bikin betah", happy >= 0.6f, (int)Math.Round(happy * 100f) + "% kesabaran"),
                new Medal("Bodi mulus", t.hits == 0, t.hits == 0 ? "tanpa senggolan" : t.hits + " kali tersenggol"),
                new Medal("Tertib di jalan", t.offences == 0, t.offences == 0 ? "tanpa teguran" : t.offences + " teguran"),
                new Medal("Angkot penuh", t.full, t.full ? s.Rules.capacity + " kursi terisi" : "belum pernah"),
                new Medal("Tembus hujan", t.soaked && s.OnTime, t.soaked ? "jalan basah" : "tidak hujan")
            };
        }
    }
}
