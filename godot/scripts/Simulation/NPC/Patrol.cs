using System;

namespace Angkot3D
{
    public enum PatrolState { Post, Coming, Ordering, Returning }

    /// <summary>
    /// The Satpol PP officer in front of Alun-alun. When an angkot waits in the forbidden stretch the officer
    /// walks to its front window and sends it away. Words only: the game knows no fines.
    /// </summary>
    public sealed class Patrol
    {
        const float Pace = 2.6f, Notice = 1.2f, Again = 7f;
        readonly StopZone zone;
        float standing, said;
        public float X { get; private set; }
        public float Z { get; private set; }
        public float Heading { get; private set; }
        public PatrolState State { get; private set; }
        public bool Walking { get; private set; }
        /// <summary>The officer has reached the angkot. True again and again while it stays.</summary>
        public event Action<bool> Ordered = delegate { };

        public Patrol(RouteMap map)
        {
            zone = Array.Find(map.stops, s => s.Kind == StopKind.Restricted);
            Reset();
        }

        float PostZ { get { return zone.z + zone.halfZ * 0.6f; } }

        public void Reset()
        {
            X = zone.waitX;
            Z = PostZ;
            Heading = 0.5f * (float)Math.PI;
            State = PatrolState.Post;
            Walking = false;
            standing = 0f;
        }

        /// <param name="waits">The angkot stands in the forbidden stretch although the way is free.</param>
        public void Step(float dt, VehicleModel player, bool waits)
        {
            standing = waits ? standing + dt : 0f;
            Walking = false;
            if (standing > Notice && State != PatrolState.Ordering) State = PatrolState.Coming;
            else if (!waits && State != PatrolState.Post && (player.Speed > 1f || !zone.Contains(player.X, player.Z))) State = PatrolState.Returning;

            if (State == PatrolState.Coming)
            {
                // on the kerb, a few steps ahead, where the driver sees the officer through the windscreen
                if (!Walk(player.X - VehicleModel.Width / 2f - 0.5f, player.Z + VehicleModel.Length / 2f + 3f, dt)) return;
                State = PatrolState.Ordering;
                said = 0f;
                Ordered(false);
            }
            else if (State == PatrolState.Ordering)
            {
                Heading = (float)Math.Atan2(player.X - X, player.Z - Z);
                said += dt;
                if (said < Again) return;
                said = 0f;
                Ordered(true);
            }
            else if (State == PatrolState.Returning && Walk(zone.waitX, PostZ, dt))
            {
                State = PatrolState.Post;
                Heading = 0.5f * (float)Math.PI;
            }
        }

        bool Walk(float x, float z, float dt)
        {
            float dx = x - X, dz = z - Z, d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d < 0.05f) return true;
            float step = Math.Min(d, Pace * dt);
            X += dx / d * step;
            Z += dz / d * step;
            Heading = (float)Math.Atan2(dx, dz);
            Walking = true;
            return false;
        }
    }
}
