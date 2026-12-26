using System;
using System.Linq;
using Angkot3D;
using Angkot3D.Tests;

/// <summary>
/// Plays the trip of the reel: the careful driver of the tests with two thumbs on the real controls, and on the way the
/// moments that such a driver avoids: waiting long at a stop, waiting where it is forbidden, and touching a motorcycle.
/// Nothing is put on the street or taken off it. The same steps give the same trip, with and without pictures.
/// </summary>
sealed class Director
{
    const float Kerb = -4.25f;
    readonly Shift s;
    readonly TouchRouter router;
    readonly Thumbs hands;
    readonly BotDriver bot;
    readonly string ngetemAt;
    readonly float scrapeFrom;
    float waiting, called, ordered, forbidden, aiming;
    bool ngetemDone, forbiddenDone, scraped, horned;

    public float Time { get; private set; }
    /// <summary>What the script is doing, for the log.</summary>
    public string Act { get; private set; } = "";

    /// <summary>The trip of the reel: level 5 and the weather that the trip itself drew.</summary>
    public static Shift Begin(GameRules rules, RouteMap map, FuelStationTable stations, HolidayTable days, uint seed, int level)
    {
        var first = new Shift(rules, map, stations, days, new DateTime(2026, 12, 22), seed, null);
        first.Career.level = level;
        return Shift.Load(first.Save(), rules, map, stations, days);
    }

    public Director(Shift shift, HudLayout layout, TouchRouter router, string ngetemAt = "OTISTA", float scrapeFrom = 2700f)
    {
        s = shift;
        this.router = router;
        this.ngetemAt = ngetemAt;
        this.scrapeFrom = scrapeFrom;
        hands = new Thumbs(layout, router);
        bot = new BotDriver(shift) { WantsFuel = true };
    }

    /// <summary>One step of 0.02 s: what the thumbs make of the wish. The buttons have done their work already, so taps are dropped.</summary>
    public DriverInput Step()
    {
        float dt = Shift.FixedStep;
        Time += dt;
        TurnSignal signal = s.Signals.State;
        bool door = s.DoorOpen && !s.DoorClosing, engine = s.EngineOn;
        int doorAt = Button(DriverAction.Door), engineAt = Button(DriverAction.Engine), walkAt = Button(DriverAction.Inspect);
        ShiftPhase phase = s.Phase;
        DriverInput wish;
        if (!Script(dt, out wish))
        {
            Act = "";
            wish = bot.Decide();
        }
        if (s.Signals.State != signal) hands.Press((s.Signals.State == TurnSignal.Off ? signal : s.Signals.State) == TurnSignal.Left ? Control.SignalLeft : Control.SignalRight);
        if ((s.DoorOpen && !s.DoorClosing) != door && doorAt >= 0) hands.Press(Control.Action1 + doorAt);
        else if (s.EngineOn != engine && engineAt >= 0) hands.Press(Control.Action1 + engineAt);
        else if (s.Phase == ShiftPhase.OnFoot && phase != s.Phase && walkAt >= 0) hands.Press(Control.Action1 + walkAt);
        hands.Move(wish, s.Phase == ShiftPhase.Driving && s.Car.Speed > 0.4f, dt);
        Control dropped;
        while (router.TryTap(out dropped)) { }
        return router.Input;
    }

    int Button(DriverAction a) { return HudState.Actions(s).IndexOf(a); }

    public void Horn()
    {
        s.Horn();
        hands.Press(Control.Horn);
    }

    public void Mirror()
    {
        s.CheckMirrors();
        hands.Press(Control.Mirror);
    }

    bool Script(float dt, out DriverInput wish)
    {
        VehicleModel car = s.Car;
        wish = new DriverInput(0f, 0f, 1f);
        if (s.Phase != ShiftPhase.Driving) return false;

        // stays at the stop with an open door, calls, and gets the horns from behind
        if (!ngetemDone && s.DoorOpen && s.Zone != null && s.Zone.id == ngetemAt)
        {
            Act = "ngetem";
            waiting += dt;
            called -= dt;
            if (waiting > 6f && called <= 0f && s.CanCallOut)
            {
                int at = Button(DriverAction.Call);
                if (s.CallOut() && at >= 0) hands.Press(Control.Action1 + at);
                called = 11f;
            }
            if (waiting < 50f) return true;
            ngetemDone = true;
        }

        // stops on Alun-alun, where the sign forbids it, until the officer has spoken
        StopZone no = s.Map.Stop("LARANGAN");
        if (!forbiddenDone && car.Z > no.z - 30f && car.Z < no.z + 8f)
        {
            Act = "forbidden";
            if (s.Patrol.State == PatrolState.Ordering) ordered += dt;
            forbidden += car.Stopped ? dt : 0f;
            if (s.Signals.State != TurnSignal.Left) s.PressSignal(TurnSignal.Left);
            if (ordered < 5f && forbidden < 30f)
            {
                if (!car.Stopped) wish = Go(Kerb, Math.Min(Allowed(no.z - car.Z), Allowed(Gap() - 2f)));
                return true;
            }
            forbiddenDone = true;
        }

        // comes too close to a motorcycle that filters past on the right
        if (!scraped && car.Z > scrapeFrom && !s.DoorOpen && s.Zone == null)
        {
            if (s.Encounter != null)
            {
                scraped = true;
                Act = "scraped";
                return false;
            }
            TrafficCar m = s.Traffic.Cars.FirstOrDefault(c => c.Kind == CarKind.Motor && c.Path.way > 0 && c.X > car.X + 0.9f && c.X < car.X + 2.1f && c.Z > car.Z - 2.6f && c.Z < car.Z + 1.4f && Math.Abs(c.Speed - car.Speed) < 3f);
            aiming = m == null ? 0f : aiming + dt;
            if (m != null && car.Speed > 1.5f && aiming < 3f)
            {
                Act = "scrape";
                wish = Go(m.X, Math.Max(2f, m.Speed));
                return true;
            }
        }
        if (s.Encounter == null) return false;
        // stands still first, then the careful driver gets out
        Act = "talk";
        return !car.Stopped;
    }

    static float Allowed(float distance) { return distance <= 0.15f ? 0f : (float)Math.Sqrt(2f * 2f * distance); }

    DriverInput Go(float x, float target)
    {
        VehicleModel car = s.Car;
        float turn = Mathx.Angle((float)Math.Atan2(x - car.X, 4.5f + car.Speed * 0.55f) - car.Heading);
        bool faster = car.Speed < target - 0.3f, slower = car.Speed > target + 0.2f;
        return new DriverInput(Mathx.Clamp(turn * 2.2f, -1f, 1f), faster ? 1f : 0f, slower || target < 0.1f ? Mathx.Clamp((car.Speed - target) * 0.5f + 0.15f, 0.15f, 1f) : 0f);
    }

    float Gap()
    {
        float best = 99f;
        foreach (TrafficCar c in s.Traffic.Cars)
            if (c.Z > s.Car.Z && Math.Abs(c.X - s.Car.X) < (c.Width + VehicleModel.Width) / 2f + 0.15f) best = Math.Min(best, c.Z - s.Car.Z - (c.Length + VehicleModel.Length) / 2f);
        return best;
    }
}
