using System;

namespace Angkot3D
{
    /// <summary>
    /// The driver looks left and right in the driver's view. A finger that slides over the free part of the screen turns
    /// the head, and so does leaning the phone to one side when the player switched that on. The head turns back to the
    /// road by itself: soon while driving, later when the angkot stands.
    /// </summary>
    public sealed class HeadTurn
    {
        /// <summary>Degrees to either side. Past the side window, but not backwards: that is "Cek spion".</summary>
        public const float MaxYaw = 105f, MaxPitch = 18f;
        /// <summary>From here on the driver really sees what is beside the angkot.</summary>
        public const float Aside = 45f;
        const float DegreesPerDp = 0.5f, StayMoving = 0.4f, StayStanding = 2.5f;
        /// <summary>Leaning the phone less than this does nothing, so a hand may shake.</summary>
        const float FreeTilt = 7f, FullTilt = 32f, NoTilt = 999f;
        float yaw, pitch, tilt, neutral = NoTilt, sinceTouch = 99f;
        bool touching;

        /// <summary>Degrees to the right of straight ahead, and down.</summary>
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }

        /// <summary>The finger moved by this many dp. Sliding to the right looks to the right.</summary>
        public void Drag(float right, float down)
        {
            touching = true;
            yaw = Mathx.Clamp(yaw + right * DegreesPerDp, -MaxYaw, MaxYaw);
            pitch = Mathx.Clamp(pitch + down * DegreesPerDp * 0.5f, -MaxPitch, MaxPitch);
        }

        public void LetGo()
        {
            if (touching) sinceTouch = 0f;
            touching = false;
        }

        /// <summary>Gravity as the phone measures it: x to its right edge, y to its top, z out of the screen.</summary>
        public void Lean(float x, float y, float z)
        {
            if (x * x + y * y + z * z < 0.1f) return;
            float angle = (float)(Math.Atan2(x, Math.Sqrt(y * y + z * z)) * 180.0 / Math.PI);
            // nobody holds a phone exactly upright: the first reading is "straight ahead"
            if (neutral == NoTilt) neutral = Mathx.Clamp(angle, -20f, 20f);
            float off = angle - neutral, size = Mathx.Clamp((Math.Abs(off) - FreeTilt) / (FullTilt - FreeTilt), 0f, 1f);
            tilt = Math.Sign(off) * size * MaxYaw;
        }

        /// <summary>Forgets how the phone was held.</summary>
        public void StopLeaning()
        {
            tilt = 0f;
            neutral = NoTilt;
        }

        public void Reset()
        {
            StopLeaning();
            yaw = pitch = Yaw = Pitch = 0f;
            touching = false;
        }

        public void Step(float dt, bool moving)
        {
            sinceTouch += dt;
            if (!touching && sinceTouch > (moving ? StayMoving : StayStanding))
            {
                float back = (float)Math.Exp(-6f * dt);
                yaw *= back;
                pitch *= back;
            }
            float ease = 1f - (float)Math.Exp(-14f * dt);
            Yaw += (Mathx.Clamp(yaw + tilt, -MaxYaw, MaxYaw) - Yaw) * ease;
            Pitch += (pitch - Pitch) * ease;
            if (!touching && Math.Abs(Yaw) < 0.05f && Math.Abs(yaw + tilt) < 0.05f) Yaw = 0f;
        }
    }
}
