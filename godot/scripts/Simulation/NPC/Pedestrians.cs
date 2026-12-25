using System;
using System.Collections.Generic;

namespace Angkot3D
{
    public sealed class Pedestrian
    {
        public string Id = "";
        public float X, Z, Heading, Speed;
        public bool Walking;
        /// <summary>On the road, or about to step on it, with a hand held out towards the traffic.</summary>
        public bool Hand;
        public int Look;
        public Crossing At;
        /// <summary>Seconds this person still waits at the kerb, at least.</summary>
        public float Wait;
        public bool Started;
        /// <summary>No vehicle stands in front of this person. Only then it helps when a driver stops for them.</summary>
        internal bool Free;
        /// <summary>Seconds this person still walks faster because somebody honked.</summary>
        public float HurryFor;
        /// <summary>Touched by the angkot: stays where they are until the driver has helped.</summary>
        public bool Held;
        /// <summary>For people on the pavement: direction along the road, and the line they keep, metres from the middle.</summary>
        public float Way = 1f, Keep;
        /// <summary>-1 walks to the left side of the road, 1 to the right.</summary>
        internal float Side { get { return Math.Sin(Heading) < 0.0 ? -1f : 1f; } }
    }

    /// <summary>
    /// People who cross the road along the whole route. At a traffic light they start while it is red for the cars.
    /// At a zebra crossing, a market or a school they wait at the kerb for a gap that is long enough to stop in,
    /// hold out a hand and walk; the cars let them pass. Green is never a promise that the way is clear.
    /// </summary>
    public sealed class Pedestrians
    {
        public const float Radius = 0.28f;
        const float Ahead = 230f, Behind = 60f, EasyBrake = 2.2f, Hidden = 120f;
        /// <summary>A car whose nose is this far over the crossing drives on, and the person waits until it is gone.</summary>
        const float Passed = 0.3f;
        /// <summary>Below this wait (ten seconds at the kerb with a hand held out) friendly drivers stop everywhere.</summary>
        const float Patient = -10f;
        readonly RouteMap map;
        readonly float kerb;
        readonly Rng rng;
        readonly List<Pedestrian> people = new List<Pedestrian>();
        readonly Dictionary<Crossing, float> next = new Dictionary<Crossing, float>();
        int nextId = 1;
        public bool Spawning = true;

        public IReadOnlyList<Pedestrian> People { get { return people; } }

        public Pedestrians(RouteMap map, Rng rng)
        {
            this.map = map;
            kerb = map.roadHalfWidth + 0.7f;
            this.rng = rng;
        }

        public Pedestrian Find(string id) { return people.Find(p => p.Id == id); }

        /// <summary>Somebody at the kerb of a crossing.</summary>
        public Pedestrian Add(Crossing at, bool fromLeft)
        {
            var p = new Pedestrian
            {
                Id = "W" + nextId++, X = fromLeft ? -kerb : kerb, Z = at.z + rng.Range(-0.7f, 0.7f) * Math.Max(1f, at.half - 0.6f), At = at,
                Heading = (fromLeft ? 0.5f : -0.5f) * (float)Math.PI, Speed = rng.Range(1.15f, 1.5f), Look = rng.Below(8), Wait = rng.Range(0.6f, 2.5f)
            };
            people.Add(p);
            return p;
        }

        public void Clear()
        {
            people.Clear();
            next.Clear();
        }

        bool OnRoad(Pedestrian p) { return Math.Abs(p.X) < kerb - 0.4f; }

        /// <summary>Metres from z to the nearest crossing ahead with somebody on the road, 999 when all are free.</summary>
        public float OccupiedAhead(float z)
        {
            float best = 999f;
            foreach (Pedestrian p in people) if (OnRoad(p) && p.Z > z) best = Math.Min(best, p.Z - z);
            return best;
        }

        public void Step(float dt, SignalController lights, VehicleModel player, IReadOnlyList<TrafficCar> cars)
        {
            if (Spawning) Spawn(dt, player);
            for (int i = people.Count - 1; i >= 0; i--)
            {
                Pedestrian p = people[i];
                if (!p.Held && p.Z < player.Z - Behind || p.Z > player.Z + Ahead + 20f)
                {
                    people.RemoveAt(i);
                    continue;
                }
                if (p.Held)
                {
                    p.Walking = p.Hand = false;
                    continue;
                }
                if (!p.Started)
                {
                    p.Wait -= dt;
                    p.Walking = false;
                    p.Hand = p.At.signal.Length == 0 && p.Wait < 0.4f;
                    p.Free = Free(p, cars);
                    if (p.Wait > 0f || !MayStart(p, lights, player, cars)) continue;
                    p.Started = true;
                }
                p.HurryFor -= dt;
                TrafficCar inWay = Blocker(p, cars);
                p.Walking = !Waits(p, player) && inWay == null;
                if (inWay != null && inWay.StandFor > 3f) WalkRound(p, inWay, dt);
                else if (p.Walking) p.X += p.Side * p.Speed * (p.HurryFor > 0f ? 1.35f : 1f) * dt;
                p.Hand = p.At.signal.Length == 0 && OnRoad(p);
                if (p.X * p.Side <= kerb + 0.4f) continue;
                // walks on along the pavement and is gone when out of the way of everybody
                p.X = p.Side * (kerb + 0.4f);
                people.RemoveAt(i);
                Left.Add(p);
            }
            for (int i = Left.Count - 1; i >= 0; i--)
            {
                Pedestrian p = Left[i];
                p.Hand = false;
                p.Walking = true;
                p.Heading = p.Look % 2 == 0 ? 0f : (float)Math.PI;
                p.Z += (p.Look % 2 == 0 ? 1f : -1f) * p.Speed * dt;
                if (p.Z < player.Z - 30f || p.Z > player.Z + Ahead || Math.Abs(p.Z - p.At.z) > Hidden) Left.RemoveAt(i);
            }
        }

        /// <summary>The horn: whoever is on the road walks faster, whoever still stands at the kerb waits. Returns how many noticed.</summary>
        public int Honk(VehicleModel player)
        {
            int n = 0;
            foreach (Pedestrian p in people)
            {
                float ahead = p.Z - player.Z;
                if (ahead < 0f || ahead > 32f || p.At.signal.Length > 0) continue;
                n++;
                if (p.Started) p.HurryFor = 2.5f;
                else p.Wait = Math.Max(0f, p.Wait) + 2.5f;
            }
            return n;
        }

        /// <summary>People who have crossed and walk away along the pavement. Nobody can touch them.</summary>
        public readonly List<Pedestrian> Left = new List<Pedestrian>();

        void Spawn(float dt, VehicleModel player)
        {
            foreach (Crossing c in map.crossings)
            {
                float ahead = c.z - player.Z;
                if (ahead < -20f || ahead > Ahead) continue;
                float wait;
                // the first group already stands there when the crossing comes into view
                if (!next.TryGetValue(c, out wait)) wait = 0f;
                wait -= dt * c.rate;
                if (wait <= 0f && ahead > 25f)
                {
                    bool fromLeft = rng.Chance(0.5f);
                    for (int i = 1 + rng.Below(3); i > 0; i--) Add(c, rng.Chance(0.8f) ? fromLeft : !fromLeft);
                    wait = rng.Range(7f, 15f);
                }
                next[c] = Math.Max(0f, wait);
            }
        }

        /// <summary>With a light: while it is red for the cars. Without: when every driver can still stop without trouble.</summary>
        bool MayStart(Pedestrian p, SignalController lights, VehicleModel player, IReadOnlyList<TrafficCar> cars)
        {
            if (p.At.signal.Length > 0)
            {
                float red = lights.RedFor(map.Signal(p.At.signal));
                return red > 1.2f && red < 7f;
            }
            if (!CanStop(p.Z - player.Z - VehicleModel.Length / 2f, player.Speed * (float)Math.Cos(player.Heading), EasyBrake) || Near(p.Z, player.Z, VehicleModel.Length)) return false;
            // whoever has waited long accepts a smaller gap, but never one that needs an emergency stop
            float brake = Math.Min(3.6f, EasyBrake - Math.Min(0f, p.Wait) * 0.12f);
            foreach (TrafficCar c in cars)
            {
                if (Math.Abs(c.X) > kerb || Math.Abs(c.Z - p.Z) > 45f) continue;
                // in a dense crawl nobody gets a gap over the full width: the first lanes are enough, the slow ones further on see the person coming
                if (p.Wait < Patient && c.Speed < 7f && Math.Abs(c.X - p.X) > 5.2f) continue;
                if (Near(p.Z, c.Z, 2f * HalfAlong(c)) || !CanStop((p.Z - c.Z) * c.Path.way - c.Length / 2f, c.Speed, brake)) return false;
            }
            return true;
        }

        static bool Free(Pedestrian p, IReadOnlyList<TrafficCar> cars)
        {
            foreach (TrafficCar c in cars) if (Math.Abs(c.X - p.X) < 5.2f && Near(p.Z, c.Z, 2f * HalfAlong(c))) return false;
            return true;
        }

        static bool Near(float z, float carZ, float length) { return Math.Abs(z - carZ) < length / 2f + 0.9f; }
        static bool CanStop(float gap, float speed, float brake) { return gap < 0f || speed < 0.2f || gap > 3f + speed * 1.1f + speed * speed / (2f * brake); }

        /// <summary>Half the size of a vehicle along the road, also when it stands across it.</summary>
        static float HalfAlong(TrafficCar c) { return ((float)Math.Abs(Math.Cos(c.Heading)) * c.Length + (float)Math.Abs(Math.Sin(c.Heading)) * c.Width) / 2f; }
        static float HalfAcross(TrafficCar c) { return ((float)Math.Abs(Math.Sin(c.Heading)) * c.Length + (float)Math.Abs(Math.Cos(c.Heading)) * c.Width) / 2f; }

        /// <summary>The vehicle on the crossing in front of the next step, or null: nobody walks into its side.</summary>
        static TrafficCar Blocker(Pedestrian p, IReadOnlyList<TrafficCar> cars)
        {
            foreach (TrafficCar c in cars)
            {
                float ahead = (c.X - p.X) * p.Side, half = HalfAcross(c);
                if (ahead < Math.Min(0f, c.Width / 2f - half) || ahead > half + 0.8f) continue;
                float past = (c.Z - p.Z) * c.Path.way + HalfAlong(c);
                if (past > Passed && past < 2f * HalfAlong(c) + 0.3f) return c;
            }
            return null;
        }

        /// <summary>A vehicle that has stood on the crossing for a while: people go round its nearer end.</summary>
        static void WalkRound(Pedestrian p, TrafficCar c, float dt)
        {
            float past = (c.Z - p.Z) * c.Path.way + HalfAlong(c), behind = 2f * HalfAlong(c) + 0.3f - past;
            p.Z += (past - Passed <= behind ? 1f : -1f) * c.Path.way * p.Speed * 0.8f * dt;
            p.Walking = true;
        }

        /// <summary>Stops short of a car that is moving across the next step.</summary>
        static bool Waits(Pedestrian p, VehicleModel player)
        {
            if (Math.Abs(player.Speed) < 0.6f) return false;
            float time = (p.Z - player.Z) / Math.Max(0.6f, player.Speed);
            if (time < -0.6f || time > 1.6f) return false;
            float ahead = (player.X - p.X) * p.Side;
            return ahead > 0f && ahead < 2.6f;
        }

        /// <summary>Free metres until somebody on the road is in the way of this car, or about to be.</summary>
        public float DistanceAhead(TrafficCar car)
        {
            float best = 999f;
            foreach (Pedestrian p in people)
            {
                if (Math.Abs(p.Z - car.Z) > 45f) continue;
                // a friendly driver stops for a hand held out at a zebra crossing, when there is room to do so
                bool asks = !p.Started && p.Hand && (p.At.half < 2f || p.Wait < Patient && p.Free) && car.Polite;
                if (Math.Abs(p.X) > kerb - 0.5f && !asks) continue;
                float side, s = car.Line.ProjectNear(new Pt(p.X, p.Z), car.S, 50f, out side) - car.S - car.Length / 2f;
                if (s < -Passed || s > 34f) continue;
                if (asks)
                {
                    if (s > 1.5f && s > 2f + car.Speed * car.Speed / 3.6f) best = Math.Min(best, s - 1f);
                    continue;
                }
                // which way the person walks, seen from this car: right is positive
                float walks = p.Side * car.Path.way, off = side - car.Lateral, room = car.Width / 2f + 1.1f;
                // still on the way to this lane: the driver lets the person pass before reaching the crossing
                bool coming = off * walks < 0f && Math.Abs(off) < room + 2.4f;
                if (Math.Abs(off) < room || coming) best = Math.Min(best, Math.Max(0.05f, s - 1f));
            }
            return best;
        }
    }
}
