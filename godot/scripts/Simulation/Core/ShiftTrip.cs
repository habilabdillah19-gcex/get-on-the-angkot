using System;
using System.Collections.Generic;

namespace Angkot3D
{
    /// <summary>The part of the shift about one trip: its countdown, waiting for passengers, rain on the way, and the award.</summary>
    public sealed partial class Shift
    {
        /// <summary>Stops where the next section of the countdown begins. The whole route in one piece would take 31 to 47 minutes.</summary>
        string[] SectionEnds { get { return Map.legs; } }
        public const int RoundOfTrips = 10, RainyTrips = 4;
        const float CallEvery = 5f, CallLasts = 9f;

        float nextHonk, calledAt = -99f;
        int scolded;
        bool wasRaining;

        public TripLog Trip { get; private set; } = new TripLog();
        public float TimeLeft { get { return Trip.timeLeft; } }
        public bool OnTime { get { return Trip.timeLeft >= 0f; } }
        public int TripSection { get { return Trip.section; } }
        public string SectionGoal { get { return Map.Stop(SectionEnds[Trip.section - 1]).label.Split(',')[0]; } }
        /// <summary>The weather the player asked for, or null when each trip has its own.</summary>
        public Weather? Sky;
        /// <summary>Points and title of the finished trip, null while driving.</summary>
        public Award Award { get; private set; }

        /// <summary>Seconds the angkot has been standing by with an open door while nobody gets in or out.</summary>
        public float NgetemFor { get { return stoppedInZone; } }
        /// <summary>How long that may last before it becomes an offence: longer at a stop than at the roadside.</summary>
        public float NgetemLimit { get { return AtStop ? Rules.ngetemStopSec : Rules.ngetemSec; } }
        /// <summary>0 patient, 1 restless, 2 angry: how the people on board take the wait.</summary>
        public int NgetemStage { get { return NgetemFor < 20f ? 0 : NgetemFor < 45f ? 1 : 2; } }
        public bool CanCallOut { get { return DoorOpen && !DoorClosing && Phase == ShiftPhase.Driving && !AtEnd && Passengers.SeatsTaken < Rules.capacity; } }
        public bool Calling { get { return time - calledAt < CallLasts; } }
        public float LastCallAgo { get { return time - calledAt; } }

        // ---------------------------------------------------------------- the plan of a trip

        /// <summary>A fresh trip: full time, and in four of ten trips rain, the whole way or here and there.</summary>
        public void PlanTrip()
        {
            var next = new TripLog { timeLeft = Rules.sectionSeconds, tripsLeft = Trip.tripsLeft, rainyLeft = Trip.rainyLeft };
            if (next.tripsLeft <= 0)
            {
                next.tripsLeft = RoundOfTrips;
                next.rainyLeft = RainyTrips;
            }
            bool wet = rng.Chance(next.rainyLeft / (float)next.tripsLeft);
            next.tripsLeft--;
            Trip = next;
            Award = null;
            if (!wet) return;
            next.rainyLeft--;
            if (rng.Chance(0.25f))
            {
                RainAllTheWay();
                return;
            }
            // one to three showers, each in its own part of the route
            int showers = 1 + rng.Below(3);
            float part = (Map.endZ - Map.startZ) / showers;
            next.rainFrom = new float[showers];
            next.rainTo = new float[showers];
            for (int i = 0; i < showers; i++)
            {
                float length = rng.Range(600f, Math.Min(1800f, part * 0.8f));
                next.rainFrom[i] = Map.startZ + part * i + rng.Range(0.1f, 1f) * (part - length);
                next.rainTo[i] = next.rainFrom[i] + length;
            }
        }

        void RainAllTheWay()
        {
            Trip.rainFrom = new[] { Map.startZ - 1000f };
            Trip.rainTo = new[] { Map.endZ + 1000f };
        }

        public void LookAtSky() { FollowRain(false); }

        /// <summary>Sets the weather for the place where the angkot is now.</summary>
        void FollowRain(bool tell)
        {
            bool now = Sky.HasValue ? Sky.Value == Weather.Rain : Trip.RainsAt(Car.Z);
            Demand.Weather = now ? Weather.Rain : Weather.Clear;
            Trip.soaked |= now && Phase == ShiftPhase.Driving;
            if (tell && now != wasRaining) Say(now ? "Hujan turun" : "Hujan reda", now ? Tone.Warn : Tone.Good, now ? "Jalan licin, calon penumpang lebih sepi" : "Calon penumpang keluar lagi");
            wasRaining = now;
        }

        // ---------------------------------------------------------------- another route

        /// <summary>The angkot can go to another route between two trips or from the road, but not away from an accident or an officer.</summary>
        public bool CanChangeRoute { get { return Phase == ShiftPhase.Driving || Phase == ShiftPhase.RitDone; } }

        /// <summary>
        /// The same driver, day, money, angkot and career on another route. A trip on the way ends there without a result,
        /// and the drive to the other terminal takes as long as the way back after a trip.
        /// </summary>
        public Shift OnRoute(RouteMap map, FuelStationTable stations, HolidayTable holidays)
        {
            if (!CanChangeRoute) throw new InvalidOperationException("No other route during " + Phase);
            bool done = Phase == ShiftPhase.RitDone, left = Car.Z > Map.startZ + 1f;
            SaveData s = Save();
            s.route = map.routeId;
            s.x = map.startX;
            s.z = map.startZ;
            s.heading = s.roadPressure = s.ngetem = 0f;
            s.doorOpen = false;
            s.passengers = new Passenger[0];
            Shift next = Load(s, Rules, map, stations, holidays);
            if (done) next.NextRit();
            else
            {
                if (left) next.Clock.Advance(Rules.returnMinutes);
                next.Begin(3 + next.rng.Below(4));
            }
            return next;
        }

        // ---------------------------------------------------------------- countdown

        void CountDown(float dt)
        {
            float before = Trip.timeLeft;
            Trip.timeLeft -= dt;
            if (before > 120f && Trip.timeLeft <= 120f) Say("Dua menit lagi ke " + SectionGoal, Tone.Warn, "Tahap " + Trip.section + " dari " + SectionEnds.Length);
            if (before >= 0f && Trip.timeLeft < 0f)
                Say("Waktu tahap " + Trip.section + " habis", Tone.Bad, Trip.section < SectionEnds.Length ? "Masih bisa dikejar di tahap berikutnya" : "Rit ini terlambat, level tidak bisa naik");
            while (Trip.section < SectionEnds.Length && Car.Z >= Map.Stop(SectionEnds[Trip.section - 1]).z)
            {
                string reached = SectionGoal;
                Trip.section++;
                Trip.timeLeft += Rules.sectionSeconds;
                Say(reached + " tercapai, +" + (int)(Rules.sectionSeconds / 60f) + " menit", Tone.Good, "Tahap " + Trip.section + ", menuju " + SectionGoal);
            }
        }

        // ---------------------------------------------------------------- standing by for passengers

        /// <summary>The driver calls the destination out of the window.</summary>
        public bool CallOut()
        {
            if (!CanCallOut || LastCallAgo < CallEvery) return false;
            calledAt = time;
            if (!AtStop) RoadPressure = Mathx.Clamp(RoadPressure + 2f, 0f, 100f);
            Say("\u201c" + Map.call + ", " + Map.call + "! Masih kosong!\u201d", Tone.Info, "Anda memanggil penumpang");
            return true;
        }

        /// <summary>Waiting brings people, and the longer it lasts the more everybody else minds.</summary>
        void StandBy(float dt)
        {
            if (!DoorOpen || AtEnd)
            {
                nextHonk = 0f;
                scolded = 0;
                return;
            }
            Trip.full |= Passengers.OnBoard >= Rules.capacity;
            float patient = AtStop ? 14f : 6f;
            if (NgetemFor > 4f && CanCallOut) Trip.waited += Passengers.Draw(dt * (Calling ? 2.6f : 1f), Demand, Car, AtStop);
            if (NgetemFor < patient) return;
            RoadPressure = Mathx.Clamp(RoadPressure + (AtStop ? 0.35f : 1.1f) * dt, 0f, 100f);
            nextHonk -= dt;
            if (nextHonk > 0f) return;
            nextHonk = Math.Max(3.5f, patient - NgetemFor * 0.12f);
            TrafficCar who = Traffic.HonkAt(Car);
            if (who == null) return;
            Trip.honks++;
            RoadPressure = Mathx.Clamp(RoadPressure + (AtStop ? 3f : 5f), 0f, 100f);
            // every third horn comes with words
            if (Trip.honks % 3 != 0 && (AtStop || NgetemFor < Rules.ngetemSec || scolded > 0))
            {
                Say("Tin! Tiiin!", Tone.Warn, "Diklakson dari belakang, sudah " + HudState.MinSec(NgetemFor));
                return;
            }
            string[] words = AtStop ? new[] { "Gantian haltenya, Bang!", "Bang, jalan dong, jangan ngetem terus!" } : new[] { "Jangan ngetem sembarangan, Bang!", "Halte di depan, Bang! Bikin macet aja!", "Woi, ngetem di pinggir jalan!" };
            Traffic.Shout(who, words[scolded++ % words.Length]);
        }

        /// <summary>Change of patience per second while the angkot stands by. Slow at first, then faster and faster.</summary>
        float WaitingMood() { return -0.16f * Demand.Congestion - 0.022f * Math.Max(0f, NgetemFor - 8f); }

        // ---------------------------------------------------------------- the award

        void GiveAward()
        {
            Award = new Award(this);
            Award.Record = Award.Points > Career.best && (Career.best > 0 || Award.Points >= 60);
            Career.best = Math.Max(Career.best, Award.Points);
            if (Award.BonusRp > 0) Post(EntryType.Bonus, Award.BonusRp, Award.Title);
        }
    }
}
