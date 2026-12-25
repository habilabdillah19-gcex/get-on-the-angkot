using System;

namespace Angkot3D
{
    /// <summary>
    /// One of the twenty steps of the competition with the other angkot drivers. Every step changes the street a
    /// little: more rivals, denser traffic, less room, fewer people waiting, less patient drivers. Game figures only.
    /// </summary>
    public sealed class Level
    {
        public const int Last = 20;
        public readonly int Number;
        /// <summary>Angkots near the player that pick up passengers too.</summary>
        public readonly int Rivals;
        /// <summary>How hard they compete, 0 to 1: speed, how far they look, how soon they pass a waiting angkot.</summary>
        public readonly float Eagerness;
        /// <summary>Factors on traffic density and on the number of people at the roadside.</summary>
        public readonly float Density, People;
        /// <summary>Share of the drivers who let an indicating angkot in.</summary>
        public readonly float Courtesy;
        /// <summary>Seconds a driver waits behind a standing angkot before shouting.</summary>
        public readonly float Patience;
        /// <summary>Average metres between two cars parked half on the pavement in the narrow streets.</summary>
        public readonly float ParkedEvery;

        /// <summary>Most free seats of a rival, and seconds before it looks for passengers again.</summary>
        public readonly int Seats;
        public readonly float Rest;

        Level(int number)
        {
            Number = Math.Max(1, Math.Min(Last, number));
            float t = (Number - 1) / (float)(Last - 1);
            Rivals = 1 + (int)Math.Round(4f * t);
            Eagerness = t;
            Density = 0.75f + 0.45f * t;
            People = 1.25f - 0.4f * t;
            Courtesy = 0.9f - 0.45f * t;
            Patience = 7.5f - 4f * t;
            Seats = 2 + (int)Math.Round(3f * t);
            Rest = 25f - 15f * t;
            ParkedEvery = 380f - 300f * t;
        }

        public static Level Of(int number) { return new Level(number); }

        public string Name
        {
            get { return Number <= 5 ? "Jalan lengang" : Number <= 10 ? "Mulai berebut" : Number <= 15 ? "Jam sibuk" : Number < Last ? "Sopir kawakan" : "Raja trayek 03"; }
        }
    }
}
