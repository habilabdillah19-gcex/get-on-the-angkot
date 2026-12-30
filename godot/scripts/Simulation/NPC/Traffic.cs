using System;
using System.Collections.Generic;

namespace Angkot3D
{
    public enum CarKind { Sedan, Mpv, Suv, Angkot, Motor, Truck }

    /// <summary>What a driver is doing, for the view and for tests.</summary>
    public enum CarState { Cruise, Follow, Yield, Brake, Wait, Stopped }

    /// <summary>What a horn changes on the road ahead.</summary>
    public enum HornEffect { None, MadeWay, Hurried, Annoyed }

    public sealed class TrafficCar
    {
        public readonly string Id;
        public readonly CarKind Kind;
        public readonly TrafficPath Path;
        public readonly Polyline Line;
        /// <summary>Stop lines on this path in metres along it, in the order of the path's halts.</summary>
        public readonly float[] StopAt;
        public readonly float Length, Width;
        /// <summary>Personality: reaction time and wanted time gap in seconds, speed, and whether the driver lets others in.</summary>
        public readonly float Reaction, Headway;
        public float WantedSpeed;
        public bool Polite;

        public float S, Speed, Lateral, LateralTarget;
        /// <summary>Place in the lane this driver returns to, metres right of the middle.</summary>
        public float Keep;
        public float X, Z, Heading;
        public bool BrakeLight;
        public CarState State;
        /// <summary>Seconds this driver still stands still after a contact.</summary>
        public float HeldFor;
        internal float SeenGap = 999f, SeenSpeed, SeenIn, BlockedFor, YieldedFor;
        internal bool SeesPlayer;
        /// <summary>A motorcycle riding between the two lanes.</summary>
        public bool Filtering;
        /// <summary>Seconds this driver still shouts at the angkot: arm out of the window, lights flashing.</summary>
        public float AngryFor;
        /// <summary>In a conversation with the driver of the angkot.</summary>
        public bool Talking;
        /// <summary>After a horn: seconds this driver hurries, slows down, or keeps aside for the angkot.</summary>
        internal float HurryFor, CarefulFor, AsideFor, AsideTo;
        internal float StuckFor, StandFor;
        internal int Number;
        /// <summary>Looks for passengers on this route, in competition with the player.</summary>
        public bool Rival;
        /// <summary>Free seats of a rival, and where it pulls in for somebody, or null.</summary>
        public int Free;
        public float? PullTo;
        internal float PassedFor, ServedFor, DwellFor;
        /// <summary>Stands half on the pavement without a driver.</summary>
        public bool Parked;

        public TrafficCar(string id, CarKind kind, TrafficPath path, Polyline line, float[] stopAt, Rng rng)
        {
            Id = id;
            Kind = kind;
            Path = path;
            Line = line;
            StopAt = stopAt;
            Length = kind == CarKind.Motor ? 1.95f : kind == CarKind.Truck ? 5.6f : kind == CarKind.Angkot ? 4.2f : kind == CarKind.Suv ? 4.6f : 4.45f;
            Width = kind == CarKind.Motor ? 0.75f : kind == CarKind.Truck ? 1.9f : kind == CarKind.Suv ? 1.86f : 1.73f;
            Reaction = rng.Range(0.45f, 0.95f);
            Headway = rng.Range(0.8f, 1.5f);
            WantedSpeed = rng.Range(5.8f, 8.6f);
            Polite = rng.Chance(0.8f);
            if (kind == CarKind.Motor) Keep = LateralTarget = Lateral = rng.Range(-0.7f, 0.7f);
            Locate();
        }

        public Pt Position { get { return new Pt(X, Z); } }
        public Pt Velocity { get { return Pt.Forward(Heading) * Speed; } }
        /// <summary>Comes out of a side street with a light of its own.</summary>
        public bool FromSide { get { return Path.halts.Length > 0 && Path.halts[0].cross; } }
        public Box Box { get { return new Box(Position, Heading, Length, Width); } }

        public void Locate()
        {
            float heading;
            Pt p = Line.Point(S, out heading) + Pt.Right(PathHeading()) * Lateral;
            X = p.x;
            Z = p.z;
            Heading = heading;
        }

        float PathHeading()
        {
            float h;
            Line.Point(S, out h);
            return h;
        }
    }

    /// <summary>
    /// Other road users. Each driver follows the car ahead with the intelligent driver model, but only
    /// updates what it sees after its reaction time. A sudden stop or cut-in can therefore end in contact,
    /// and a clear gap never does, whether or not the player indicated.
    /// </summary>
    public sealed class Traffic
    {
        const float ComfortBrake = 2.6f, HardBrake = 5.8f, Accelerate = 1.5f, MinGap = 1.8f, Between = 1.3f, FilterSpeed = 5f, Patience = 9f, ScoldEvery = 12f;
        /// <summary>Vehicles exist in this stretch round the angkot. It ends behind the far plane of the camera, so nobody comes or goes in view.</summary>
        public const float Ahead = 335f, Behind = 170f;
        const float Margin = 25f, SideRoad = 7f;
        readonly RouteMap map;
        readonly Rng rng;
        readonly List<TrafficCar> cars = new List<TrafficCar>();
        readonly Lane[] lanes;
        int nextId = 1;
        /// <summary>Tests switch this off to place cars by hand.</summary>
        public bool Spawning = true;
        /// <summary>The driver of the angkot when out on the road. Everybody stops for them.</summary>
        public Pt? OnFoot;
        public int Limit = 120;
        /// <summary>The step of the competition: rivals, courtesy, patience and parked cars.</summary>
        public Level Level = Level.Of(1);
        bool filled;
        float calm, nextLook, nextParked;

        /// <summary>A driver who had to brake or wait for the angkot shouts. Who it was and what is said.</summary>
        public event Action<TrafficCar, string> Scolded = delegate { };

        public IReadOnlyList<TrafficCar> Cars { get { return cars; } }
        /// <summary>True while somebody has to wait behind the angkot.</summary>
        public bool PlayerBlocks { get; private set; }
        /// <summary>The angkot stands with an open door.</summary>
        public bool PlayerServes;

        /// <summary>A traffic path with what is worked out from it once.</summary>
        sealed class Lane
        {
            public TrafficPath Path;
            public Polyline Line;
            public float[] StopAt;
            /// <summary>Part of the path that lies on the route itself, by z.</summary>
            public float MinZ = float.MaxValue, MaxZ = float.MinValue;
            /// <summary>Wanted free road before the next vehicle joins at the far and at the near end, in average gaps.</summary>
            public float FarGap, NearGap;
        }

        public Traffic(RouteMap map, Rng rng)
        {
            this.map = map;
            this.rng = rng;
            lanes = Array.ConvertAll(map.traffic, path =>
            {
                float side;
                var line = new Polyline(path.points);
                var lane = new Lane { Path = path, Line = line, StopAt = Array.ConvertAll(path.halts, h => line.Project(new Pt(h.x, h.z), out side)), FarGap = rng.Range(0.55f, 1.45f), NearGap = rng.Range(0.55f, 1.45f) };
                foreach (Pt p in path.points)
                {
                    if (Math.Abs(p.x) > 5f) continue;
                    lane.MinZ = Math.Min(lane.MinZ, p.z);
                    lane.MaxZ = Math.Max(lane.MaxZ, p.z);
                }
                return lane;
            });
        }

        Lane LaneOf(string pathId) { return Array.Find(lanes, l => l.Path.id == pathId); }

        public TrafficCar Add(string pathId, CarKind kind, float s, float speed)
        {
            Lane lane = LaneOf(pathId);
            var car = new TrafficCar("N" + nextId, kind, lane.Path, lane.Line, lane.StopAt, rng) { S = s, Speed = speed, Number = nextId++ };
            car.Locate();
            cars.Add(car);
            return car;
        }

        /// <summary>Metres along a path to the point of it nearest to here.</summary>
        public float Along(string pathId, float x, float z)
        {
            float side;
            return LaneOf(pathId).Line.Project(new Pt(x, z), out side);
        }

        public TrafficCar Find(string id) { return cars.Find(c => c.Id == id); }

        public void Clear()
        {
            cars.Clear();
            filled = false;
            nextParked = 0f;
        }

        public void Step(float dt, SignalController signal, VehicleModel player, TurnSignals playerSignal, Pedestrians people, float density)
        {
            if (Spawning)
            {
                nextLook -= dt;
                if (!filled || nextLook <= 0f)
                {
                    nextLook = 0.2f;
                    Park(player);
                    foreach (Lane lane in lanes) Populate(lane, player, density);
                    filled = true;
                }
            }
            PlayerBlocks = false;
            calm -= dt;
            for (int i = cars.Count - 1; i >= 0; i--)
            {
                TrafficCar car = cars[i];
                if (car.Parked)
                {
                    if (car.Z - player.Z < -Behind - Margin) cars.RemoveAt(i);
                    continue;
                }
                Drive(car, dt, signal, player, playerSignal, people);
                float away = car.Z - player.Z;
                if (car.S >= car.Line.Length - 0.5f || Spawning && (away > Ahead + Margin || away < -Behind - Margin)) cars.RemoveAt(i);
            }
        }

        /// <summary>Cars parked half on the pavement of the two-way streets. The higher the level, the less room is left.</summary>
        void Park(VehicleModel player)
        {
            if (nextParked < player.Z - Behind) nextParked = player.Z + (filled ? Ahead : 30f);
            while (nextParked < player.Z + Ahead)
            {
                float z = nextParked;
                nextParked += rng.Range(0.5f, 1.5f) * Level.ParkedEvery;
                if (map.Section(z).Kind != StreetKind.TwoWay || !Kerb(z)) continue;
                CarKind kind = rng.Chance(0.5f) ? CarKind.Mpv : CarKind.Sedan;
                TrafficCar car = Add("north_left", kind, Along("north_left", -2.45f, z), 0f);
                car.Parked = true;
                car.Lateral = -map.roadHalfWidth + 0.65f - car.X;
                car.State = CarState.Stopped;
                car.Locate();
            }
        }

        bool Kerb(float z)
        {
            // two lanes have just become one, people still sort themselves out
            if (z < map.Section(z).minZ + 70f || map.Section(z + 40f).Kind != StreetKind.TwoWay) return false;
            foreach (StopZone s in map.stops) if (Math.Abs(s.z - z) < 40f + s.halfZ) return false;
            foreach (SideStreet s in map.streets) if (s.side < 0 && Math.Abs(s.z - z) < s.width / 2f + 7f) return false;
            foreach (Crossing c in map.crossings) if (Math.Abs(c.z - z) < c.half + 8f) return false;
            foreach (MapSignal s in map.signals) if (z > s.z - 25f && z < s.farZ + 25f) return false;
            return true;
        }

        /// <summary>No parked car stands where somebody wants to wait or an angkot wants to pull in.</summary>
        public bool KerbFree(float z)
        {
            foreach (TrafficCar c in cars) if (c.Parked && c.Z > z - 9f && c.Z < z + 18f) return false;
            return true;
        }

        int RivalsNear { get { int n = 0; foreach (TrafficCar c in cars) if (c.Rival) n++; return n; } }

        /// <summary>Average metres between two vehicles that join this lane here.</summary>
        float Apart(Lane lane, float z, float density)
        {
            Section here = map.Section(z);
            int own = lane.Path.way > 0 ? here.own.Length : here.back.Length;
            // where two lanes have become one, both of their streams share it
            return Math.Max(18.5f / density, 14f) * (own == 1 ? 1.75f : own == 3 ? lane.Path.share : 1f);
        }

        /// <summary>Keeps the stretch round the angkot busy: at first all of it, later only at its two ends, out of sight.</summary>
        void Populate(Lane lane, VehicleModel player, float density)
        {
            float far = Math.Min(player.Z + Ahead, lane.MaxZ), near = Math.Max(player.Z - Behind, lane.MinZ);
            if (far <= near + 5f) return;
            bool with = lane.Path.way > 0;
            if (!filled)
            {
                for (float z = near + rng.Range(0f, 14f); z < far - 4f; z += rng.Range(0.55f, 1.45f) * Apart(lane, z, density))
                {
                    if (with && Math.Abs(z - player.Z) < 16f || Junction(z)) continue;
                    Join(lane, z, 0.6f, density);
                }
                return;
            }
            // traffic of this lane starts or ends in a side street when that lies inside the stretch
            bool startsHere = with ? near > player.Z - Behind : far < player.Z + Ahead, starts = lane.Line.Length > 0f && Math.Abs(lane.Path.points[0].x) > SideRoad;
            if (with)
            {
                if (far == player.Z + Ahead && Room(lane, far, -1, density) > lane.FarGap && Join(lane, far, 0.85f, density)) lane.FarGap = rng.Range(0.55f, 1.45f);
                if ((startsHere ? starts : true) && Entry(lane, near, startsHere, density)) lane.NearGap = rng.Range(0.55f, 1.45f);
            }
            else if ((startsHere ? starts : true) && Entry(lane, far, startsHere, density)) lane.NearGap = rng.Range(0.55f, 1.45f);
        }

        bool Entry(Lane lane, float z, bool fromStart, float density)
        {
            if (!fromStart) return Room(lane, z, 1, density) > lane.NearGap && Join(lane, z, 0.95f, density);
            if (lane.Path.halts.Length > 0 && lane.Path.halts[0].cross && Count(lane) >= 4) return false;
            float first = 999f;
            foreach (TrafficCar c in cars) if (c.Path == lane.Path && !c.Parked) first = Math.Min(first, c.S);
            return first > lane.NearGap * 18f && JoinAt(lane, 0.1f, 0.6f, density);
        }

        int Count(Lane lane)
        {
            int n = 0;
            foreach (TrafficCar c in cars) if (c.Path == lane.Path && Math.Abs(c.X) > SideRoad) n++;
            return n;
        }

        /// <summary>Free road from an end of the stretch to the nearest vehicle of this lane, in average gaps.</summary>
        /// <param name="side">1 looks along the path, -1 against it.</param>
        float Room(Lane lane, float z, int side, float density)
        {
            float best = 999f;
            foreach (TrafficCar c in cars)
                if (c.Path == lane.Path && !c.Parked) best = Math.Min(best, Math.Max(0f, (c.Z - z) * lane.Path.way * side));
            return best / Apart(lane, z, density);
        }

        bool Junction(float z)
        {
            foreach (MapSignal s in map.signals) if (z > s.z - 1f && z < s.farZ + 1f) return true;
            return false;
        }

        bool Join(Lane lane, float z, float share, float density)
        {
            float side;
            return !Junction(z) && JoinAt(lane, lane.Line.Project(new Pt(lane.Path.way > 0 ? -2f : 2f, z), out side), share, density);
        }

        /// <summary>A new road user. In a dense street people drive slower, and cars leave a gap between the lanes for motorcycles.</summary>
        bool JoinAt(Lane lane, float s, float share, float density)
        {
            float heading;
            Pt at = lane.Line.Point(s, out heading);
            if (cars.Count >= Limit) return false;
            foreach (TrafficCar c in cars)
                if (Math.Abs(c.X - at.x) < 2.2f && Math.Abs(c.Z - at.z) < 7.5f) return false;
            float roll = rng.Value();
            CarKind kind = roll < 0.42f ? CarKind.Motor : roll < 0.6f ? CarKind.Mpv : roll < 0.71f ? CarKind.Sedan : roll < 0.82f ? CarKind.Suv : roll < 0.95f ? CarKind.Angkot : CarKind.Truck;
            bool rival = lane.Path.id == "north_left" && RivalsNear < Level.Rivals && rng.Chance(0.35f);
            if (rival) kind = CarKind.Angkot;
            TrafficCar car = Add(lane.Path.id, kind, s, 0f);
            car.Polite = rng.Chance(Level.Courtesy);
            if (rival)
            {
                car.Rival = true;
                car.Free = 1 + rng.Below(Level.Seats);
                car.PassedFor = 1f;
            }
            if (kind != CarKind.Motor)
            {
                // the lane along the middle carries the through traffic and is the slower one at rush hour
                car.WantedSpeed /= Math.Max(1f, density * (GapSide(car) < 0f ? 1.15f : 0.95f));
                car.Keep = car.LateralTarget = car.Lateral = -GapSide(car) * (0.15f + (car.Width - 1.73f) / 2f + rng.Range(0f, 0.08f));
                car.Locate();
            }
            if (rival) car.WantedSpeed *= 1f + 0.3f * Level.Eagerness;
            car.Speed = car.WantedSpeed * map.Section(car.Z).flow * share;
            return true;
        }

        /// <summary>Drives on the other side of the road, towards the angkot.</summary>
        static bool Oncoming(TrafficPath path) { return path.way < 0; }

        /// <summary>Free metres until the nearest vehicle that comes towards the angkot on this side of the road.</summary>
        public float OncomingDistance(VehicleModel player)
        {
            float best = 999f;
            foreach (TrafficCar c in cars)
                if (Oncoming(c.Path) && Math.Abs(c.X - player.X) < (c.Width + VehicleModel.Width) / 2f + 0.3f && c.Z > player.Z)
                    best = Math.Min(best, c.Z - player.Z - (c.Length + VehicleModel.Length) / 2f);
            return best;
        }

        /// <summary>1 when the gap between the two lanes is on the right of this path, -1 on the left, 0 when there is none.</summary>
        static float GapSide(TrafficCar car)
        {
            switch (car.Path.id)
            {
                case "north_left": case "north_3": case "back_left": case "back_east_left": return 1f;
                case "north_right": case "north_4": case "back_right": case "back_east_right": return -1f;
                default: return 0f;
            }
        }

        void Drive(TrafficCar car, float dt, SignalController signal, VehicleModel player, TurnSignals playerSignal, Pedestrians people)
        {
            if (car.HeldFor > 0f)
            {
                car.HeldFor -= dt;
                car.Speed = 0f;
                car.BrakeLight = true;
                car.State = CarState.Stopped;
                return;
            }

            float gap = 999f, leaderSpeed = 0f;
            bool seesPlayer = false, yields = false, standing = false;
            foreach (TrafficCar other in cars)
                if (other != car && !(car.StandFor > 3f && MayGoFirst(car, other))) Look(car, other.Position, other.Heading, other.Speed, other.Length, other.Width, 0f, ref gap, ref leaderSpeed);

            if (OnFoot.HasValue) Look(car, OnFoot.Value, 0f, 0f, 0.7f, 0.7f, 0f, ref gap, ref leaderSpeed);

            float before = gap;
            Look(car, player.Position, player.Heading, player.Speed, VehicleModel.Length, VehicleModel.Width, 0f, ref gap, ref leaderSpeed);
            if (gap < before) seesPlayer = true;
            else if (car.Polite && car.YieldedFor < Patience && playerSignal.State != TurnSignal.Off && playerSignal.OnFor > 0.7f)
            {
                // An indicator tells this driver where the angkot wants to go, so it opens a gap early.
                float intent = playerSignal.State == TurnSignal.Right ? 2.6f : -2.6f;
                Look(car, player.Position, player.Heading, player.Speed, VehicleModel.Length, VehicleModel.Width, intent, ref gap, ref leaderSpeed);
                yields = gap < before;
            }

            // nobody waits for ever behind an indicator that leads nowhere
            car.YieldedFor = yields ? car.YieldedFor + dt : Math.Max(0f, car.YieldedFor - dt * 0.3f);

            // Red light, or yellow with room to stop.
            MapSignal ahead = null;
            for (int i = 0; i < car.StopAt.Length; i++)
            {
                float toLine = car.StopAt[i] - car.S - car.Length / 2f;
                if (toLine < -0.3f || toLine > 60f || toLine >= gap) continue;
                Halt halt = car.Path.halts[i];
                ahead = map.Signal(halt.signal);
                Light light = signal.Of(ahead, halt.cross);
                float stopping = car.Speed * car.Speed / (2f * ComfortBrake);
                bool hold = light == Light.Red || light == Light.Yellow && toLine > stopping || toLine < 12f && !JunctionClear(car, ahead, player);
                if (!hold) continue;
                gap = Math.Max(0.05f, toLine + MinGap - 0.6f);
                leaderSpeed = 0f;
                standing = true;
                seesPlayer = false;
            }
            bool red = ahead != null && signal.Main(ahead) == Light.Red;
            float toPerson = people.DistanceAhead(car);
            if (toPerson < gap)
            {
                gap = toPerson;
                leaderSpeed = 0f;
                standing = true;
                seesPlayer = false;
            }

            if (car.PullTo.HasValue)
            {
                float toStop = car.PullTo.Value - car.Z + MinGap;
                if (toStop > -4f && toStop < gap)
                {
                    gap = Math.Max(0.05f, toStop);
                    leaderSpeed = 0f;
                    seesPlayer = false;
                    standing = true;
                }
            }

            // The driver acts on what it last looked at, one reaction time ago.
            car.SeenIn -= dt;
            if (car.SeenIn <= 0f)
            {
                car.SeenIn = car.Reaction;
                car.SeenGap = gap;
                car.SeenSpeed = leaderSpeed;
                car.SeesPlayer = seesPlayer;
            }
            else car.SeenGap -= (car.Speed - car.SeenSpeed) * dt;

            float v = car.Speed, dv = v - car.SeenSpeed;
            float wanted = MinGap + Math.Max(0f, v * car.Headway + v * dv / (2f * (float)Math.Sqrt(Accelerate * ComfortBrake)));
            float seen = Math.Max(0.1f, car.SeenGap);
            float top = car.Filtering ? Math.Min(FilterSpeed, car.WantedSpeed) : car.WantedSpeed * map.Section(car.Z).flow;
            car.HurryFor -= dt;
            car.CarefulFor -= dt;
            if (car.HurryFor > 0f) top *= 1.3f;
            if (car.CarefulFor > 0f) top *= 0.55f;
            // nobody shouts at full speed: the driver rolls past slowly
            if (car.AngryFor > 0f && (car.Position - player.Position).Length < 11f) top = Math.Min(top, 2.4f);
            float a = Accelerate * (1f - (float)Math.Pow(v / top, 4) - wanted * wanted / (seen * seen));
            a = Mathx.Clamp(a, -HardBrake, Accelerate);
            car.Speed = Math.Max(0f, v + a * dt);
            car.StandFor = car.Speed < 0.1f ? car.StandFor + dt : Math.Max(0f, car.StandFor - dt * 1.5f);
            car.BrakeLight = a < -0.6f || car.Speed < 0.1f;
            car.State = car.Speed < 0.1f ? CarState.Wait : yields ? CarState.Yield : a < -1.5f ? CarState.Brake : car.SeenGap < 25f ? CarState.Follow : CarState.Cruise;

            if (car.Speed < 1f && car.SeesPlayer && !red && !Oncoming(car.Path)) PlayerBlocks = true;
            Scold(car, dt, a, red, player);
            if (car.Kind == CarKind.Motor) Filter(car, dt, standing, leaderSpeed, gap, player);
            else if (car.Rival && !PullsOver(car, dt, player)) Overtake(car, dt, standing, player);
            else if (!car.Rival) Overtake(car, dt, standing, player);
            car.S += car.Speed * dt;
            car.Locate();
        }

        /// <summary>
        /// Two lanes become one and both drivers stand with the other one in the way. The one who came first goes,
        /// the other still waits for it.
        /// </summary>
        static bool MayGoFirst(TrafficCar car, TrafficCar other)
        {
            if (other.Path == car.Path || other.Speed > 0.3f || car.Number > other.Number || Math.Abs(other.X - car.X) + Math.Abs(other.Z - car.Z) > 9f) return false;
            float gap = 999f, speed = 0f;
            Look(other, car.Position, car.Heading, car.Speed, car.Length, car.Width, 0f, ref gap, ref speed);
            return gap < 6f;
        }

        /// <summary>
        /// The horn of the angkot. A motorcycle in front moves aside when there is room, a slow car speeds up, and
        /// whoever stands in a queue or at a red light can do nothing and may answer. Oncoming drivers slow down.
        /// </summary>
        public HornEffect Honk(VehicleModel player, SignalController signal)
        {
            TrafficCar first = null;
            HornEffect effect = HornEffect.None;
            foreach (TrafficCar c in cars)
            {
                float ahead = c.Z - player.Z;
                if (Math.Abs(c.X) > SideRoad || ahead < 0f) continue;
                if (Oncoming(c.Path))
                {
                    if (player.X > 0f && ahead < 80f) c.CarefulFor = 4f;
                    continue;
                }
                if (ahead > 24f || c.HeldFor > 0f || Math.Abs(c.X - player.X) > (VehicleModel.Width + c.Width) / 2f + 0.25f) continue;
                if (c.Kind == CarKind.Motor && MoveAside(c, player)) effect = HornEffect.MadeWay;
                else if (first == null || c.Z < first.Z) first = c;
            }
            if (first == null || effect == HornEffect.MadeWay) return effect;
            MapSignal light = map.SignalAhead(first.Z, 40f);
            bool red = light != null && signal.Main(light) == Light.Red;
            if (!red && first.SeenGap > 14f)
            {
                first.HurryFor = 5f;
                return HornEffect.Hurried;
            }
            if (calm > 0f || !rng.Chance(0.5f)) return HornEffect.None;
            calm = ScoldEvery;
            first.AngryFor = 4f;
            Scolded(first, red ? "Masih merah, Bang!" : "Sabar, Bang! Macet semua!");
            return HornEffect.Annoyed;
        }

        bool MoveAside(TrafficCar c, VehicleModel player)
        {
            float room = (VehicleModel.Width + c.Width) / 2f + 0.4f, edge = map.roadHalfWidth - 0.6f;
            float middle = map.Section(c.Z).Kind == StreetKind.OneWay ? edge : -0.5f;
            float away = c.X < player.X ? -1f : 1f;
            for (int i = 0; i < 2; i++, away = -away)
            {
                float x = player.X + away * room, lateral = c.Lateral + x - c.X;
                if (x < -edge || x > middle || !Free(c, lateral, -4f, 7f, player)) continue;
                c.AsideFor = 6f;
                c.AsideTo = lateral;
                return true;
            }
            return false;
        }

        /// <summary>The nearest driver behind or beside a standing angkot uses the horn. Null when nobody is there.</summary>
        public TrafficCar HonkAt(VehicleModel player)
        {
            TrafficCar who = null;
            foreach (TrafficCar c in cars)
            {
                float behind = player.Z - c.Z;
                if (c.Parked || c.HeldFor > 0f || Oncoming(c.Path) || Math.Abs(c.X) > SideRoad || behind < -3f || behind > 38f) continue;
                if (who == null || behind < player.Z - who.Z) who = c;
            }
            if (who != null) who.AngryFor = Math.Max(who.AngryFor, 2f);
            return who;
        }

        /// <summary>That driver shouts, whatever the others do.</summary>
        public void Shout(TrafficCar who, string words)
        {
            calm = ScoldEvery;
            who.AngryFor = 5f;
            Scolded(who, words);
        }

        /// <summary>Somebody who shouts at the angkot within sight, or null.</summary>
        public TrafficCar AngryNear(VehicleModel player)
        {
            return cars.Find(c => c.AngryFor > 0f && c.HeldFor <= 0f && (c.Position - player.Position).Length < 40f);
        }

        public void Calm(VehicleModel player)
        {
            foreach (TrafficCar c in cars)
                if (c.HeldFor <= 0f && (c.Position - player.Position).Length < 40f) c.AngryFor = 0f;
            calm = ScoldEvery;
        }

        /// <summary>Three reasons to shout: the angkot is on the wrong side, cuts in, or stands in the lane.</summary>
        void Scold(TrafficCar car, float dt, float acceleration, bool red, VehicleModel player)
        {
            car.AngryFor = Math.Max(0f, car.AngryFor - dt);
            bool stuck = car.SeesPlayer && car.Speed < 0.5f && player.Stopped && !red;
            car.StuckFor = stuck ? car.StuckFor + dt : 0f;
            if (calm > 0f || !car.SeesPlayer) return;
            string words = null;
            if (Oncoming(car.Path))
            {
                if (Math.Cos(player.Heading) > 0.5 && car.SeenGap < 16f) words = "Woi, ini jalur saya!";
            }
            else if (car.StuckFor > Level.Patience) words = "Woi, jalan dong!";
            else if (acceleration < -4.5f && player.Speed > 1f && car.SeenGap < 9f) words = "Lihat spion dong!";
            if (words == null) return;
            calm = ScoldEvery;
            car.AngryFor = 6f;
            Scolded(car, words);
        }

        /// <summary>Green alone is not enough: vehicles from the other street must have left the junction.</summary>
        static bool JunctionClear(TrafficCar car, MapSignal at, IReadOnlyList<TrafficCar> cars, VehicleModel player)
        {
            if (!at.cross) return true;
            if (car.FromSide && at.Inside(player.X, player.Z)) return false;
            foreach (TrafficCar other in cars)
                if (other.FromSide != car.FromSide && at.Inside(other.X, other.Z)) return false;
            return true;
        }

        bool JunctionClear(TrafficCar car, MapSignal at, VehicleModel player) { return JunctionClear(car, at, cars, player); }

        /// <summary>Away from the ends of the road and from junctions with lights.</summary>
        bool OpenStreet(TrafficCar car, float room)
        {
            if (Math.Abs(car.X) > 6f || car.S < 6f || car.S > car.Line.Length - 6f) return false;
            foreach (MapSignal s in map.signals)
                if (s.cross && car.Z > (car.Path.way > 0 ? s.z - room : s.z) && car.Z < (car.Path.way > 0 ? s.farZ : s.farZ + room)) return false;
            return true;
        }

        /// <summary>A rival goes to the kerb for a passenger where the street has only one lane, and back into the queue afterwards.</summary>
        bool PullsOver(TrafficCar car, float dt, VehicleModel player)
        {
            if (map.Section(car.Z).own.Length > 1) return false;
            float kerb = -map.roadHalfWidth + 1.25f - map.Section(car.Z).own[0];
            if (car.PullTo.HasValue && car.PullTo.Value - car.Z < 22f && Free(car, kerb, -3f, 9f, player)) car.LateralTarget = kerb;
            else if (!car.PullTo.HasValue && car.LateralTarget < car.Keep - 0.05f && Free(car, car.Keep, -6f, 8f, player)) car.LateralTarget = car.Keep;
            if (car.LateralTarget >= car.Keep && car.Lateral >= car.Keep - 0.05f) return false;
            if (car.Speed > 0.3f) car.Lateral = Mathx.Toward(car.Lateral, car.LateralTarget, 1.1f * dt);
            else if (!car.PullTo.HasValue && car.LateralTarget > car.Lateral)
            {
                car.Speed = 1f;
                car.Lateral = Mathx.Toward(car.Lateral, car.LateralTarget, 1.1f * dt);
            }
            return true;
        }

        /// <summary>
        /// Where one lane is left nobody can change lanes round an angkot that stands at the kerb, but a hand's breadth to
        /// the right is enough and stays inside the lane. Only while its door is open: with the door shut it is about to pull out,
        /// and a car that squeezes past would box it in.
        /// </summary>
        bool EaseRound(TrafficCar car, float dt, VehicleModel player)
        {
            float ahead = player.Z - car.Z, reach = (VehicleModel.Length + car.Length) / 2f;
            float shift = player.X + (VehicleModel.Width + car.Width) / 2f + 0.2f - (car.X - car.Lateral);
            bool passes = PlayerServes && player.Stopped && ahead > -reach - 0.5f && ahead < 24f && shift > car.Keep && shift <= 0.6f && Math.Cos(player.Heading) > 0.98;
            if (passes) car.LateralTarget = shift;
            // whoever is beside the angkot, or too close behind it to stop, goes on past it before going back, also when the door shuts meanwhile
            else if (ahead > -reach - 0.5f && ahead < reach + 0.5f + car.Speed * (car.Reaction + 0.5f) + car.Speed * car.Speed / (2f * ComfortBrake) && car.LateralTarget > car.Keep && car.LateralTarget <= 0.6f) return true;
            else if (car.LateralTarget > car.Keep && car.LateralTarget <= 0.6f) car.LateralTarget = car.Keep;
            else return false;
            car.Lateral = Mathx.Toward(car.Lateral, car.LateralTarget, 0.5f * dt);
            return true;
        }

        /// <summary>Passes a vehicle that stands in the left lane when the lane beside it is free.</summary>
        void Overtake(TrafficCar car, float dt, bool standing, VehicleModel player)
        {
            if (car.Path.id != "north_left") return;
            Section here = map.Section(car.Z);
            if (here.own.Length == 1 && EaseRound(car, dt, player)) return;
            float change = here.own.Length > 1 ? here.own[1] - here.own[0] : 0f;
            bool straight = change > 0f && OpenStreet(car, 25f) && car.Z < here.maxZ - 45f;
            car.BlockedFor = car.Speed < 0.5f && !standing ? car.BlockedFor + dt : 0f;
            if (car.LateralTarget < 1f && straight && car.BlockedFor > (car.Rival ? 2.5f - 1.9f * Level.Eagerness : 2.5f) && Free(car, change, -9f, 12f, player)) car.LateralTarget = change;
            else if (car.LateralTarget > 1f && (change == 0f || Free(car, car.Keep, -5f, 11f, player))) car.LateralTarget = car.Keep;
            if (car.Speed > 0.3f || car.LateralTarget > 1f && car.Lateral < 1f)
            {
                car.Lateral = Mathx.Toward(car.Lateral, car.LateralTarget, 1.1f * dt);
                // Creep forward around the obstacle while pulling out.
                if (car.Speed < 1.2f && Math.Abs(car.Lateral - car.LateralTarget) > 0.05f && car.Lateral > 0.9f) car.Speed = 1.2f;
            }
        }

        /// <summary>Motorcycles leave a slow queue through the gap between the lanes and come back when the lane is open.</summary>
        void Filter(TrafficCar car, float dt, bool standing, float leaderSpeed, float gap, VehicleModel player)
        {
            // where one lane is left the only gap is along the middle line, at the kerb cars are parked
            bool narrow = car.Path.way > 0 && map.Section(car.Z).own.Length == 1, soon = car.Path.way > 0 && !narrow && map.Section(car.Z + 60f).own.Length == 1;
            float side = narrow ? 1f : soon ? 0f : GapSide(car);
            // comes from a wider street with the gap on the other side
            if (narrow && car.Filtering && car.LateralTarget < car.Keep) car.LateralTarget = car.Keep;
            bool street = side != 0f && OpenStreet(car, 0f);
            if (car.AsideFor > 0f)
            {
                car.AsideFor -= dt;
                car.LateralTarget = car.AsideTo;
                if (car.AsideFor <= 0f && Free(car, car.Keep, -7f, 7f, player)) car.LateralTarget = car.Keep;
                else if (car.AsideFor <= 0f) car.AsideFor = 0.5f;
            }
            else if (!street)
            {
                if (car.Filtering) car.LateralTarget = car.Keep;
                car.Filtering &= side != 0f && Math.Abs(car.Lateral - car.LateralTarget) > 0.05f;
            }
            else if (!car.Filtering && gap < 14f && leaderSpeed < car.WantedSpeed * 0.7f && Free(car, side * Between, -5f, 7f, player))
            {
                car.Filtering = true;
                car.LateralTarget = side * Between;
            }
            else if (car.Filtering && car.LateralTarget != car.Keep && Free(car, car.Keep, -5f, 22f, player)) car.LateralTarget = car.Keep;
            else if (car.Filtering && car.LateralTarget == car.Keep && Math.Abs(car.Lateral - car.Keep) < 0.05f) car.Filtering = false;
            float left = Math.Abs(car.Lateral - car.LateralTarget);
            if (left < 0.01f) return;
            // from a standstill the rider paddles out of the queue
            if (!standing && car.Speed < 1.1f && left > 0.15f && Free(car, car.Lateral, 0f, 1.6f, player)) car.Speed = 1.1f;
            if (car.Speed > 0.3f) car.Lateral = Mathx.Toward(car.Lateral, car.LateralTarget, 1.5f * dt);
        }

        bool Free(TrafficCar car, float lateral, float behind, float ahead, VehicleModel player)
        {
            foreach (TrafficCar other in cars)
                if (other != car && InWay(car, other.Position, other.Width, lateral, behind, ahead)) return false;
            return !InWay(car, player.Position, VehicleModel.Width, lateral, behind, ahead);
        }

        static bool InWay(TrafficCar car, Pt p, float width, float lateral, float behind, float ahead)
        {
            // never asked for more than 22 m; most cars are further away
            if (Math.Abs(p.x - car.X) + Math.Abs(p.z - car.Z) > 45f) return false;
            float side, s = car.Line.ProjectNear(p, car.S, 50f, out side) - car.S;
            return s > behind && s < ahead && Math.Abs(side - lateral) < (width + car.Width) / 2f + 0.15f;
        }

        /// <summary>Takes the other vehicle as leader when it is ahead and in the way.</summary>
        /// <param name="intent">Metres to the right the other vehicle is about to move, 0 for none.</param>
        static void Look(TrafficCar car, Pt p, float heading, float speed, float length, float width, float intent, ref float gap, ref float leaderSpeed)
        {
            float dx = p.x - car.X, dz = p.z - car.Z;
            if (dx * dx + dz * dz > 45f * 45f) return;
            float side, s = car.Line.ProjectNear(p, car.S, 50f, out side), along = s - car.S;
            if (along <= 0f) return;
            float pathHeading;
            car.Line.Point(s, out pathHeading);
            float turn = Mathx.Angle(heading - pathHeading);
            // Size of the other vehicle as seen along this path.
            float halfAcross = (Math.Abs((float)Math.Sin(turn)) * length + Math.Abs((float)Math.Cos(turn)) * width) / 2f;
            float halfAlong = (Math.Abs((float)Math.Cos(turn)) * length + Math.Abs((float)Math.Sin(turn)) * width) / 2f;
            float offset = Math.Abs(side - car.Lateral), room = halfAcross + car.Width / 2f + 0.12f;
            if (offset >= room && Math.Abs(side + intent - car.Lateral) >= room) return;
            float g = along - halfAlong - car.Length / 2f;
            if (g >= gap) return;
            gap = Math.Max(0.05f, g);
            leaderSpeed = speed * (float)Math.Cos(turn);
        }
    }
}
