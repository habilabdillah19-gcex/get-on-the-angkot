using System;
using System.Collections.Generic;

namespace Angkot3D
{
    public enum CarKind { Sedan, Mpv, Suv, Angkot, Motor }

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
        public readonly float Reaction, Headway, WantedSpeed;
        public readonly bool Polite;

        public float S, Speed, Lateral, LateralTarget;
        public float X, Z, Heading;
        public bool BrakeLight;
        public CarState State;
        /// <summary>Seconds this driver still stands still after a contact.</summary>
        public float HeldFor;
        internal float SeenGap = 999f, SeenSpeed, SeenIn, BlockedFor;
        internal bool SeesPlayer;

        public TrafficCar(string id, CarKind kind, TrafficPath path, Polyline line, Rng rng)
        {
            Id = id;
            Kind = kind;
            Path = path;
            Line = line;
            float side;
            StopAt = line.Project(new Pt(path.stopX, path.stopZ), out side);
            Length = kind == CarKind.Motor ? 1.95f : kind == CarKind.Angkot ? 4.2f : kind == CarKind.Suv ? 4.6f : 4.45f;
            Width = kind == CarKind.Motor ? 0.75f : kind == CarKind.Suv ? 1.86f : 1.73f;
            Reaction = rng.Range(0.45f, 0.95f);
            Headway = rng.Range(0.8f, 1.5f);
            WantedSpeed = rng.Range(7.5f, 10.5f);
            Polite = rng.Chance(0.8f);
            if (kind == CarKind.Motor) LateralTarget = Lateral = rng.Range(-0.7f, 0.7f);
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
        const float ComfortBrake = 2.6f, HardBrake = 5.8f, Accelerate = 1.5f, MinGap = 1.8f, LaneChange = 2.6f;
        readonly RouteMap map;
        readonly Rng rng;
        readonly List<TrafficCar> cars = new List<TrafficCar>();
        readonly Dictionary<string, Polyline> lines = new Dictionary<string, Polyline>();
        readonly float[] nextSpawn;
        int nextId = 1;
        /// <summary>Tests switch this off to place cars by hand.</summary>
        public bool Spawning = true;
        public int Limit = 12;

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

        public TrafficCar Find(string id) { return cars.Find(c => c.Id == id); }
        public void Clear() { cars.Clear(); }

        public void Step(float dt, SignalController signal, VehicleModel player, TurnSignals playerSignal, Pedestrians people, float density)
        {
            if (Spawning) Spawn(dt, player, density);
            PlayerBlocks = false;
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
                foreach (TrafficCar c in cars) free &= (c.Position - at).Length > 15f;
                if (!free) continue;
                float roll = rng.Value();
                CarKind kind = roll < 0.38f ? CarKind.Motor : roll < 0.6f ? CarKind.Mpv : roll < 0.75f ? CarKind.Sedan : roll < 0.88f ? CarKind.Suv : CarKind.Angkot;
                Add(map.traffic[i].id, kind, 0.1f, 7f);
                nextSpawn[i] = rng.Range(5f, 13f);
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
            else if (car.Polite && playerSignal.State != TurnSignal.Off && playerSignal.OnFor > 0.7f)
            {
                // An indicator tells this driver where the angkot wants to go, so it opens a gap early.
                float intent = playerSignal.State == TurnSignal.Right ? LaneChange : -LaneChange;
                Look(car, player.Position, player.Heading, player.Speed, VehicleModel.Length, VehicleModel.Width, intent, ref gap, ref leaderSpeed);
                yields = gap < before;
            }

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
            float a = Accelerate * (1f - (float)Math.Pow(v / car.WantedSpeed, 4) - wanted * wanted / (seen * seen));
            a = Mathx.Clamp(a, -HardBrake, Accelerate);
            car.Speed = Math.Max(0f, v + a * dt);
            car.BrakeLight = a < -0.6f || car.Speed < 0.1f;
            car.State = car.Speed < 0.1f ? CarState.Wait : yields ? CarState.Yield : a < -1.5f ? CarState.Brake : car.SeenGap < 25f ? CarState.Follow : CarState.Cruise;

            if (car.Speed < 1f && car.SeesPlayer && signal.Main != Light.Red) PlayerBlocks = true;
            Overtake(car, dt, standing, player);
            car.S += car.Speed * dt;
            car.Locate();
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
            bool straight = car.Z < map.Signal("main").z - 25f;
            car.BlockedFor = car.Speed < 0.5f && !standing ? car.BlockedFor + dt : 0f;
            if (car.LateralTarget < 1f && straight && car.BlockedFor > 2.5f && Free(car, LaneChange, -9f, 12f, player)) car.LateralTarget = LaneChange;
            else if (car.LateralTarget > 1f && Free(car, 0f, -5f, 11f, player)) car.LateralTarget = 0f;
            if (car.Speed > 0.3f || car.LateralTarget > 1f && car.Lateral < 1f)
            {
                car.Lateral = Mathx.Toward(car.Lateral, car.LateralTarget, 1.1f * dt);
                // Creep forward around the obstacle while pulling out.
                if (car.Speed < 1.2f && Math.Abs(car.Lateral - car.LateralTarget) > 0.05f && car.Lateral > 0.9f) car.Speed = 1.2f;
            }
        }

        bool Free(TrafficCar car, float lateral, float behind, float ahead, VehicleModel player)
        {
            foreach (TrafficCar other in cars)
                if (other != car && InWay(car, other.Position, other.Width, lateral, behind, ahead)) return false;
            return !InWay(car, player.Position, VehicleModel.Width, lateral, behind, ahead);
        }

        static bool InWay(TrafficCar car, Pt p, float width, float lateral, float behind, float ahead)
        {
            float side, s = car.Line.Project(p, out side) - car.S;
            return s > behind && s < ahead && Math.Abs(side - lateral) < (width + car.Width) / 2f + 0.15f;
        }

        /// <summary>Takes the other vehicle as leader when it is ahead and in the way.</summary>
        /// <param name="intent">Metres to the right the other vehicle is about to move, 0 for none.</param>
        static void Look(TrafficCar car, Pt p, float heading, float speed, float length, float width, float intent, ref float gap, ref float leaderSpeed)
        {
            if ((p - car.Position).Length > 45f) return;
            float side, s = car.Line.Project(p, out side), along = s - car.S;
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
