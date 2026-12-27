using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Angkot3D.Tests
{
    /// <summary>
    /// A player who presses anything at any time: a careful driver now and then lets go of the plan, floors it, turns
    /// the wheel into the wall and taps every button on offer. The game may punish that, but it must never break.
    /// </summary>
    public class RandomPlayTests
    {
        sealed class Player
        {
            readonly Random luck;
            readonly string route;
            readonly float wild;
            readonly HudBar[] bars = new HudBar[HudState.BarCount];
            public readonly List<string> Trail = new List<string>();
            public readonly SortedDictionary<ShiftPhase, int> Seen = new SortedDictionary<ShiftPhase, int>();
            Shift s;
            BotDriver careful;
            DriverInput held;
            float mood, still, phaseFor;
            ShiftPhase phase;
            bool random, myDoor;

            public Player(int seed, string route, float wild)
            {
                luck = new Random(seed);
                this.route = route;
                this.wild = wild;
                Take(Fixture.Shift((uint)seed + 1u, null, seed % 3 == 0 ? Weather.Rain : Weather.Clear, route));
            }

            void Take(Shift shift) { s = shift; careful = new BotDriver(s) { Everywhere = luck.Next(2) == 0 }; }

            public void Play(float seconds)
            {
                int steps = (int)(seconds / Shift.FixedStep);
                for (int i = 0; i < steps; i++)
                {
                    float dt = Shift.FixedStep;
                    if ((mood -= dt) <= 0f)
                    {
                        random = luck.NextDouble() < wild;
                        mood = 1f + (float)luck.NextDouble() * (random ? 6f : 14f);
                        held = new DriverInput(luck.Next(3) == 0 ? 0f : (float)luck.NextDouble() * 2f - 1f, luck.Next(3) == 0 ? 0f : 1f, luck.Next(4) == 0 ? 1f : 0f);
                    }
                    if (random && luck.NextDouble() < dt * 1.5) Press();
                    Pages();
                    HeadlessPhysics.Step(s, random ? held : Careful());
                    if (i % 10 == 0) Look();
                    Wait(dt);
                    if (i % 2500 == 2499) Restart();
                }
            }

            /// <summary>What was done on a whim is put right first: the door, the engine, and driving past the terminal.</summary>
            DriverInput Careful()
            {
                if (!s.DoorOpen) myDoor = false;
                if (s.Phase != ShiftPhase.Driving) return careful.Decide();
                var stand = new DriverInput(0f, 0f, 1f);
                if (myDoor) { s.ToggleDoor(); return stand; }
                if (!s.EngineOn && s.Car.Stopped && !s.DoorOpen)
                {
                    if (s.Fuel.Empty) s.CallRescue(); else s.ToggleEngine();
                    return stand;
                }
                bool past = s.Car.Z > s.Map.endZ + 1.2f;
                if (past != s.Car.Reverse && (past || s.Car.Z > s.Map.endZ - 3f)) { s.ToggleReverse(); return stand; }
                return past ? new DriverInput(0f, 1f, 0f) : careful.Decide();
            }

            void Note(string what)
            {
                Trail.Add(s.Clock.Text + " z " + s.Car.Z.ToString("0") + " " + s.Phase + ": " + what);
                if (Trail.Count > 25) Trail.RemoveAt(0);
            }

            void Press()
            {
                List<DriverAction> offered = HudState.Actions(s);
                int k = luck.Next(offered.Count + 5);
                if (k < offered.Count)
                {
                    Note(offered[k].ToString());
                    HudState.Label(offered[k], s);
                    switch (offered[k])
                    {
                        case DriverAction.Door: s.ToggleDoor(); myDoor = true; break;
                        case DriverAction.Engine: s.ToggleEngine(); break;
                        case DriverAction.Reverse: s.ToggleReverse(); break;
                        case DriverAction.Inspect: s.Inspect(); break;
                        case DriverAction.Repair: s.RepairAtWorkshop(); break;
                        case DriverAction.Rescue: s.CallRescue(); break;
                        case DriverAction.FinishRit: s.FinishRit(); break;
                        case DriverAction.DriveOn: s.DriveOn(); break;
                        case DriverAction.PayDamage: s.PayDamage(); break;
                        case DriverAction.RefusePay: s.RefusePay(); break;
                        case DriverAction.Sorry: s.SaySorry(); break;
                        case DriverAction.Call: s.CallOut(); break;
                        case DriverAction.Refuel: s.Refuel(luck.Next(1, 20)); break;
                    }
                }
                else if (k == offered.Count) s.PressSignal(TurnSignal.Left);
                else if (k == offered.Count + 1) s.PressSignal(TurnSignal.Right);
                else if (k == offered.Count + 2) s.CheckMirrors();
                else s.Horn();
            }

            /// <summary>The pages after a trip offer what Pages.cs offers.</summary>
            void Pages()
            {
                bool first = luck.Next(3) > 0;
                switch (s.Phase)
                {
                    case ShiftPhase.RitDone:
                        Note("trip done");
                        Assert.That(s.Award, Is.Not.Null, "no award");
                        if (first) s.NextRit(); else s.EndDay();
                        break;
                    case ShiftPhase.Towed:
                        Note("towed, repair " + s.Damage.RepairEstimate + " cash " + s.Ledger.Cash);
                        if (!first) s.EndDay();
                        else if (s.Damage.RepairEstimate > 0) s.RepairAtWorkshop();
                        else s.NextRit();
                        break;
                    case ShiftPhase.Incident: Note("incident"); s.EndDay(); break;
                    case ShiftPhase.DayDone:
                        Note("day done");
                        foreach (Upgrade item in Enum.GetValues(typeof(Upgrade))) if (luck.Next(3) == 0) s.Buy(item);
                        s.NextDay();
                        break;
                }
            }

            /// <summary>Everything the display shows, and what must always be true.</summary>
            void Look()
            {
                Tone tone;
                HudState.Bars(s, bars);
                foreach (HudBar bar in bars) Assert.That(float.IsNaN(bar.Share), Is.False, bar.Name + " is not a number");
                HudState.Mood(s, out tone);
                Assert.That(HudState.Goal(s, out tone), Is.Not.Empty, "nothing to do is shown");
                HudState.Place(s); HudState.Countdown(s); HudState.Speed(s); HudState.Actions(s);
                while (s.TryNextEvent(out ShiftEvent e)) if (e.Tone == Tone.Bad) Note(e.Text);
                VehicleModel car = s.Car;
                Assert.That(float.IsFinite(car.X) && float.IsFinite(car.Z) && float.IsFinite(car.Heading) && float.IsFinite(car.Speed), "the angkot is nowhere");
                Assert.That(car.Z, Is.InRange(-165f, s.Map.endZ + 560f), "left the route");
                Assert.That(car.X, Is.InRange(-30f, 30f), "left the road");
                Assert.That(Math.Abs(car.Kmh), Is.LessThan(130f), "too fast");
                Assert.That(s.Fuel.Liters, Is.InRange(0f, s.Rules.tankCapacityL + 0.01f), "fuel");
                Assert.That(s.Ledger.Cash, Is.GreaterThanOrEqualTo(0), "cash below zero");
                Assert.That(s.Passengers.OnBoard, Is.InRange(0, s.Rules.capacity), "people on board");
                Assert.That(s.Passengers.AveragePatience, Is.InRange(0f, 100f), "patience");
                Assert.That(s.Damage.Condition, Is.InRange(0, 100), "condition");
                Assert.That(s.Reputation, Is.InRange(0, 100), "reputation");
                Assert.That(s.RoadPressure, Is.InRange(0f, 100f), "pressure");
            }

            /// <summary>The careful driver must always get away again.</summary>
            void Wait(float dt)
            {
                if (s.Phase != phase) { phase = s.Phase; phaseFor = 0f; Seen[phase] = (Seen.TryGetValue(phase, out int n) ? n : 0) + 1; }
                phaseFor += dt;
                if (phase != ShiftPhase.Driving && phase != ShiftPhase.MustInspect && phase != ShiftPhase.Settling) Assert.That(phaseFor, Is.LessThan(120f), "stays in " + phase);
                still = s.Car.Stopped ? still + dt : 0f;
                Assert.That(still, Is.LessThan(900f), "stands still for 15 minutes at x " + s.Car.X.ToString("0.0") + ", offered " + string.Join(", ", HudState.Actions(s)));
            }

            /// <summary>The app was closed and opened again.</summary>
            void Restart()
            {
                SaveData kept = Fixture.Copy(s.Save());
                Shift back = Shift.Load(kept, Fixture.Rules(), Fixture.Map(route), Fixture.Stations(route), Fixture.Holidays());
                Assert.That(back.Ledger.Cash, Is.EqualTo(s.Ledger.Cash), "cash after opening again");
                Assert.That(back.Passengers.OnBoard, Is.EqualTo(s.Passengers.OnBoard), "people after opening again");
                Assert.That(back.TimeLeft, Is.EqualTo(s.TimeLeft).Within(0.01f), "time after opening again");
                Take(back);
                myDoor = true;
                Note("opened again");
            }

            public string Where { get { return "day " + s.Day + " trip " + s.Rit + "\n" + string.Join("\n", Trail); } }
        }

        static void Run(int seed, string route, float wild, float minutes)
        {
            var player = new Player(seed, route, wild);
            try { player.Play(minutes * 60f); }
            catch (Exception e) { throw new AssertionException("seed " + seed + " route " + route + " wild " + wild + ": " + e.Message + "\n" + player.Where + "\n" + e.StackTrace, e); }
            TestContext.Out.WriteLine(seed + " " + route + " " + string.Join(", ", player.Seen) + " " + player.Where.Split('\n')[0]);
        }

        [Test, Parallelizable(ParallelScope.Children)]
        public void AnyButtonAtAnyTimeNeverBreaksTheGame([Values(1, 2)] int seed, [Values("03", "07")] string route, [Values(0.15f, 0.6f)] float wild) { Run(seed, route, wild, 25f); }

        [Test, Explicit("long"), Parallelizable(ParallelScope.Children)]
        public void LongRandomPlay([Range(100, 129)] int seed) { Run(seed, seed % 2 == 0 ? "03" : "07", new[] { 0.05f, 0.2f, 0.5f, 0.9f }[seed / 2 % 4], 120f); }
    }
}
