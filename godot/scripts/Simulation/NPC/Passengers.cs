using System;
using System.Collections.Generic;

namespace Angkot3D
{
    public enum PassengerState { Waiting, Hailing, Approaching, Boarding, Seated, ReadyToAlight, Alighting, Completed, Abandoned,
        /// <summary>On the way into the angkot of another driver.</summary>
        Taken }

    /// <summary>What a face shows.</summary>
    public enum Feeling { Happy, Calm, Scared, Angry }
    /// <summary>Why a passenger says something.</summary>
    public enum Cause { Speed, Brake, Swerve, Oncoming, Horn, Slow, Ran, Missed,
        /// <summary>The angkot stands and stands.</summary>
        Fed }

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
        /// <summary>Gives up the ride before the place where it should have ended.</summary>
        public bool gaveUp;
        /// <summary>Where somebody wants to get off between two stops, 0 for whoever rides to a stop.</summary>
        public float dropZ;
        /// <summary>Has called "Kiri, Bang!", and has seen the place go by.</summary>
        public bool calledOut, missed;
        /// <summary>The other angkot this person walks to.</summary>
        public string rival = "";
        /// <summary>Comes along the pavement to an angkot that stands by.</summary>
        public bool coming;
        public PassengerState state;

        public bool Inside { get { return state == PassengerState.Seated || state == PassengerState.ReadyToAlight; } }
        public Feeling Feeling
        {
            get { return fear > 40f ? Feeling.Scared : patience < 30f ? Feeling.Angry : patience > 65f && fear < 12f ? Feeling.Happy : Feeling.Calm; }
        }
        /// <summary>Some people are frightened more easily than others.</summary>
        public float Nerves { get { return 0.8f + look * 0.1f; } }
        public bool HasSeat { get { return seatIndex >= 0; } }
        public bool Roadside { get { return originStopId == StopZone.Anywhere; } }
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
        const float HailDistance = 38f, HornDistance = 85f, GoneDistance = 6f, Active = 320f, Passed = 170f, Reach = 13f, NearHome = 35f;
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
        /// <summary>How many people are on the street at this level of the competition.</summary>
        public float People = 1f;
        /// <summary>Share of the people who wait or want to get off between the stops.</summary>
        const float BetweenStops = 0.3f;
        float nextRoadside;
        /// <summary>Whether the kerb is free of parked cars there.</summary>
        public Predicate<float> KerbFree = z => true;

        public event Action<Passenger> Boarded = delegate { }, LeftAngry = delegate { };
        /// <summary>Raised once per passenger who has reached the pavement at the destination.</summary>
        public event Action<Passenger> Arrived = delegate { };
        public event Action<Passenger> Refused = delegate { };
        /// <summary>Somebody wants to get off here, between two stops.</summary>
        public event Action<Passenger> CallsOut = delegate { }, Missed = delegate { };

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
        /// <summary>People at the kerb between the stops who can walk to the door from where the angkot stands.</summary>
        public int InReach(VehicleModel car) { return Count(p => p.AtStop && Near(p, car)); }
        static bool Near(Passenger p, VehicleModel car) { return Math.Abs(p.z - car.Z) < Reach; }
        /// <summary>Somebody on board who has called out and still waits to get off, or null.</summary>
        public Passenger Caller { get { return all.Find(p => p.Inside && p.calledOut && !p.missed); } }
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
            nextRoadside = 0f;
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

        /// <summary>Somebody waves at the kerb between two stops.</summary>
        public Passenger AddRoadside(float z, string destination)
        {
            Passenger p = Create(StopZone.Anywhere, destination);
            p.x = -map.roadHalfWidth - 0.45f;
            p.z = z;
            p.heading = (float)Math.PI / 2f;
            p.patience = rng.Range(75f, 100f);
            return p;
        }

        /// <summary>Whether people can stand at the kerb here: a pavement, no stop, junction or crossing near.</summary>
        bool Kerb(float z)
        {
            if (z > map.endZ - 120f) return false;
            foreach (StopZone s in map.stops) if (Math.Abs(s.z - z) < 45f + s.halfZ) return false;
            foreach (MapSignal s in map.signals) if (z > s.z - 30f && z < s.farZ + 30f) return false;
            foreach (Crossing c in map.crossings) if (Math.Abs(c.z - z) < 20f) return false;
            foreach (MapRect r in map.sidewalks) if (r.Contains(-map.roadHalfWidth - 0.45f, z)) return true;
            return false;
        }

        const float Comes = 24f;

        /// <summary>An angkot with an open door and free seats draws people from the houses and side streets. Returns how many set out now.</summary>
        public int Draw(float dt, Demand demand, VehicleModel car, bool stop)
        {
            if (!Spawning || !rng.Chance((stop ? 0.02f : 0.026f) * demand.Level(false) * Appeal * People * dt)) return 0;
            float x = -map.roadHalfWidth - 1.1f, away = rng.Range(14f, Comes) * (rng.Chance(0.5f) ? 1f : -1f);
            for (int i = 0; i < 2; i++, away = -away)
            {
                float z = car.Z + away;
                if (!Array.Exists(map.sidewalks, r => r.Contains(x, z))) continue;
                Passenger p = AddRoadside(z, NextStops(car.Z));
                p.x = x;
                p.coming = true;
                return 1;
            }
            return 0;
        }

        /// <summary>How many are on their way to the open door.</summary>
        public int Walking { get { return Count(p => p.state == PassengerState.Approaching); } }

        string NextStops(float z)
        {
            int i = Array.FindIndex(order, id => map.Stop(id).z > z + 150f);
            return i < 0 ? order[order.Length - 1] : order[Math.Min(order.Length - 1, i + rng.Below(LongestRide))];
        }

        void Roadside(Demand demand, VehicleModel car)
        {
            float edge = car.Z + Active;
            if (nextRoadside < car.Z) nextRoadside = car.Z + 60f;
            while (nextRoadside < edge)
            {
                if (Kerb(nextRoadside) && KerbFree(nextRoadside))
                    for (int i = rng.Chance(0.3f) ? 2 : 1; i > 0; i--) AddRoadside(nextRoadside - i * 0.9f, NextStops(nextRoadside));
                nextRoadside += rng.Range(130f, 330f) / Math.Max(0.2f, Appeal * People * demand.Outside * (0.6f + 0.4f * demand.Level(false) / demand.Outside));
            }
        }

        /// <summary>Some people live between two stops. They call out shortly before.</summary>
        void ChooseWhere(Passenger p)
        {
            if (!Spawning || !rng.Chance(BetweenStops)) return;
            int i = Array.IndexOf(order, p.destinationStopId);
            if (i < 1 || i == order.Length - 1) return;
            float to = map.Stop(p.destinationStopId).z, from = Math.Max(p.z, map.Stop(order[i - 1]).z), z = from + (to - from) * rng.Range(0.35f, 0.75f);
            if (Kerb(z) && z > p.z + 150f) p.dropZ = z;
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

        public static Pt DoorOf(Pt at, float heading, float width) { return at + Pt.Forward(heading) * 0.35f - Pt.Right(heading) * (width / 2f + 0.55f); }

        /// <summary>Back to waiting, after the angkot this person walked to has left.</summary>
        internal static void WaitOn(Passenger p)
        {
            p.state = PassengerState.Waiting;
            p.rival = "";
            p.step = 0f;
        }

        internal void TakenAway(Passenger p) { all.Remove(p); }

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
                bool station = Array.IndexOf(map.busy, stop) >= 0;
                // people already stand at a stop when it comes into view
                if (seen.Add(stop)) for (int i = rng.Below(demand.Outside < 1f ? 2 : 4); i > 0; i--) AddWaiting(stop, RandomDestination(stop));
                if (WaitingAt(stop) < QueueLimit && rng.Chance(demand.ArrivalRate(station) * Appeal * People * dt)) AddWaiting(stop, RandomDestination(stop));
            }
            if (Spawning) Roadside(demand, car);
            all.RemoveAll(p => p.AtStop && Origin(p) < car.Z - Passed);
            if (open == null) fullAnnounced = false;

            for (int i = all.Count - 1; i >= 0; i--)
            {
                Passenger p = all[i];
                switch (p.state)
                {
                    case PassengerState.Waiting:
                    case PassengerState.Hailing: AtStop(p, dt, demand, car, open); break;
                    case PassengerState.Approaching: Approach(p, dt, car, open); break;
                    case PassengerState.Taken: break;
                    case PassengerState.Boarding:
                        p.step += dt / ClimbTime;
                        if (p.step < 1f) break;
                        p.state = PassengerState.Seated;
                        p.step = 0f;
                        ChooseWhere(p);
                        Boarded(p);
                        break;
                    case PassengerState.Seated:
                    case PassengerState.ReadyToAlight: Ride(p, dt, car, open, mood); break;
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
            p.state = distance < (p.called > 0f ? HornDistance : HailDistance) && car.Z < Origin(p) + 6f ? PassengerState.Hailing : PassengerState.Waiting;
            if (p.patience <= 0f)
            {
                Leave(p, PassengerState.Abandoned);
                LeftAngry(p);
                return;
            }
            if (!Serves(open, p, car) || Count(q => q.state == PassengerState.Alighting || q.state == PassengerState.ReadyToAlight) > 0) return;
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
            if (!Serves(open, p, car))
            {
                p.seatIndex = -1;
                p.state = PassengerState.Waiting;
                return;
            }
            if (!WalkTo(p, DoorPoint(car), dt) || DoorBusy) return;
            p.state = PassengerState.Boarding;
            p.step = 0f;
        }

        float Origin(Passenger p) { return p.Roadside ? p.z : map.Stop(p.originStopId).z; }

        /// <summary>The door is open where this person waits: at the stop, or close enough along the kerb.</summary>
        static bool Serves(StopZone open, Passenger p, VehicleModel car)
        {
            return open != null && (open.id == p.originStopId && !p.Roadside || Near(p, car) || p.coming && Math.Abs(p.z - car.Z) < Comes + 4f || p.state == PassengerState.Approaching && Math.Abs(p.z - car.Z) < Reach + 2f);
        }

        /// <summary>Calls out in time for a stop, and complains when the angkot drives on.</summary>
        void Watch(Passenger p, VehicleModel car)
        {
            if (p.dropZ <= 0f || p.missed) return;
            if (!p.calledOut && car.Z > p.dropZ - 60f)
            {
                p.calledOut = true;
                CallsOut(p);
            }
            if (car.Z < p.dropZ + NearHome) return;
            p.missed = true;
            p.patience = Math.Max(0f, p.patience - 25f);
            Missed(p);
        }

        void Ride(Passenger p, float dt, VehicleModel car, StopZone open, float mood)
        {
            p.fear = Math.Max(0f, p.fear - FearFades * dt);
            // nobody enjoys the ride while holding on
            p.patience = Mathx.Clamp(p.patience + (p.fear > 40f ? Math.Min(mood, -0.03f * p.fear) : mood) * dt, 0f, 100f);
            if ((p.patience < 12f || p.fear > 92f) && !p.askedToLeaveEarly)
            {
                p.askedToLeaveEarly = true;
                LeftAngry(p);
            }
            Watch(p, car);
            if (open == null)
            {
                p.state = PassengerState.Seated;
                return;
            }
            bool here = open.id == p.destinationStopId || p.dropZ > 0f && (p.missed || Math.Abs(car.Z - p.dropZ) < NearHome) || open.Kind == StopKind.End;
            if (!here && !p.askedToLeaveEarly) return;
            p.state = PassengerState.ReadyToAlight;
            if (DoorBusy) return;
            p.state = PassengerState.Alighting;
            p.gaveUp = !here;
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

        internal static bool WalkTo(Passenger p, Pt goal, float dt)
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
            new[] { "Kok ditinggal, Bang? Turun dulu, minta maaf", "Bang, itu orangnya gimana?" },
            new[] { "Yah, kelewatan, Bang!", "Bang, tadi saya bilang kiri!" },
            new[] { "Bang, jalan sekarang atau saya turun!", "Udah kepanasan di sini, Bang!", "Mau sampai kapan ngetemnya?!" }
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
