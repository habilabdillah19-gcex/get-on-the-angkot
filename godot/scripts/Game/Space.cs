using Godot;

namespace Angkot3D
{
    /// <summary>
    /// The rules and the map count x to the right, y up and z forward along the route, angles clockwise in degrees.
    /// Godot looks along -Z and turns the other way. All of that is translated here and nowhere else.
    /// </summary>
    public static class Space
    {
        public static Vector3 At(float x, float y, float z) { return new Vector3(x, y, -z); }
        public static Vector3 At(Pt p, float y = 0f) { return new Vector3(p.x, y, -p.z); }

        /// <summary>Turn around the up axis, clockwise seen from above.</summary>
        public static Basis Yaw(float degrees) { return new Basis(Vector3.Up, -Mathf.DegToRad(degrees)); }

        /// <summary>Nose down, turned right, rolled left: first the roll, then the nose, then the turn.</summary>
        public static Basis Turn(float down, float right, float roll = 0f)
        {
            return Yaw(right) * new Basis(Vector3.Right, -Mathf.DegToRad(down)) * new Basis(Vector3.Back, Mathf.DegToRad(roll));
        }

        /// <summary>Turn around an axis given in the space of the rules.</summary>
        public static Basis Around(float degrees, Vector3 axis) { return new Basis(new Vector3(axis.X, axis.Y, -axis.Z).Normalized(), -Mathf.DegToRad(degrees)); }

        public static Transform3D Pose(float x, float y, float z, float heading) { return new Transform3D(Yaw(Mathf.RadToDeg(heading)), At(x, y, z)); }

        /// <summary>Share of the way to a target that is covered in dt, the same at any frame rate.</summary>
        public static float Ease(float speed, float dt) { return 1f - Mathf.Exp(-speed * dt); }
        public static float Smooth(float t) { t = Mathf.Clamp(t, 0f, 1f); return t * t * (3f - 2f * t); }
    }
}
