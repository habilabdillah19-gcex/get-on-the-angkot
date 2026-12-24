using System;
using System.Collections.Generic;

namespace Angkot3D
{
    public sealed class Pedestrian
    {
        public string Id = "";
        public float X, Z, Heading, Speed;
        public bool Walking;
        public int Look;
    }

    /// <summary>
    /// People on the zebra crossing. They start while Kapten Muslihat is red. Now and then somebody is
    /// still on the road when the light turns green, so green is never a promise that the way is clear.
    /// </summary>
    public sealed class Pedestrians
    {
        public const float Radius = 0.28f;
        readonly MapSignal crossing;
        readonly float kerb;
        readonly Rng rng;
        readonly List<Pedestrian> people = new List<Pedestrian>();
        readonly List<float> starts = new List<float>();
        int nextId = 1;
        bool planned;
        public bool Spawning = true;

        public IReadOnlyList<Pedestrian> People { get { return people; } }

        public Pedestrians(RouteMap map, Rng rng)
        {
            crossing = map.Signal("main");
            kerb = map.roadHalfWidth + 0.7f;
            this.rng = rng;
        }

        public Pedestrian Add(bool fromWest)
        {
            var p = new Pedestrian
            {
                Id = "W" + nextId++, X = fromWest ? -kerb : kerb, Z = crossing.crossingZ + rng.Range(-0.8f, 0.8f),
                Heading = (fromWest ? 0.5f : -0.5f) * (float)Math.PI, Speed = rng.Range(1.15f, 1.5f), Walking = true, Look = rng.Below(6)
            };
            people.Add(p);
            return p;
        }

        public void Clear() { people.Clear(); }
        public bool OnRoad { get { foreach (Pedestrian p in people) if (Math.Abs(p.X) < kerb - 0.4f) return true; return false; } }

        public void Step(float dt, SignalController signal, VehicleModel player)
        {
            float red = signal.MainRedFor;
            if (red < 0f) planned = false;
            else if (!planned && Spawning)
            {
                planned = true;
                starts.Clear();
                for (int i = 1 + rng.Below(4); i > 0; i--) starts.Add(rng.Range(1.5f, 6f));
                if (rng.Chance(0.3f)) starts.Add(rng.Range(12f, 14f));
            }
            for (int i = starts.Count - 1; i >= 0; i--)
                if (red >= starts[i])
                {
                    Add(rng.Chance(0.5f));
                    starts.RemoveAt(i);
                }
            if (red < 0f) starts.Clear();

            for (int i = people.Count - 1; i >= 0; i--)
            {
                Pedestrian p = people[i];
                float side = Math.Sign(Math.Sin(p.Heading));
                p.Walking = !Waits(p, side, player);
                if (p.Walking) p.X += side * p.Speed * dt;
                if (p.X * side > kerb + 1.2f) people.RemoveAt(i);
            }
        }

        /// <summary>Stops short of a car that is moving across the next step.</summary>
        static bool Waits(Pedestrian p, float side, VehicleModel player)
        {
            if (Math.Abs(player.Speed) < 0.6f) return false;
            float time = (p.Z - player.Z) / Math.Max(0.6f, player.Speed);
            if (time < -0.6f || time > 1.6f) return false;
            float ahead = (player.X - p.X) * side;
            return ahead > 0f && ahead < 2.6f;
        }

        /// <summary>Free metres until somebody on the crossing is in the way of this car.</summary>
        public float DistanceAhead(TrafficCar car)
        {
            float best = 999f;
            foreach (Pedestrian p in people)
            {
                if (Math.Abs(p.X) > kerb - 0.5f) continue;
                float side, s = car.Line.Project(new Pt(p.X, p.Z), out side) - car.S - car.Length / 2f;
                if (s > -0.5f && s < 30f && Math.Abs(side - car.Lateral) < car.Width / 2f + 1.1f) best = Math.Min(best, Math.Max(0.05f, s));
            }
            return best;
        }
    }
}
