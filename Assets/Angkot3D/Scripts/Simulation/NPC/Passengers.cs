using System;
using System.Collections.Generic;

namespace Angkot3D
{
    public enum PassengerState { Waiting, Hailing, Approaching, Boarding, Seated, ReadyToAlight, Alighting, Completed, Abandoned }

    /// <summary>What a face shows.</summary>
    public enum Feeling { Happy, Calm, Scared, Angry }
    /// <summary>Why a passenger says something.</summary>
    public enum Cause { Speed, Brake, Swerve, Oncoming, Horn, Slow, Ran }

    [Serializable]
    public sealed class Passenger
    {
        public string id = "", originStopId = "", destinationStopId = "";
        public int fareRp, seatIndex = -1, look;
        public float patience = 100f, waitSeconds, x, z, heading;
        /// <summary>Progress of climbing in or out, 0 to 1.</summary>
        public float step;
        /// <summary>0 at ease to 100 in panic. Fades when the ride is quiet again.</summary>
        public float fear;
        /// <summary>Seconds since the horn during which somebody at a stop looks out for the angkot.</summary>
        public float called;
        public bool paid, askedToLeaveEarly;
        public PassengerState state;

        public bool Inside { get { return state == PassengerState.Seated || state == PassengerState.ReadyToAlight; } }
        public Feeling Feeling
        {
            get { return fear > 40f ? Feeling.Scared : patience < 30f ? Feeling.Angry : patience > 65f && fear < 12f ? Feeling.Happy : Feeling.Calm; }
        }
        /// <summary>Some people are frightened more easily than others.</summary>
        public float Nerves { get { return 0.8f + look * 0.1f; } }
        public bool HasSeat { get { return seatIndex >= 0; } }
        public bool AtStop { get { return state == PassengerState.Waiting || state == PassengerState.Hailing || state == PassengerState.Approaching; } }
    }

    /// <summary>
    /// People at the stops and on board. A seat is reserved while someone walks to the door and the
    /// passenger only counts as seated once the climb is finished. Nobody is ever teleported.
    /// </summary>
    public sealed class Passengers
    {
        public const float WalkSpeed = 1.35f, ClimbTime = 1.3f;
        const int QueueLimit = 6;
        const float HailDistance = 38f, HornDistance = 85f, GoneDistance = 6f, Active = 320f, Passed = 170f;
        /// <summary>Most people ride a few stops, some to the terminal.</summary>
        const int LongestRide = 6;
        const float FearFades = 7f;

        readonly GameRules rules;
        readonly RouteMap map;
        readonly Rng rng;
        readonly List<Passenger> all = new List<Passenger>();
        /// <summary>Ids of the stops where people get on and off, in driving order. The last is the terminal.</summary>
        readonly string[] order;
        readonly HashSet<string> seen = new HashSet<string>();
        int nextId = 1;
        bool fullAnnounced;
        /// <summary>Tests switch this off so only people they place exist.</summary>
        public bool Spawning = true;
        /// <summary>How many people still choose this angkot. Falls with the reputation of the driver.</summary>
        public float Appeal = 1f;

        public event Action<Passenger> Boarded = delegate { }, LeftAngry = delegate { };
        /// <summary>Raised once per passenger who has reached the pavement at the destination.</summary>
        public event Action<Passenger> Arrived = delegate { };
        public event Action<Passenger> Refused = delegate { };

        public Passengers(GameRules rules, RouteMap map, Rng rng)
        {
            this.rules = rules;
            this.map = map;
            this.rng = rng;
            order = Array.ConvertAll(Array.FindAll(map.stops, s => s.Boarding), s => s.id);
        }

        public IReadOnlyList<Passenger> All { get { return all; } }
        public int NextId { get { return nextId; } }
        public int OnBoard { get { return Count(p => p.Inside); } }
        /// <summary>Seats in use or reserved.</summary>
        public int SeatsTaken { get { return Count(p => p.HasSeat); } }
        public bool DoorBusy { get { return Count(p => p.state == PassengerState.Boarding || p.state == PassengerState.Alighting) > 0; } }
        public int WaitingAt(string stop) { return Count(p => p.AtStop && p.originStopId == stop); }
        public int LeavingAt(string stop) { return Count(p => p.Inside && p.destinationStopId == stop); }

        /// <summary>Average of the people on board, 100 when the angkot is empty.</summary>
        public float AveragePatience
        {
            get
            {
                float sum = 0f;
                int n = 0;
                foreach (Passenger p in all) if (p.Inside) { sum += p.patience; n++; }
                return n == 0 ? 100f : sum / n;
            }
        }

        int Count(Predicate<Passenger> which)
        {
            int n = 0;
            foreach (Passenger p in all) if (which(p)) n++;
            return n;
        }

        public void Restore(IEnumerable<Passenger> saved, int next)
        {
            all.Clear();
            all.AddRange(saved);
            nextId = next;
            seen.Clear();
            foreach (Passenger p in all) if (p.AtStop) seen.Add(p.originStopId);
        }

        /// <summary>People who got on before this segment.</summary>
        public void StartOnBoard(int count)
        {
            for (int i = 0; i < Math.Min(count, rules.capacity); i++)
            {
                Passenger p = Create("START", i % 4 == 3 ? order[order.Length - 1] : order[Math.Min(i, order.Length - 1)]);
                p.state = PassengerState.Seated;
                p.seatIndex = i;
                p.patience = rng.Range(80f, 100f);
            }
        }

        public Passenger AddWaiting(string stop, string destination)
        {
            int place = WaitingAt(stop);
            Passenger p = Create(stop, destination);
            Pt at = map.Stop(stop).Waiting(place);
            p.x = at.x + rng.Range(-0.25f, 0.25f);
            p.z = at.z;
            p.heading = (float)Math.PI / 2f;
            p.patience = rng.Range(70f, 100f);
            return p;
        }

        /// <summary>Neighbours never look the same.</summary>
        const int Looks = 8;
        int lastLook;

        Passenger Create(string from, string to)
        {
            var p = new Passenger { id = "P" + nextId++, originStopId = from, destinationStopId = to, fareRp = rules.fareRp, look = lastLook = (lastLook + 1 + rng.Below(4)) % Looks };
            all.Add(p);
            return p;
        }

        string RandomDestination(string from)
        {
            int i = Array.IndexOf(order, from);
            int left = order.Length - i - 1;
            return rng.Chance(0.15f) ? order[order.Length - 1] : order[i + 1 + rng.Below(Math.Min(left, LongestRide))];
        }

        /// <summary>World position of the pavement side of the sliding door.</summary>
        public static Pt DoorPoint(VehicleModel car, float outside = 0.55f)
        {
            return car.Position + Pt.Forward(car.Heading) * 0.35f - Pt.Right(car.Heading) * (VehicleModel.Width / 2f + outside);
        }

        /// <param name="open">Stop where the door is open and people may get on and off, or null.</param>
        /// <param name="mood">Patience change per second for everyone on board.</param>
        public void Step(float dt, Demand demand, VehicleModel car, StopZone open, float mood)
        {
            foreach (string stop in order)
            {
                StopZone at = map.Stop(stop);
                if (at.Kind == StopKind.End || !Spawning) continue;
                float ahead = at.z - car.Z;
                if (ahead < 0f || ahead > Active) continue;
                bool station = stop == "TAMAN_TOPI";
                // people already stand at a stop when it comes into view
                if (seen.Add(stop)) for (int i = rng.Below(4); i > 0; i--) AddWaiting(stop, RandomDestination(stop));
                if (WaitingAt(stop) < QueueLimit && rng.Chance(demand.ArrivalRate(station) * Appeal * dt)) AddWaiting(stop, RandomDestination(stop));
            }
            all.RemoveAll(p => p.AtStop && map.Stop(p.originStopId).z < car.Z - Passed);
            if (open == null) fullAnnounced = false;

            for (int i = all.Count - 1; i >= 0; i--)
            {
                Passenger p = all[i];
                switch (p.state)
                {
                    case PassengerState.Waiting:
                    case PassengerState.Hailing: AtStop(p, dt, demand, car, open); break;
                    case PassengerState.Approaching: Approach(p, dt, car, open); break;
                    case PassengerState.Boarding:
                        p.step += dt / ClimbTime;
                        if (p.step < 1f) break;
                        p.state = PassengerState.Seated;
                        p.step = 0f;
                        Boarded(p);
                        break;
                    case PassengerState.Seated:
                    case PassengerState.ReadyToAlight: Ride(p, dt, open, mood); break;
                    case PassengerState.Alighting: Alight(p, dt, car); break;
                    default:
                        // Walks off along the pavement and is gone after a few metres.
                        p.step += dt * WalkSpeed;
                        Pt away = Pt.Forward(p.heading) * (WalkSpeed * dt);
                        p.x += away.x;
                        p.z += away.z;
                        if (p.step > GoneDistance) all.RemoveAt(i);
                        break;
                }
            }
        }

        void AtStop(Passenger p, float dt, Demand demand, VehicleModel car, StopZone open)
        {
            p.waitSeconds += dt;
            p.patience -= dt * 0.45f * demand.Congestion;
            p.called = Math.Max(0f, p.called - dt);
            float distance = (car.Position - new Pt(p.x, p.z)).Length;
            p.state = distance < (p.called > 0f ? HornDistance : HailDistance) && car.Z < map.Stop(p.originStopId).z + 6f ? PassengerState.Hailing : PassengerState.Waiting;
            if (p.patience <= 0f)
            {
                Leave(p, PassengerState.Abandoned);
                LeftAngry(p);
                return;
            }
            if (open == null || open.id != p.originStopId || Count(q => q.state == PassengerState.Alighting || q.state == PassengerState.ReadyToAlight) > 0) return;
            int seat = FreeSeat();
            if (seat < 0)
            {
                if (!fullAnnounced) Refused(p);
                fullAnnounced = true;
                return;
            }
            p.seatIndex = seat;
            p.state = PassengerState.Approaching;
        }

        void Approach(Passenger p, float dt, VehicleModel car, StopZone open)
        {
            if (open == null || open.id != p.originStopId)
            {
                p.seatIndex = -1;
                p.state = PassengerState.Waiting;
                return;
            }
            if (!WalkTo(p, DoorPoint(car), dt) || DoorBusy) return;
            p.state = PassengerState.Boarding;
            p.step = 0f;
        }

        void Ride(Passenger p, float dt, StopZone open, float mood)
        {
            p.fear = Math.Max(0f, p.fear - FearFades * dt);
            // nobody enjoys the ride while holding on
            p.patience = Mathx.Clamp(p.patience + (p.fear > 40f ? Math.Min(mood, -0.03f * p.fear) : mood) * dt, 0f, 100f);
            if ((p.patience < 12f || p.fear > 92f) && !p.askedToLeaveEarly)
            {
                p.askedToLeaveEarly = true;
                LeftAngry(p);
            }
            if (open == null)
            {
                p.state = PassengerState.Seated;
                return;
            }
            bool here = open.id == p.destinationStopId || p.askedToLeaveEarly || open.Kind == StopKind.End;
            if (!here) return;
            p.state = PassengerState.ReadyToAlight;
            if (DoorBusy) return;
            p.state = PassengerState.Alighting;
            p.step = 0f;
        }

        void Alight(Passenger p, float dt, VehicleModel car)
        {
            Pt door = DoorPoint(car);
            p.x = door.x;
            p.z = door.z;
            p.step += dt / ClimbTime;
            if (p.step < 1f) return;
            p.seatIndex = -1;
            Arrived(p);
            Leave(p, PassengerState.Completed);
            p.heading = car.Heading - (float)Math.PI / 2f;
        }

        void Leave(Passenger p, PassengerState state)
        {
            p.state = state;
            p.step = 0f;
            p.heading = (float)Math.PI;
        }

        static bool WalkTo(Passenger p, Pt goal, float dt)
        {
            Pt d = goal - new Pt(p.x, p.z);
            float length = d.Length, step = WalkSpeed * dt;
            if (length > 0.01f) p.heading = (float)Math.Atan2(d.x, d.z);
            if (length <= step)
            {
                p.x = goal.x;
                p.z = goal.z;
                return true;
            }
            p.x += d.x / length * step;
            p.z += d.z / length * step;
            return false;
        }

        int FreeSeat()
        {
            for (int seat = 0; seat < rules.capacity; seat++)
                if (Count(p => p.seatIndex == seat) == 0) return seat;
            return -1;
        }

        /// <summary>A jolt, hard brake, crash or horn spam.</summary>
        public void Upset(float amount)
        {
            foreach (Passenger p in all) if (p.Inside) p.patience = Math.Max(0f, p.patience - amount);
        }

        /// <summary>Speed, a hard brake, a swerve or a crash.</summary>
        public void Scare(float amount)
        {
            foreach (Passenger p in all) if (p.Inside) p.fear = Math.Min(100f, p.fear + amount * p.Nerves);
        }

        /// <summary>The face that most people on board make.</summary>
        public Feeling Mood
        {
            get
            {
                var n = new int[4];
                foreach (Passenger p in all) if (p.Inside) n[(int)p.Feeling]++;
                int best = OnBoard == 0 ? (int)Feeling.Calm : 0;
                for (int i = 1; i < n.Length; i++) if (n[i] >= n[best] && n[i] > 0) best = i;
                return (Feeling)best;
            }
        }

        static readonly string[][] Lines =
        {
            new[] { "Pelan-pelan, Bang!", "Bang, jangan ngebut!", "Santai aja, Bang, saya nggak buru-buru" },
            new[] { "Aduh! Ngeremnya pelan-pelan, Bang", "Hampir jatuh saya, Bang!" },
            new[] { "Bang, jangan banting setir!", "Pegangan, pegangan!" },
            new[] { "Awas depan, Bang!", "Bang, itu ada mobil!" },
            new[] { "Berisik, Bang, klaksonnya", "Sabar, Bang, macet semua" },
            new[] { "Ayo jalan, Bang, sudah lama nih", "Ngetemnya kelamaan, Bang" },
            new[] { "Kok ditinggal, Bang? Turun dulu, minta maaf", "Bang, itu orangnya gimana?" }
        };
        int said;

        /// <summary>What somebody on board says now, or null when nobody is there.</summary>
        public string Words(Cause cause)
        {
            string[] lines = Lines[(int)cause];
            return OnBoard == 0 ? null : lines[said++ % lines.Length];
        }

        /// <summary>A short horn tells people at the next stop that the angkot comes. Returns how many look up.</summary>
        public int Call(VehicleModel car)
        {
            int n = 0;
            foreach (Passenger p in all)
            {
                if (!p.AtStop || p.z < car.Z || p.z - car.Z > HornDistance) continue;
                n++;
                if (p.called <= 0f) p.patience = Math.Min(100f, p.patience + 6f);
                p.called = 8f;
            }
            return n;
        }

        /// <summary>The trip ended early. People continue with another angkot and do not pay.</summary>
        public void TransferAll()
        {
            all.RemoveAll(p => p.HasSeat);
        }
    }
}
