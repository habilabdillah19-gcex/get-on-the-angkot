using System;
using System.Collections.Generic;

namespace Angkot3D
{
    /// <summary>Point on the ground in metres. X is right, Z is forward. Space.cs turns it into the axes of Godot.</summary>
    [Serializable]
    public struct Pt
    {
        public float x, z;
        public Pt(float x, float z) { this.x = x; this.z = z; }
        public static Pt operator +(Pt a, Pt b) { return new Pt(a.x + b.x, a.z + b.z); }
        public static Pt operator -(Pt a, Pt b) { return new Pt(a.x - b.x, a.z - b.z); }
        public static Pt operator *(Pt a, float k) { return new Pt(a.x * k, a.z * k); }
        public float Dot(Pt b) { return x * b.x + z * b.z; }
        public float Length { get { return (float)Math.Sqrt(x * x + z * z); } }
        /// <summary>Unit vector of a heading. 0 looks along +Z, positive turns right.</summary>
        public static Pt Forward(float heading) { return new Pt((float)Math.Sin(heading), (float)Math.Cos(heading)); }
        public static Pt Right(float heading) { return new Pt((float)Math.Cos(heading), -(float)Math.Sin(heading)); }
    }

    public static class Mathx
    {
        public static float Clamp(float v, float min, float max) { return v < min ? min : v > max ? max : v; }
        public static float Clamp01(float v) { return Clamp(v, 0f, 1f); }
        public static float Toward(float v, float target, float step)
        {
            return Math.Abs(target - v) <= step ? target : v + Math.Sign(target - v) * step;
        }
        /// <summary>Signed smallest angle, in radians.</summary>
        public static float Angle(float a)
        {
            const float full = (float)(2 * Math.PI);
            a %= full;
            if (a > Math.PI) a -= full;
            if (a < -Math.PI) a += full;
            return a;
        }
        public static bool Finite(float v) { return !float.IsNaN(v) && !float.IsInfinity(v); }
    }

    /// <summary>Path with positions by arc length.</summary>
    public sealed class Polyline
    {
        readonly Pt[] points;
        readonly float[] at;
        public float Length { get { return at[at.Length - 1]; } }

        public Polyline(IList<Pt> source)
        {
            if (source.Count < 2) throw new ArgumentException("A path needs two points");
            points = new Pt[source.Count];
            at = new float[source.Count];
            source.CopyTo(points, 0);
            for (int i = 1; i < points.Length; i++) at[i] = at[i - 1] + (points[i] - points[i - 1]).Length;
        }

        public Pt Point(float s, out float heading)
        {
            int i = Segment(s);
            Pt d = points[i + 1] - points[i];
            float length = at[i + 1] - at[i];
            heading = (float)Math.Atan2(d.x, d.z);
            return points[i] + d * ((s - at[i]) / length);
        }

        /// <summary>Arc length of the closest point. Lateral is positive to the right of the path.</summary>
        public float Project(Pt p, out float lateral) { return Project(p, 0, points.Length - 2, out lateral); }

        /// <summary>The same for a point that is known to be within reach of the place s along the line. Much cheaper on a long line.</summary>
        public float ProjectNear(Pt p, float s, float reach, out float lateral) { return Project(p, Segment(s - reach), Segment(s + reach), out lateral); }

        float Project(Pt p, int first, int last, out float lateral)
        {
            float best = float.MaxValue, result = 0f;
            lateral = 0f;
            for (int i = first; i <= last; i++)
            {
                Pt d = points[i + 1] - points[i];
                float length = at[i + 1] - at[i];
                Pt u = d * (1f / length), q = p - points[i];
                float t = Mathx.Clamp(q.Dot(u), 0f, length);
                Pt off = q - u * t;
                float distance = off.Dot(off);
                if (distance >= best) continue;
                best = distance;
                result = at[i] + t;
                float side = q.x * u.z - q.z * u.x;
                lateral = (float)Math.Sqrt(distance) * (side < 0f ? -1f : 1f);
            }
            return result;
        }

        int Segment(float s)
        {
            int i = Array.BinarySearch(at, s);
            if (i < 0) i = ~i - 1;
            return Math.Max(0, Math.Min(points.Length - 2, i));
        }
    }

    /// <summary>Oriented rectangle, used for cars, walls and people.</summary>
    public readonly struct Box
    {
        public readonly Pt Center, Forward, Right;
        public readonly float HalfLength, HalfWidth;

        public Box(Pt center, float heading, float length, float width)
        {
            Center = center;
            Forward = Pt.Forward(heading);
            Right = Pt.Right(heading);
            HalfLength = length / 2f;
            HalfWidth = width / 2f;
        }

        float Radius(Pt axis) { return HalfLength * Math.Abs(axis.Dot(Forward)) + HalfWidth * Math.Abs(axis.Dot(Right)); }

        /// <summary>Overlap test. The push moves this box out of the other one along the shortest way.</summary>
        public bool Overlaps(Box other, out Pt push)
        {
            push = default(Pt);
            float best = float.MaxValue;
            Pt d = Center - other.Center;
            foreach (Pt axis in new[] { Forward, Right, other.Forward, other.Right })
            {
                float gap = d.Dot(axis);
                float depth = Radius(axis) + other.Radius(axis) - Math.Abs(gap);
                if (depth <= 0f) return false;
                if (depth >= best) continue;
                best = depth;
                push = axis * (gap < 0f ? -depth : depth);
            }
            return true;
        }
    }
}
