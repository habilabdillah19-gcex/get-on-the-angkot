using System;
using System.Collections.Generic;

namespace Angkot3D
{
    public enum CarKind { Sedan, Mpv, Suv, Angkot, Motor, Truck }

    /// <summary>What a driver is doing, for the view and for tests.</summary>
    public enum CarState { Cruise, Follow, Yield, Brake, Wait, Stopped }

    public sealed class TrafficCar
    {
        public readonly string Id;
        public readonly CarKind Kind;
        public readonly TrafficPath Path;
        public readonly Polyline Line;
        public readonly float StopAt, Length, Width;
        /// <summary>Personality: reaction time and wanted time gap in seconds, speed, and whether the driver lets others in.</summary>
        public readonly float Reaction, Headway;
        public float WantedSpeed;
        public readonly bool Polite;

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
        internal float StuckFor;

        public TrafficCar(string id, CarKind kind, TrafficPath path, Polyline line, Rng rng)
        {
            Id = id;
            Kind = kind;
            Path = path;
            Line = line;
            float side;
            StopAt = line.Project(new Pt(path.stopX, path.stopZ), out side);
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
        const float ComfortBrake = 2.6f, HardBrake = 5.8f, Accelerate = 1.5f, MinGap = 1.8f, LaneChange = 2.6f, Between = 1.23f, FilterSpeed = 5f, Patience = 9f, ScoldEvery = 12f;
        const int SideStreet = 5;
        readonly RouteMap map;
        readonly Rng rng;
        readonly List<TrafficCar> cars = new List<TrafficCar>();
        readonly Dictionary<string, Polyline> lines = new Dictionary<string, Polyline>();
        readonly float[] nextSpawn;
        int nextId = 1;
        /// <summary>Tests switch this off to place cars by hand.</summary>
        public bool Spawning = true;
        public int Limit = 116;
        bool filled;
        float calm;

        /// <summary>A driver who had to brake or wait for the angkot shouts. Who it was and what is said.</summary>
        public event Action<TrafficCar, string> Scolded = delegate { };

        public IReadOnlyList<TrafficCar> Cars { get { return cars; } }
        /// <summary>True while somebody has to wait behind the angkot.</summary>
        public bool PlayerBlocks { get; private set; }

        public Traffic(RouteMap map, Rng rng)
        {
            this.map = map;
            this.rng = rng;
            foreach (TrafficPath path in map.traffic) lines.Add(path.id, new Polyline(path.points));
            nextSpawn = new float[map.traffic.Length];
            for (int i = 0; i < nextSpawn.Length; i++) nextSpawn[i] = rng.Range(0f, 6f);
        }

        public TrafficCar Add(string pathId, CarKind kind, float s, float speed)
        {
            TrafficPath path = Array.Find(map.traffic, p => p.id == pathId);
            var car = new TrafficCar("N" + nextId++, kind, path, lines[pathId], rng) { S = s, Speed = speed };
            car.Locate();
            cars.Add(car);
            return car;
        }

        /// <summary>Metres along a path to the point of it nearest to here.</summary>
        public float Along(string pathId, float x, float z)
        {
            float side;
            return lines[pathId].Project(new Pt(x, z), out side);
        }

        public TrafficCar Find(string id) { return cars.Find(c => c.Id == id); }
        public void Clear() { cars.Clear(); }

        public void Step(float dt, SignalController signal, VehicleModel player, TurnSignals playerSignal, Pedestrians people, float density)
        {
            if (Spawning && !filled) Fill(player, density);
            if (Spawning) Spawn(dt, player, density);
            PlayerBlocks = false;
            calm -= dt;
            for (int i = cars.Count - 1; i >= 0; i--)
            {
                TrafficCar car = cars[i];
                Drive(car, dt, signal, player, playerSignal, people);
                if (car.S >= car.Line.Length - 0.5f) cars.RemoveAt(i);
            }
        }

        void Spawn(float dt, VehicleModel player, float density)
        {
            for (int i = 0; i < map.traffic.Length; i++)
            {
                nextSpawn[i] -= dt * density;
                if (nextSpawn[i] > 0f || cars.Count >= Limit) continue;
                Pt at = map.traffic[i].points[0];
                bool free = (player.Position - at).Length > 24f;
                bool side = map.traffic[i].signal == "cross" && !Oncoming(map.traffic[i]);
                int there = 0;
                foreach (TrafficCar c in cars)
                {
                    free &= (c.Position - at).Length > 12f;
                    if (c.Path == map.traffic[i]) there++;
                }
                // Jalan Juanda may not use up the vehicles that Kapten Muslihat needs
                if (!free || side && there >= SideStreet) continue;
                Join(map.traffic[i].id, 0.1f, 7f, density);
                nextSpawn[i] = side ? rng.Range(3f, 8f) : rng.Range(1.8f, 4.6f);
            }
        }

        /// <summary>The street is already busy when the shift starts.</summary>
        void Fill(VehicleModel player, float density)
        {
            filled = true;
            float street = 0f;
            foreach (TrafficPath path in map.traffic)
                if (path.signal != "cross" || Oncoming(path)) street += lines[path.id].Length;
            // spread over the whole street, so that no lane stays empty when the limit is reached
            float apart = Math.Max(18.5f / density, street / (Limit - 5));
            foreach (TrafficPath path in map.traffic)
            {
                if (path.signal == "cross" && !Oncoming(path)) continue;
                Polyline line = lines[path.id];
                bool south = Oncoming(path);
                for (float s = rng.Range(4f, 16f); s < line.Length - 20f && cars.Count < Limit - 5; s += rng.Range(0.55f, 1.45f) * apart)
                {
                    float heading;
                    Pt at = line.Point(s, out heading);
                    if (at.z > map.Signal("main").z - 12f || !south && Math.Abs(at.z - player.Z) < 16f) continue;
                    Join(path.id, s, 4f, density);
                }
            }
        }

        /// <summary>A new road user. In a dense street people drive slower, and cars leave a gap between the lanes for motorcycles.</summary>
        void Join(string pathId, float s, float speed, float density)
        {
            float roll = rng.Value();
            CarKind kind = roll < 0.42f ? CarKind.Motor : roll < 0.6f ? CarKind.Mpv : roll < 0.71f ? CarKind.Sedan : roll < 0.82f ? CarKind.Suv : roll < 0.95f ? CarKind.Angkot : CarKind.Truck;
            TrafficCar car = Add(pathId, kind, s, speed);
            if (kind == CarKind.Motor) return;
            // the lane along the middle carries the through traffic and is the slower one at rush hour
            car.WantedSpeed /= Math.Max(1f, density * (GapSide(car) < 0f ? 1.3f : 0.95f));
            car.Keep = car.LateralTarget = car.Lateral = -GapSide(car) * (0.15f + (car.Width - 1.73f) / 2f + rng.Range(0f, 0.08f));
            car.Locate();
        }

        /// <summary>Drives on the other side of Kapten Muslihat, towards the angkot.</summary>
        static bool Oncoming(TrafficPath path) { return path.id.StartsWith("back_", StringComparison.Ordinal); }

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
                case "north_left": case "back_left": return 1f;
                case "north_right": case "back_right": return -1f;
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
                if (other != car) Look(car, other.Position, other.Heading, other.Speed, other.Length, other.Width, 0f, ref gap, ref leaderSpeed);

            float before = gap;
            Look(car, player.Position, player.Heading, player.Speed, VehicleModel.Length, VehicleModel.Width, 0f, ref gap, ref leaderSpeed);
            if (gap < before) seesPlayer = true;
            else if (car.Polite && car.YieldedFor < Patience && playerSignal.State != TurnSignal.Off && playerSignal.OnFor > 0.7f)
            {
                // An indicator tells this driver where the angkot wants to go, so it opens a gap early.
                float intent = playerSignal.State == TurnSignal.Right ? LaneChange : -LaneChange;
                Look(car, player.Position, player.Heading, player.Speed, VehicleModel.Length, VehicleModel.Width, intent, ref gap, ref leaderSpeed);
                yields = gap < before;
            }

            // nobody waits for ever behind an indicator that leads nowhere
            car.YieldedFor = yields ? car.YieldedFor + dt : Math.Max(0f, car.YieldedFor - dt * 0.3f);

            // Red light, or yellow with room to stop.
            Light light = signal.Of(car.Path.signal);
            float toLine = car.StopAt - car.S - car.Length / 2f;
            float stopping = car.Speed * car.Speed / (2f * ComfortBrake);
            bool hold = light == Light.Red || light == Light.Yellow && toLine > stopping || toLine < 12f && !JunctionClear(car, player);
            if (toLine > -0.3f && hold && toLine < gap)
            {
                gap = Math.Max(0.05f, toLine + MinGap - 0.6f);
                leaderSpeed = 0f;
                standing = true;
                seesPlayer = false;
            }
            float toPerson = people.DistanceAhead(car);
            if (toPerson < gap)
            {
                gap = toPerson;
                leaderSpeed = 0f;
                standing = true;
                seesPlayer = false;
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
            float top = car.Filtering ? Math.Min(FilterSpeed, car.WantedSpeed) : car.WantedSpeed;
            // nobody shouts at full speed: the driver rolls past slowly
            if (car.AngryFor > 0f && (car.Position - player.Position).Length < 11f) top = Math.Min(top, 2.4f);
            float a = Accelerate * (1f - (float)Math.Pow(v / top, 4) - wanted * wanted / (seen * seen));
            a = Mathx.Clamp(a, -HardBrake, Accelerate);
            car.Speed = Math.Max(0f, v + a * dt);
            car.BrakeLight = a < -0.6f || car.Speed < 0.1f;
            car.State = car.Speed < 0.1f ? CarState.Wait : yields ? CarState.Yield : a < -1.5f ? CarState.Brake : car.SeenGap < 25f ? CarState.Follow : CarState.Cruise;

            if (car.Speed < 1f && car.SeesPlayer && signal.Main != Light.Red) PlayerBlocks = true;
            Scold(car, dt, a, signal, player);
            if (car.Kind == CarKind.Motor) Filter(car, dt, standing, leaderSpeed, gap, player);
            else Overtake(car, dt, standing, player);
            car.S += car.Speed * dt;
            car.Locate();
        }

        /// <summary>Three reasons to shout: the angkot is on the wrong side, cuts in, or stands in the lane.</summary>
        void Scold(TrafficCar car, float dt, float acceleration, SignalController signal, VehicleModel player)
        {
            car.AngryFor = Math.Max(0f, car.AngryFor - dt);
            bool stuck = car.SeesPlayer && car.Speed < 0.5f && player.Stopped && signal.Main != Light.Red;
            car.StuckFor = stuck ? car.StuckFor + dt : 0f;
            if (calm > 0f || !car.SeesPlayer) return;
            string words = null;
            if (Oncoming(car.Path))
            {
                if (Math.Cos(player.Heading) > 0.5 && car.SeenGap < 16f) words = "Woi, ini jalur saya!";
            }
            else if (car.StuckFor > 6f) words = "Woi, jalan dong!";
            else if (acceleration < -4.5f && player.Speed > 1f && car.SeenGap < 9f) words = "Lihat spion dong!";
            if (words == null) return;
            calm = ScoldEvery;
            car.AngryFor = 6f;
            Scolded(car, words);
        }

        /// <summary>Green alone is not enough: vehicles from the other street must have left the junction.</summary>
        bool JunctionClear(TrafficCar car, VehicleModel player)
        {
            if (car.Path.signal == "cross" && map.junction.Contains(player.X, player.Z)) return false;
            foreach (TrafficCar other in cars)
                if (other.Path.signal != car.Path.signal && map.junction.Contains(other.X, other.Z)) return false;
            return true;
        }

        /// <summary>Passes a vehicle that stands in the left lane when the right lane is free.</summary>
        void Overtake(TrafficCar car, float dt, bool standing, VehicleModel player)
        {
            if (car.Path.id != "north_left") return;
            bool straight = car.Z < map.Signal("main").z - 25f && car.Z > map.Road("kapten_muslihat").minZ + 6f;
            car.BlockedFor = car.Speed < 0.5f && !standing ? car.BlockedFor + dt : 0f;
            if (car.LateralTarget < 1f && straight && car.BlockedFor > 2.5f && Free(car, LaneChange, -9f, 12f, player)) car.LateralTarget = LaneChange;
            else if (car.LateralTarget > 1f && Free(car, car.Keep, -5f, 11f, player)) car.LateralTarget = car.Keep;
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
            float side = GapSide(car);
            bool street = side != 0f && Math.Abs(car.X) < 6f && car.Z < map.Signal("main").z && car.Z > map.Road("kapten_muslihat").minZ + 6f;
            if (!street)
            {
                if (car.Filtering && side != 0f && car.Z > map.Signal("main").z) car.LateralTarget = car.Keep;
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
