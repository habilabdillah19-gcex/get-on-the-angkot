using System;

namespace Angkot3D
{
    public enum TurnSignal { Off, Left, Right }

    /// <summary>Left and right indicator with blinking and automatic cancel after the manoeuvre.</summary>
    public sealed class TurnSignals
    {
        const float BlinkPeriod = 0.7f, TurnDone = 0.9f, ShiftDone = 1.7f, SettleTime = 0.6f;
        float startHeading, startX, startZ, settled;
        bool moved;

        public TurnSignal State { get; private set; }
        /// <summary>Seconds the current signal has been on.</summary>
        public float OnFor { get; private set; }
        public bool Lit { get { return State != TurnSignal.Off && OnFor % BlinkPeriod < BlinkPeriod * 0.55f; } }

        /// <summary>Pressing the active side again switches it off.</summary>
        public void Press(TurnSignal side, VehicleModel car)
        {
            State = State == side ? TurnSignal.Off : side;
            OnFor = 0f;
            settled = 0f;
            moved = false;
            startHeading = car.Heading;
            startX = car.X;
            startZ = car.Z;
        }

        public void Off() { State = TurnSignal.Off; OnFor = 0f; }

        /// <summary>True in the step in which the signal cancels itself.</summary>
        public bool Step(float dt, VehicleModel car)
        {
            if (State == TurnSignal.Off) return false;
            OnFor += dt;
            float side = State == TurnSignal.Right ? 1f : -1f;
            float turned = Mathx.Angle(car.Heading - startHeading) * side;
            Pt right = Pt.Right(startHeading);
            float shifted = new Pt(car.X - startX, car.Z - startZ).Dot(right) * side;
            if (turned > TurnDone || shifted > ShiftDone) moved = true;
            settled = moved && Math.Abs(car.WheelAngle) < 0.06f ? settled + dt : 0f;
            if (settled < SettleTime) return false;
            Off();
            return true;
        }
    }
}
