using System;

namespace Angkot3D
{
    /// <summary>What the driver is holding right now. Steer is -1 left to 1 right.</summary>
    public struct DriverInput
    {
        public float Steer, Gas, Brake;
        public DriverInput(float steer, float gas, float brake) { Steer = steer; Gas = gas; Brake = brake; }

        public DriverInput Clean()
        {
            return new DriverInput(Safe(Steer, -1f), Safe(Gas, 0f), Safe(Brake, 0f));
        }
        static float Safe(float v, float min) { return Mathx.Finite(v) ? Mathx.Clamp(v, min, 1f) : 0f; }
    }

    /// <summary>
    /// Kinematic single track model of the angkot. The game gives it the measured pose each physics step and
    /// drives the Rigidbody with the resulting speed, the headless tests integrate the pose themselves.
    /// </summary>
    public sealed class VehicleModel
    {
        public const float Length = 4.2f, Width = 1.72f, WheelBase = 2.45f, WheelRadius = 0.29f;
        const float MaxSteerAngle = 0.6f, SteerRate = 2.2f, LateralGrip = 3.4f, Acceleration = 2.3f, BrakePower = 6.5f, RollingDrag = 0.7f, ReverseSpeed = 1.8f;

        public float X, Z, Heading;
        /// <summary>Metres per second along the vehicle, negative in reverse.</summary>
        public float Speed;
        /// <summary>Front wheel angle in radians, positive to the right.</summary>
        public float WheelAngle { get; private set; }
        public float YawRate { get; private set; }
        /// <summary>Last acceleration, for body movement and passenger comfort.</summary>
        public float LastAcceleration { get; private set; }
        public bool Reverse { get; private set; }
        public bool Braking { get; private set; }

        public bool Stopped { get { return Math.Abs(Speed) < 0.05f; } }
        public float Kmh { get { return Math.Abs(Speed) * 3.6f; } }
        public Pt Position { get { return new Pt(X, Z); } }
        public Box Box { get { return new Box(Position, Heading, Length, Width); } }

        public bool SelectReverse(bool on)
        {
            if (!Stopped) return false;
            Reverse = on;
            return true;
        }

        /// <param name="grip">1 dry, lower in rain.</param>
        /// <param name="handling">Brake and steering quality after damage, 0 to 1.</param>
        public void Drive(float dt, DriverInput input, float maxSpeed, float grip, float handling)
        {
            input = input.Clean();
            float before = Speed;
            // Steering is limited so the tyres can still hold the turn at this speed.
            float hold = (float)Math.Atan(LateralGrip * grip * WheelBase / Math.Max(1f, Speed * Speed));
            WheelAngle = Mathx.Toward(WheelAngle, input.Steer * Math.Min(MaxSteerAngle, hold), SteerRate * (0.5f + 0.5f * handling) * dt);

            float top = Reverse ? ReverseSpeed : maxSpeed;
            float along = Reverse ? -Speed : Speed;
            Braking = input.Brake > 0.05f;
            if (along >= 0f)
            {
                float push = input.Gas * Acceleration * Mathx.Clamp01(1f - along / top) * (1f + 0.6f * Mathx.Clamp01(1f - along / 5f));
                float hold2 = input.Brake * BrakePower * grip * (0.55f + 0.45f * handling) + (input.Gas < 0.05f ? RollingDrag : 0f);
                along = Math.Max(0f, along + (push - hold2) * dt);
            }
            else along = Math.Min(0f, along + BrakePower * dt);     // still rolling against the gear, for example after a hit
            Speed = Reverse ? -along : along;
            LastAcceleration = dt > 0f ? (Speed - before) / dt : 0f;
            YawRate = Speed * (float)Math.Tan(WheelAngle) / WheelBase;
        }

        public void Integrate(float dt)
        {
            Heading = Mathx.Angle(Heading + YawRate * dt);
            Pt f = Pt.Forward(Heading);
            X += f.x * Speed * dt;
            Z += f.z * Speed * dt;
        }

        public void Halt()
        {
            Speed = 0f;
            YawRate = 0f;
        }

        public void Place(float x, float z, float heading)
        {
            X = x;
            Z = z;
            Heading = heading;
            WheelAngle = 0f;
            Reverse = false;
            Halt();
        }
    }
}
