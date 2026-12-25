using System;

namespace Angkot3D
{
    /// <summary>The part of the shift about the other angkot drivers, and about stopping where there is no stop.</summary>
    public sealed partial class Shift
    {
        /// <summary>Farther from the kerb than this nobody can get on or off.</summary>
        const float KerbReach = 2.4f;
        const float NearStop = 90f, NearJunction = 25f, LeftBefore = 3f;
        float lastLeft = -99f, lastLoss = -99f;

        /// <summary>The level that is being driven. A new one starts with the next trip.</summary>
        public Level Level { get; private set; }
        /// <summary>Passengers who got on this trip, here and with the other drivers.</summary>
        public int Taken { get; private set; }
        public int RivalTaken { get; private set; }
        /// <summary>Result of the finished trip: more passengers than the others, and in time.</summary>
        public bool Won { get { return Taken > RivalTaken && OnTime; } }
        public bool AtStop { get { StopZone z = Zone; return z != null && z.Boarding; } }
        /// <summary>Close enough to the left kerb for people to get on and off, away from any stop.</summary>
        public bool AtKerb
        {
            get
            {
                float left = Car.X - VehicleModel.Width / 2f + Map.roadHalfWidth;
                if (left > KerbReach || Car.X < -Map.roadHalfWidth || Math.Cos(Car.Heading) < 0.9) return false;
                foreach (MapSignal s in Map.signals) if (s.Inside(Car.X, Car.Z)) return false;
                return true;
            }
        }

        void Compete()
        {
            Level = Level.Of(Career.level);
            Traffic.Level = Rivals.Level = Level;
            Passengers.People = Level.People;
            Passengers.KerbFree = Traffic.KerbFree;
            Taken = RivalTaken = 0;
            Rivals.Took -= Lost;
            Rivals.Took += Lost;
        }

        void Lost(TrafficCar car, Passenger p)
        {
            RivalTaken++;
            float ahead = car.Z - Car.Z;
            if (ahead < -20f || ahead > 90f || time - lastLoss < 8f) return;
            lastLoss = time;
            Say("Penumpang direbut sopir lain", Tone.Warn, "Anda " + Taken + ", sopir lain " + RivalTaken);
        }

        /// <summary>The trip is over: with more passengers than the others the next level opens.</summary>
        void Judge()
        {
            if (!Won) return;
            Career.wins++;
            if (Career.level < Level.Last) Career.level++;
            else Career.champion = true;
        }

        /// <summary>The door opens where there is no stop. Allowed by the game, not by the law everywhere, and never without a risk.</summary>
        void StoppedAnywhere()
        {
            bool signalled = Signals.State == TurnSignal.Left || time - lastLeft < LeftBefore;
            if (!signalled)
            {
                RoadPressure = Mathx.Clamp(RoadPressure + 12f, 0f, 100f);
                unsafeUntil = time + 3f;
                Say("Menepi tanpa sein kiri", Tone.Warn, "Kendaraan di belakang tidak siap");
            }
            bool close = false;
            foreach (StopZone z in Map.stops) close |= z.Boarding && z.z > Car.Z && z.z - Car.Z < NearStop;
            foreach (MapSignal s in Map.signals) close |= Car.Z > s.z - NearJunction && Car.Z < s.farZ + NearJunction;
            foreach (Crossing c in Map.crossings) close |= Math.Abs(c.z - Car.Z) < NearJunction;
            Law.Watch(Violation.RoadsideStop, close);
        }
    }
}
