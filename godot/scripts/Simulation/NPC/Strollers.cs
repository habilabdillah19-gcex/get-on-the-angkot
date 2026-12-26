using System;
using System.Collections.Generic;

namespace Angkot3D
{
    /// <summary>
    /// People who walk along the pavements on both sides of the whole route. They keep clear of food carts, shelters and
    /// each other, sometimes stand still for a while, and never step on the road.
    /// </summary>
    public sealed class Strollers
    {
        const float Ahead = 190f, Behind = 45f, Apart = 21f, Path = 7.05f, Kerbside = 5.85f;
        readonly RouteMap map;
        readonly Rng rng;
        readonly List<Pedestrian> people = new List<Pedestrian>();
        readonly List<Pt> around = new List<Pt>();
        int nextId = 1;
        bool filled;
        float nextLook;
        public bool Spawning = true;

        public IReadOnlyList<Pedestrian> People { get { return people; } }

        public Strollers(RouteMap map, Rng rng)
        {
            this.map = map;
            this.rng = rng;
            around.AddRange(map.stalls);
            foreach (StopZone s in map.stops) if (s.Boarding) for (float z = -s.halfZ; z <= s.halfZ; z += 3f) around.Add(new Pt(s.waitX, s.z + z));
        }

        public void Clear()
        {
            people.Clear();
            filled = false;
        }

        /// <param name="night">0 dusk to 1 night. Fewer people are out late.</param>
        public void Step(float dt, VehicleModel player, float night)
        {
            nextLook -= dt;
            if (Spawning && (!filled || nextLook <= 0f))
            {
                nextLook = 0.5f;
                for (int side = -1; side <= 1; side += 2) Populate(side, player.Z, Apart * (1f + 0.5f * night));
                filled = true;
            }
            for (int i = people.Count - 1; i >= 0; i--)
            {
                Pedestrian p = people[i];
                float away = p.Z - player.Z;
                if (away < -Behind - 5f || away > Ahead + 5f) people.RemoveAt(i);
                else Walk(p, dt);
            }
        }

        void Walk(Pedestrian p, float dt)
        {
            p.Wait -= dt;
            p.Walking = p.Wait <= 0f;
            if (!p.Walking) return;
            // a glance at the phone, a word with somebody
            if (rng.Chance(0.012f * dt)) p.Wait = rng.Range(3f, 9f);
            float way = p.Way, next = p.Z + way * p.Speed * dt;
            if (!Pavement(p.X, next + way * 0.5f))
            {
                p.Way = -way;
                return;
            }
            float side = p.X < 0f ? -1f : 1f, goal = side * (Blocked(p.X, p.Z, way) ? Kerbside : p.Keep);
            float x = Mathx.Toward(p.X, goal, 0.7f * dt);
            p.Heading = (float)Math.Atan2(x - p.X, next - p.Z);
            p.X = x;
            p.Z = next;
        }

        bool Blocked(float x, float z, float way)
        {
            foreach (Pt a in around)
            {
                float ahead = (a.z - z) * way;
                if (ahead > -1.8f && ahead < 3.2f && a.x * x > 0f) return true;
            }
            return false;
        }

        bool Pavement(float x, float z)
        {
            foreach (MapRect r in map.sidewalks) if (r.Contains(x, z)) return true;
            return false;
        }

        void Populate(int side, float z, float apart)
        {
            float from = z - Behind, to = z + Ahead;
            if (!filled)
            {
                for (float at = from + rng.Range(0f, apart); at < to; at += apart * rng.Range(0.5f, 1.5f)) Add(side, at);
                return;
            }
            // the angkot moves on: new people far ahead, and somebody who catches up from behind
            float farthest = from, nearest = to;
            foreach (Pedestrian p in people)
            {
                if (p.X * side < 0f) continue;
                farthest = Math.Max(farthest, p.Z);
                nearest = Math.Min(nearest, p.Z);
            }
            if (to - farthest > apart * 0.8f) Add(side, to);
            if (nearest - from > apart * 2f) Add(side, from);
        }

        void Add(int side, float z)
        {
            float keep = Path + rng.Range(-0.3f, 0.45f);
            if (!Pavement(side * keep, z)) return;
            foreach (Pt a in around) if (a.x * side > 0f && Math.Abs(a.z - z) < 2.5f) keep = Kerbside;
            // now and then two people walk side by side
            int together = rng.Chance(0.25f) ? 2 : 1;
            float way = rng.Chance(0.5f) ? 1f : -1f, speed = rng.Range(0.9f, 1.45f);
            for (int i = 0; i < together; i++)
                people.Add(new Pedestrian
                {
                    Id = "S" + nextId++, X = side * keep, Z = z + i * 0.75f, Keep = Math.Min(7.6f, Math.Max(Path - 0.3f, keep)), Way = way, Speed = speed,
                    Heading = way > 0f ? 0f : (float)Math.PI, Look = rng.Below(8), Walking = true
                });
        }
    }
}
