using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Angkot3D;
using Angkot3D.Tests;

/// <summary>
/// Plays one trip with the real game rules and writes what happened, 25 times per second. Two thumbs drive it
/// through the game's own touch code. The showcase video is rendered from this log, so its cars, passengers,
/// numbers and fingers come from the simulation.
/// usage: Recorder out.json [seed] [rain] [late] [cam=seconds,seconds] [scan]
/// do=second:what,... stages something: horn, sorry, fast (six seconds of full gas), scrape (touches the nearest motorcycle),
/// out (the driver gets out), pay, refuse.
/// late: passes a car although somebody comes. cam: when the view button is pressed. scan: only the first 90 seconds, no file.
/// </summary>
static class Recorder
{
    static Shift s;
    static readonly List<object> frames = new List<object>();
    static ShiftEvent news;
    static float[][] keep;
    static float time, newsAt = -99f;
    static int steps;
    static DriverInput input;
    /// <summary>Free height of a 9:19.5 phone below the status bar, in dp.</summary>
    static readonly Thumbs thumbs = new Thumbs(750f);
    static readonly Rig rig = new Rig();

    static void Main(string[] args)
    {
        uint seed = args.Length > 1 ? uint.Parse(args[1]) : 7;
        bool rain = args.Contains("rain"), late = args.Contains("late"), scan = args.Contains("scan"), acted = args.Contains("story");
        // keep=500-600,2000-2100 writes only these metres of the route; the whole trip would be a file of gigabytes
        keep = args.Where(a => a.StartsWith("keep=")).SelectMany(a => a.Substring(5).Split(',')).Select(a => a.Split('-').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray()).ToArray();
        var looks = new Queue<float>(args.Where(a => a.StartsWith("cam=")).SelectMany(a => a.Substring(4).Split(',')).Select(a => float.Parse(a, CultureInfo.InvariantCulture)));
        var mirrors = new Queue<float>(args.Where(a => a.StartsWith("look=")).SelectMany(a => a.Substring(5).Split(',')).Select(a => float.Parse(a, CultureInfo.InvariantCulture)));
        var staged = new Queue<string[]>(args.Where(a => a.StartsWith("do=")).SelectMany(a => a.Substring(3).Split(',')).Select(a => a.Split(':')));
        // head=12:60 slides a finger at 12 s until the driver looks 60 degrees to the right, and holds it for two seconds
        var heads = new Queue<float[]>(args.Where(a => a.StartsWith("head=")).SelectMany(a => a.Substring(5).Split(',')).Select(a => a.Split(':').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray()));
        float fast = -99f, headAt = -99f, headTo = 0f;
        s = Fixture.Shift(seed, null, rain ? Weather.Rain : Weather.Clear);
        var bot = new BotDriver(s) { WantsFuel = !rain && !late };
        var story = new Story(s, rain, late);
        bool horn = rain;
        rig.Start(s);
        float impact = s.LastImpactAgo;
        while (time < (scan ? 90f : acted ? 420f : 4500f) && s.Phase != ShiftPhase.RitDone && s.Phase != ShiftPhase.Towed && s.Phase != ShiftPhase.Incident)
        {
            Buttons before = Buttons.Of(s);
            if (!acted || !story.Drive(out input)) input = bot.Decide();
            if (staged.Count > 0 && time >= float.Parse(staged.Peek()[0], CultureInfo.InvariantCulture))
            {
                string what = staged.Dequeue()[1];
                if (what == "fast") fast = time;
                else Console.WriteLine(time.ToString("0.0") + " " + what + ": " + Stage(what));
            }
            if (time < fast + 6f) input = new DriverInput(input.Steer, 1f, 0f);
            if (acted && !horn && s.Car.Z > -84f) horn = s.Horn();
            if (mirrors.Count > 0 && time >= mirrors.Peek())
            {
                mirrors.Dequeue();
                s.CheckMirrors();
            }
            if (heads.Count > 0 && time >= heads.Peek()[0])
            {
                headAt = time;
                headTo = heads.Dequeue()[1];
            }
            if (time < headAt + 0.5f) rig.Head.Drag(headTo * 2f * Shift.FixedStep / 0.5f, 0f);
            else if (time > headAt + 2.5f) rig.Head.LetGo();
            Control pressed;
            if (before.Changed(s, out pressed)) thumbs.Press(pressed);
            else if (looks.Count > 0 && time >= looks.Peek())
            {
                looks.Dequeue();
                thumbs.Press(Control.Camera);
                rig.Rear = !rig.Rear;
            }
            thumbs.Move(input, s.Car.Speed > 0.3f || input.Gas > 0f, Shift.FixedStep);
            input = thumbs.Input;
            HeadlessPhysics.Step(s, input);
            if (s.LastImpactAgo < impact) rig.Bump(Mathx.Clamp01(s.LastImpactSpeed / 6f));
            impact = s.LastImpactAgo;
            rig.Step(s, Shift.FixedStep);
            Log();
            if (scan) frames.Clear();
        }
        float end = time;
        if (scan) return;
        object result = Result();
        bool more = s.EndDay();
        object day = Result();
        File.WriteAllText(args[0], JsonSerializer.Serialize(new { seed, frames, result, day }));
        Console.WriteLine("phase " + s.Phase + " after " + end + " s, day " + more + ", " + frames.Count + " frames, collisions " + s.Damage.Collisions + ", served " + s.PassengersServed + ", cash " + s.Ledger.Cash);
    }

    /// <summary>The driver out on the street, who they talk to, and the camera that shows both.</summary>
    static object Foot()
    {
        if (!s.DriverOut) return null;
        Encounter e = s.Encounter;
        Pt eye, look;
        e.Seen(out eye, out look);
        return new { x = e.X, z = e.Z, h = e.Heading, moving = e.Moving, sorry = e.Fault && !e.Moving, with = e.With, eye = new[] { eye.x, eye.z }, look = new[] { look.x, look.z } };
    }

    static string Mood()
    {
        Tone tone;
        Feeling f = HudState.Mood(s, out tone);
        return s.Passengers.OnBoard == 0 ? "" : f + " " + tone;
    }

    static bool Stage(string what)
    {
        switch (what)
        {
            case "horn": return s.Horn();
            case "sorry": return s.SaySorry();
            case "out": return s.Inspect();
            case "pay": return s.PayDamage();
            case "refuse": return s.RefusePay();
            case "scrape":
                TrafficCar bike = s.Traffic.Cars.Where(c => c.Kind == CarKind.Motor && c.Path.way > 0).OrderBy(c => (c.Position - s.Car.Position).Length).FirstOrDefault();
                if (bike == null || Math.Abs(bike.X - s.Car.X) > 2.4f || Math.Abs(bike.Z - s.Car.Z) > 4f) return false;
                s.Touch(new Contact(bike.Id, ImpactZone.Front, 0.6f, true));
                return true;
            default: throw new ArgumentException(what);
        }
    }

    static object Result()
    {
        Ledger l = s.Ledger;
        return new
        {
            phase = s.Phase.ToString(), rit = s.Rit, clock = s.Clock.Text, day = s.Day, title = s.Career.Title, revenue = l.Revenue, fuel = l.Total(EntryType.Fuel), repair = l.Total(EntryType.Repair),
            setoran = l.Total(EntryType.Setoran), net = l.NetProfit, cash = l.Cash, served = s.PassengersServed, condition = s.Damage.Condition, reputation = s.Reputation,
            prices = Enum.GetValues(typeof(Upgrade)).Cast<Upgrade>().Select(u => Career.Price(u, s.Rules)).ToArray()
        };
    }

    static void Log()
    {
        time += Shift.FixedStep;
        ShiftEvent e;
        while (s.TryNextEvent(out e))
        {
            news = e;
            newsAt = time;
            Console.WriteLine(time.ToString("0.0") + " " + s.Clock.Text + " x=" + s.Car.X.ToString("0.0") + " z=" + s.Car.Z.ToString("0") + "  " + e.Text + " | " + e.Detail);
        }
        if (steps++ % 2 != 0 || keep.Length > 0 && !keep.Any(k => s.Car.Z >= k[0] && s.Car.Z <= k[1])) return;
        MapSignal light = s.Map.SignalAhead(s.Car.Z, 60f) ?? s.Map.SignalAhead(s.Car.Z, 9999f) ?? s.Map.signals[0];
        bool near = light.z > s.Car.Z && light.z - s.Car.Z < 60f;
        var bars = new HudBar[HudState.BarCount];
        HudState.Bars(s, bars);
        Tone tone;
        string goal = HudState.Goal(s, out tone);
        bool fresh = time - newsAt < 3.4f;
        frames.Add(new
        {
            t = Math.Round(time, 3), clock = s.Clock.Text, night = s.Clock.Night, x = s.Car.X, z = s.Car.Z, h = s.Car.Heading, v = s.Car.Speed, wheel = s.Car.WheelAngle, yaw = s.Car.YawRate, acc = s.Car.LastAcceleration,
            braking = s.Car.Braking, reverse = s.Car.Reverse, fuel = s.Fuel.Liters, tank = s.Rules.tankCapacityL, low = s.Fuel.Low, door = s.DoorPosition, signal = s.Signals.State.ToString(), lit = s.Signals.Lit,
            dents = s.Damage.Zones, phase = s.Phase.ToString(), main = s.Lights.Main(light).ToString(), cross = s.Lights.Cross(light).ToString(), redLeft = near ? s.Lights.RedLeft(light) : 0f, mirror = s.MirrorChecked, horn = s.LastHornAgo, impact = s.LastImpactAgo,
            touch = thumbs.Touching(), rig = rig.Log(), gas = input.Gas, brake = input.Brake, steer = input.Steer, progress = s.RouteProgress, stops = s.Map.stops.Where(p => p.Boarding || p.Kind == StopKind.Fuel).Select(p => new object[] { s.Map.Progress(p.z), p.Kind == StopKind.Fuel }).ToArray(),
            waiting = s.Map.stops.Where(p => p.Kind == StopKind.Halte && Math.Abs(p.z - s.Car.Z) < 92f).ToDictionary(p => p.id, p => s.Passengers.WaitingAt(p.id)),
            cars = s.Traffic.Cars.Select(c => new object[] { c.Id, c.Kind.ToString(), c.X, c.Z, c.Heading, c.Speed, c.BrakeLight, c.AngryFor }).ToArray(),
            officer = new object[] { s.Patrol.X, s.Patrol.Z, s.Patrol.Heading, s.Patrol.State.ToString(), s.Patrol.Walking },
            walkers = s.People.People.Select(p => new object[] { p.Id, p.Look, p.X, p.Z, p.Heading, p.Hand }).Concat(s.Strollers.People.Select(p => new object[] { p.Id, p.Look, p.X, p.Z, p.Heading, false })).ToArray(),
            foot = Foot(),
            riders = s.Passengers.All.Where(p => p.state != PassengerState.Completed && p.state != PassengerState.Abandoned).Select(p => new object[] { p.id, p.look, p.x, p.z, p.heading, p.Inside ? p.seatIndex : -1, p.state.ToString(), p.Feeling.ToString() }).ToArray(),
            hud = new
            {
                revenue = Shift.Money(s.Ledger.Revenue), cash = s.Ledger.Cash, liters = s.Fuel.Liters, room = s.Fuel.Room, price = s.Rules.fuelPriceRpPerLiter, people = HudState.Capacity(s), full = s.Passengers.OnBoard >= s.Rules.capacity, fuel = HudState.Fuel(s), range = HudState.Range(s), rit = s.Rit, setoran = HudState.Setoran(s),
                place = HudState.Place(s), title = fresh ? news.Text : goal, tone = (fresh ? news.Tone : tone).ToString(), news = fresh, detail = fresh ? news.Detail : "Setoran " + HudState.Setoran(s), patience = s.Passengers.AveragePatience, pressure = s.RoadPressure,
                condition = s.Damage.Condition, bars = bars.Select(b => new object[] { b.Name, b.Value, b.Share, b.Tone.ToString() }).ToArray(), repair = s.Damage.RepairEstimate > 0 ? Shift.Money(s.Damage.RepairEstimate) : "", kmh = HudState.Speed(s), kmhTone = HudState.SpeedTone(s).ToString(), limit = s.SpeedLimit, mood = Mood(), stepOut = s.CanStepOut, engine = s.EngineOn,
                actions = HudState.Actions(s).Select(a => new[] { a.ToString(), HudState.Label(a, s) }).ToArray(),
                stations = s.FuelOptions().Select(o => new object[] { o.Km < 0f ? o.Station.name + ", sudah terlewat" : o.Station.name + ", " + o.Km.ToString("0.0").Replace('.', ',') + " km, " + (!o.Station.Modeled ? "di seberang jalan" : o.Reachable ? "bisa dituju" : "cadangan tipis"), o.Station.Modeled, o.Reachable }).ToArray()
            }
        });
    }
}

/// <summary>What the buttons can change, to see which one was just pressed.</summary>
sealed class Buttons
{
    bool door, engine, mirror;
    TurnSignal signal;
    float horn;
    ShiftPhase phase;
    int repairs;
    List<DriverAction> actions;

    public static Buttons Of(Shift s)
    {
        return new Buttons { door = s.DoorOpen && !s.DoorClosing, engine = s.EngineOn, mirror = s.MirrorChecked, signal = s.Signals.State, horn = s.LastHornAgo, phase = s.Phase, repairs = s.Damage.RepairEstimate, actions = HudState.Actions(s) };
    }

    public bool Changed(Shift s, out Control c)
    {
        c = Control.Horn;
        if (s.LastHornAgo < horn) return true;
        c = Control.Mirror;
        if (s.MirrorChecked && !mirror) return true;
        c = signal == TurnSignal.Left || s.Signals.State == TurnSignal.Left ? Control.SignalLeft : Control.SignalRight;
        if (s.Signals.State != signal) return true;
        if ((s.DoorOpen && !s.DoorClosing) != door) return Action(DriverAction.Door, out c);
        if (s.EngineOn != engine) return Action(DriverAction.Engine, out c);
        if (s.Damage.RepairEstimate < repairs) return Action(DriverAction.Repair, out c);
        if (s.Phase == phase) return false;
        return Action(s.Phase == ShiftPhase.Inspecting ? DriverAction.Inspect : s.Phase == ShiftPhase.Refuelling ? DriverAction.Refuel : DriverAction.FinishRit, out c);
    }

    bool Action(DriverAction a, out Control c)
    {
        int i = actions.IndexOf(a);
        c = Control.Action1 + Math.Max(0, i);
        return i >= 0;
    }
}
