using System;

namespace Angkot3D
{
    /// <summary>How the phone is held. Turned left means that its top points to the left.</summary>
    public enum Pose { Upright, TurnedLeft, TurnedRight }
    public enum PoseChoice { Auto, Upright, Sideways }

    /// <summary>
    /// Finds out from gravity whether the player holds the phone upright or sideways. Leaning it a little to look around
    /// must not turn the screen, and neither does laying it flat on a table.
    /// </summary>
    public sealed class PhonePose
    {
        /// <summary>Degrees past the present pose. Looking around by leaning needs far less, see HeadTurn.</summary>
        public const float TurnAt = 60f;
        /// <summary>Seconds the phone has to stay like that, and the rest after a turn while the screen follows.</summary>
        const float Steady = 0.35f, Rest = 1f, Flat = 0.45f;
        float since, rest;

        public Pose Now { get; private set; }
        public PoseChoice Choice = PoseChoice.Auto;

        static float Degrees(Pose p) { return p == Pose.TurnedRight ? 90f : p == Pose.TurnedLeft ? -90f : 0f; }

        /// <summary>Gravity along the picture as it is shown now: x to its right edge, y to its top. True when the pose changed.</summary>
        public bool Step(float x, float y, float dt)
        {
            Pose next = Wanted(x, y);
            rest -= dt;
            if (next == Now || rest > 0f)
            {
                since = 0f;
                return false;
            }
            since += dt;
            // a choice in the menu counts at once
            if (since < Steady && Allowed(Now)) return false;
            Now = next;
            since = 0f;
            rest = Rest;
            return true;
        }

        bool Allowed(Pose p) { return Choice == PoseChoice.Auto || Choice == PoseChoice.Upright == (p == Pose.Upright); }

        Pose Wanted(float x, float y)
        {
            bool known = x * x + y * y > Flat * Flat;
            float off = known ? (float)(Math.Atan2(x, -y) * 180.0 / Math.PI) : 0f, phone = Degrees(Now) + off;
            if (phone > 180f) phone -= 360f;
            else if (phone < -180f) phone += 360f;
            if (Choice == PoseChoice.Upright) return Pose.Upright;
            Pose side = phone < 0f ? Pose.TurnedLeft : Pose.TurnedRight;
            if (Choice == PoseChoice.Sideways)
                return Now == Pose.Upright ? Math.Abs(phone) < 20f ? Pose.TurnedLeft : side : Math.Abs(off) > 100f && Math.Abs(phone) > 45f ? side : Now;
            // upside down is not a way to play
            if (Math.Abs(off) < TurnAt || Math.Abs(phone) > 150f) return Now;
            return Math.Abs(phone) < 45f ? Pose.Upright : side;
        }
    }
}
