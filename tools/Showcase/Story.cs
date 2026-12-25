using System;
using Angkot3D;

/// <summary>
/// The moments of the film that the careful driver of the tests avoids: waiting where it is forbidden until
/// the Satpol PP officer comes, passing a slow truck over the other side of the street, and in the rain a late
/// brake. Uses the same steering and pedals as a player. Nobody is taken off the street for it.
/// </summary>
sealed class Story
{
    const float Forbidden = -115.5f, Left = -4.05f, Right = -1.4f, Other = 1.45f;
    enum Step { None, Ngetem, Waiting, Lane, Look, Pass, Back, Home, Tailgate, Done }
    readonly Shift s;
    readonly bool rain, late;
    Step step;
    float ordered, inStep;
    TrafficCar truck;

    public Story(Shift shift, bool rain, bool late)
    {
        s = shift;
        this.rain = rain;
        this.late = late;
    }

    /// <summary>False while the careful driver has the wheel.</summary>
    public bool Drive(out DriverInput input)
    {
        VehicleModel car = s.Car;
        float z = car.Z;
        input = default(DriverInput);
        if (!rain && truck == null && s.DoorOpen && z > -50f && z < -30f) SendTruck();
        // it crawls in the rush hour until the angkot is behind it
        if (truck != null) truck.WantedSpeed = truck.Z < z + 4f ? 6f : step == Step.None && truck.Z > z + 12f ? 0.8f : 3.1f;
        if (s.Phase != ShiftPhase.Driving || s.DoorOpen) return false;
        Step before = step;
        bool mine = true;
        switch (step)
        {
            case Step.None:
                if (!rain && !late && z > -134f && z < -122f) step = Step.Ngetem;
                else if (!rain && z > -35f && z < -20f) step = Step.Lane;
                else if (rain && z > -100f && car.Speed > 6f && Gap(car.X) < 11f) step = Step.Tailgate;
                else mine = false;
                break;
            case Step.Ngetem:
                input = Go(Left, Allowed(Forbidden - z));
                if (car.Stopped) step = Step.Waiting;
                break;
            case Step.Waiting:
                input = new DriverInput(0f, 0f, 1f);
                if (s.Patrol.State == PatrolState.Ordering) ordered += Shift.FixedStep;
                if (ordered > 3.4f || inStep > 14f) step = Step.None;
                break;
            case Step.Lane:
                Signal(TurnSignal.Right);
                bool open = s.Signals.OnFor > 1f && s.SideClear(TurnSignal.Right);
                input = Go(open || car.X > -3f ? Right : Left, Math.Min(car.X < -3f && Gap(Right) < 4f ? 2f : 7f, Allowed(Gap(car.X) - 3f)));
                if (car.X > -1.75f) step = Step.Look;
                break;
            case Step.Look:
                float ahead = Gap(Right);
                input = Go(Right, Math.Min(8f, Allowed(ahead - 2.6f)));
                float free = Gap(Other);
                if (ahead < 12f && inStep > 1f && (late ? free > 18f && free < 60f : free > 58f))
                {
                    Signal(TurnSignal.Right);
                    if (!s.MirrorChecked) s.CheckMirrors();
                    step = Step.Pass;
                }
                else if (z > 30f) step = Step.Home;
                break;
            case Step.Pass:
                float coming = Gap(Other);
                input = Go(Other, Math.Min(10f, Allowed(coming - 3.5f)));
                // in front of the cars that were ahead, or somebody comes: back into the first hole
                if (car.X > 0.9f && ((truck == null || truck.Z < z) && Hole(Right) || coming < 9f || z > 74f)) step = Step.Back;
                break;
            case Step.Back:
                Signal(TurnSignal.Left);
                input = Go(Hole(Right) || car.X < 0.2f ? Right : Other, Math.Min(8f, Allowed(Math.Min(car.X > 0.2f ? Gap(Other) : 99f, Gap(Right)) - 3f)));
                if (car.X < -1.1f) step = Step.Home;
                break;
            case Step.Home:
                if (inStep > 0.6f) Signal(TurnSignal.Left);
                input = Go(s.Signals.OnFor > 0.9f && s.SideClear(TurnSignal.Left) || car.X < -2.6f ? Left : Right, Math.Min(7f, Allowed(Gap(car.X) - 3f)));
                if (car.X < -3.7f) step = Step.Done;
                break;
            case Step.Tailgate:
                // looks away for a moment
                input = Go(Left, inStep < 2.6f ? 9f : 0f);
                if (s.LastImpactAgo < 1f || inStep > 5f) step = Step.Done;
                break;
            default:
                mine = false;
                break;
        }
        inStep = step == before ? inStep + Shift.FixedStep : 0f;
        if (step != before) Console.WriteLine("  -- " + step + " at z " + z.ToString("0") + ", x " + car.X.ToString("0.0") + ", ahead " + Gap(Right).ToString("0") + ", coming " + Gap(Other).ToString("0"));
        return mine;
    }

    /// <summary>A heavy truck that comes from behind while passengers board, so that there is something slow to pass.</summary>
    void SendTruck()
    {
        float from = s.Car.Z - 34f;
        foreach (TrafficCar c in s.Traffic.Cars)
            if (Math.Abs(c.X - Right) < 1.2f && Math.Abs(c.Z - from) < 7f) return;
        truck = s.Traffic.Add("north_right", CarKind.Truck, s.Traffic.Along("north_right", Right, from), 3f);
        Console.WriteLine("  -- truck");
    }

    void Signal(TurnSignal side)
    {
        if (s.Signals.State != side) s.PressSignal(side);
    }

    static float Allowed(float distance) { return distance <= 0.15f ? 0f : (float)Math.Sqrt(2f * 2.2f * distance); }

    DriverInput Go(float x, float target)
    {
        VehicleModel car = s.Car;
        float turn = Mathx.Angle((float)Math.Atan2(x - car.X, 4.5f + car.Speed * 0.55f) - car.Heading);
        bool faster = car.Speed < target - 0.3f, slower = car.Speed > target + 0.2f;
        return new DriverInput(Mathx.Clamp(turn * 2.2f, -1f, 1f), faster ? 1f : 0f, slower || target < 0.1f ? Mathx.Clamp((car.Speed - target) * 0.5f + 0.15f, 0.15f, 1f) : 0f);
    }

    /// <summary>Free metres ahead in the lane around x.</summary>
    float Gap(float x)
    {
        float best = 999f;
        foreach (TrafficCar c in s.Traffic.Cars)
            if (c.Z > s.Car.Z && Math.Abs(c.X - x) < (c.Width + VehicleModel.Width) / 2f + 0.15f) best = Math.Min(best, c.Z - s.Car.Z - (c.Length + VehicleModel.Length) / 2f);
        return best;
    }

    /// <summary>Room for the angkot in the lane beside it.</summary>
    bool Hole(float x)
    {
        foreach (TrafficCar c in s.Traffic.Cars)
            if (Math.Abs(c.X - x) < (c.Width + VehicleModel.Width) / 2f && c.Z > s.Car.Z - 5.2f && c.Z < s.Car.Z + 6.5f) return false;
        return true;
    }
}
