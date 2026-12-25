using System;
using System.Collections.Generic;
using System.Linq;
using Angkot3D;

/// <summary>
/// Two thumbs on the glass. They follow what the careful driver wants to do, but the car only feels what the
/// game's own TouchRouter makes of the fingers: full gas or full brake, steering by thumb travel, and no
/// steering while the left thumb is on an indicator.
/// </summary>
sealed class Thumbs
{
    const float Tap = 0.24f, PedalHold = 0.22f, ThumbSpeed = 210f, SteerTravel = 46f;
    readonly HudLayout layout;
    readonly TouchRouter router;
    readonly Thumb left = new Thumb { Id = 0 }, right = new Thumb { Id = 1 };

    sealed class Thumb
    {
        public int Id;
        public bool Down;
        public Control On;
        public float X, Y, For, Busy;
    }

    public Thumbs(float height)
    {
        layout = new HudLayout(height);
        router = new TouchRouter(layout);
    }

    public DriverInput Input { get { return router.Input; } }

    /// <summary>Fingers on the screen: x and y in dp, the control and how long it has been down.</summary>
    public object[] Touching()
    {
        return new[] { left, right }.Where(t => t.Down).Select(t => (object)new object[] { t.X, t.Y, t.On.ToString(), t.For }).ToArray();
    }

    public void Press(Control c)
    {
        bool leftSide = c == Control.SignalLeft || c == Control.SignalRight || c == Control.Map;
        Thumb t = leftSide ? left : right;
        Lift(t);
        Put(t, c, 3f, 2f);
        t.Busy = Tap;
    }

    public void Move(DriverInput wish, bool rolling, float dt)
    {
        foreach (Thumb t in new[] { left, right })
        {
            t.For += dt;
            if (t.Busy <= 0f) continue;
            t.Busy -= dt;
            if (t.Busy <= 0f) Lift(t);
        }
        if (left.Busy <= 0f)
        {
            if (!left.Down && rolling) Put(left, Control.Steer, 0f, 4f);
            else if (left.Down && !rolling) Lift(left);
            if (left.Down)
            {
                left.X = Mathx.Toward(left.X, layout[Control.Steer].CenterX + wish.Steer * SteerTravel, ThumbSpeed * dt);
                router.Touch(left.Id, TouchPhaseKind.Move, left.X, left.Y);
            }
        }
        if (right.Busy > 0f || right.Down && right.For < PedalHold) return;
        bool brake = wish.Brake > (right.Down && right.On == Control.Brake ? 0.16f : 0.24f), gas = !brake && wish.Gas > 0f;
        if (right.Down && (right.On == Control.Brake ? !brake : !gas)) Lift(right);
        if (!right.Down && (brake || gas)) Put(right, brake ? Control.Brake : Control.Gas, -2f, 4f);
    }

    void Put(Thumb t, Control c, float dx, float dy)
    {
        t.Down = true;
        t.On = c;
        t.X = layout[c].CenterX + dx;
        t.Y = layout[c].CenterY + dy;
        t.For = 0f;
        router.Touch(t.Id, TouchPhaseKind.Down, t.X, t.Y);
    }

    void Lift(Thumb t)
    {
        if (t.Down) router.Touch(t.Id, TouchPhaseKind.Up, t.X, t.Y);
        t.Down = false;
        t.Busy = 0f;
    }
}

/// <summary>The numbers of CameraRig.cs outside the game: glide between the views, lean, nod, glance and bump.</summary>
sealed class Rig
{
    public bool Rear;
    public readonly HeadTurn Head = new HeadTurn();
    float blend, roll, pitch, glance, turned, round, wide, yaw, shake;

    public void Start(Shift s) { yaw = s.Car.Heading; }
    public void Bump(float strength) { shake = Math.Max(shake, strength); }

    public void Step(Shift s, float dt)
    {
        VehicleModel m = s.Car;
        blend = Mathx.Toward(blend, Rear ? 1f : 0f, dt / 0.45f);
        float ease = 1f - (float)Math.Exp(-6f * dt);
        roll += (Mathx.Clamp(m.YawRate * m.Speed * 0.35f, -2.2f, 2.2f) - roll) * ease;
        pitch += (Mathx.Clamp(-m.LastAcceleration * 0.35f, -1.6f, 1.6f) - pitch) * ease;
        float aside = s.Patrol.State == PatrolState.Ordering ? -12f : 0f;
        glance += ((Rear ? 0f : aside) - glance) * (1f - (float)Math.Exp(-3f * dt));
        turned = LookBack.Share(s.MirrorAgo);
        round = LookBack.Yaw(s.MirrorAgo, s.MirrorSide);
        Head.Step(dt, m.Kmh > 3f);
        shake = Mathx.Toward(shake, 0f, dt * 1.8f);
        wide += ((m.X > 0f && Math.Cos(m.Heading) > 0.5 ? 1f : 0f) - wide) * (1f - (float)Math.Exp(-1.8f * dt));
        yaw += Mathx.Angle(m.Heading - yaw) * (1f - (float)Math.Exp(-4.5f * dt));
    }

    public object Log() { return new { rear = Rear, blend, roll, pitch, glance, turned, round, wide, yaw, shake, head = Head.Yaw, nod = Head.Pitch }; }
}
