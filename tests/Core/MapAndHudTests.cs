using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Angkot3D.Tests
{
    [Parallelizable(ParallelScope.All)]
    public sealed class MapTests
    {
        [Test]
        public void T05_TheWholeRouteLiesInItsTrueOrderAndLength()
        {
            RouteMap map = Fixture.Map();
            string[] streets = { "Pajajaran", "Otto Iskandardinata", "Juanda", "Kapten Muslihat", "Veteran", "Veteran", "Ishak Djuarsa", "Ibrahim Adjie", "Abdullah bin Nuh" };
            Assert.That(map.sections.Length, Is.EqualTo(streets.Length));
            for (int i = 0; i < streets.Length; i++)
            {
                Assert.That(map.sections[i].name, Does.Contain(streets[i]));
                if (i > 0) Assert.That(map.sections[i].minZ, Is.EqualTo(map.sections[i - 1].maxZ));
            }
            Assert.That(map.RouteLength, Is.EqualTo(8747f).Within(5f), "metres from Terminal Baranangsiang to Terminal Bubulak in OpenStreetMap");
            // 1:1, so the true shape is as long as the straight road
            float length = 0f;
            for (int i = 1; i < map.shape.Length; i++) length += new Pt(map.shape[i].x - map.shape[i - 1].x, map.shape[i].z - map.shape[i - 1].z).Length;
            Assert.That(length, Is.EqualTo(map.shape[map.shape.Length - 1].s - map.shape[0].s).Within(60f));
            Func<string, float> at = id => Array.Find(map.streets, s => s.id == id).z;
            Assert.That(at("juanda_utara") - at("pajajaran_utara"), Is.EqualTo(1914f).Within(5f));
            Assert.That(map.footbridgeZ, Is.GreaterThan(at("dewi_sartika")).And.LessThan(map.Stop("JEMBATAN_MERAH").z));
            float heading;
            Pt end = map.TruePlace(map.endZ, out heading);
            Assert.That(end.x, Is.LessThan(-3000f), "Bubulak lies in the north west");
            Assert.That(end.z, Is.GreaterThan(2000f));
        }

        [Test]
        public void T05_StopsLieOnRoadsAndClearOfWalls()
        {
            RouteMap map = Fixture.Map();
            foreach (StopZone s in map.stops)
            {
                bool drivable = map.roads.Concat(map.forecourts).Any(r => r.Contains(s.x, s.z));
                Assert.That(drivable, Is.True, s.id);
                var parked = new Box(new Pt(s.x, s.z), 0f, VehicleModel.Length, VehicleModel.Width);
                Pt push;
                Assert.That(map.walls.Any(w => parked.Overlaps(w.Box, out push)), Is.False, s.id);
            }
        }

        [Test]
        public void T05_MinimapAndWorldUseTheSameProjection()
        {
            RouteMap map = Fixture.Map();
            var projection = new MapProjection(new Pt(10f, 20f), 2.5f, 300f, 400f);
            foreach (StopZone s in map.stops)
            {
                Pt p = projection.ToMap(s.x, s.z), back = projection.ToWorld(p);
                Assert.That(back.x, Is.EqualTo(s.x).Within(0.001f));
                Assert.That(back.z, Is.EqualTo(s.z).Within(0.001f));
            }
            Assert.That(projection.ToMap(10f, 30f).z, Is.GreaterThan(projection.ToMap(10f, 20f).z), "forward is up");
            Assert.That(projection.ToMap(20f, 20f).x, Is.GreaterThan(projection.ToMap(10f, 20f).x), "right is right");
        }

        [Test]
        public void T05_RouteStripMovesWithTheAngkot()
        {
            Shift s = Fixture.Empty();
            Assert.That(s.RouteProgress, Is.EqualTo(0f).Within(0.01f));
            float last = 0f;
            foreach (StopZone stop in s.Map.stops)
            {
                Fixture.PutAt(s, stop.id);
                Assert.That(s.RouteProgress, Is.EqualTo(s.Map.Progress(stop.z)).Within(0.001f).And.GreaterThan(last), stop.id);
                last = s.RouteProgress;
            }
            Assert.That(last, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void T05_DistancesFollowTheRoute()
        {
            RouteMap map = Fixture.Map();
            Assert.That(map.DistanceTo("TAMAN_TOPI", -4f, map.Stop("KATEDRAL").z), Is.EqualTo(176f).Within(1f));
            Assert.That(map.DistanceTo("KATEDRAL", -4f, map.Stop("TAMAN_TOPI").z), Is.EqualTo(-1f), "behind on a one way route");
            Assert.That(map.DistanceTo("END", -4.25f, map.endZ), Is.Zero);
        }

        [Test]
        public void TrafficPathsStayOnTheRoads()
        {
            RouteMap map = Fixture.Map();
            foreach (TrafficPath path in map.traffic)
            {
                var line = new Polyline(path.points);
                for (float s = 0f; s < line.Length; s += 1f)
                {
                    float h;
                    Pt p = line.Point(s, out h);
                    Assert.That(map.roads.Any(r => r.Contains(p.x, p.z)), Is.True, path.id + " at " + p.x + ", " + p.z);
                }
            }
        }
    }

    [Parallelizable(ParallelScope.All)]
    public sealed class HudTests
    {
        [TestCase(640f)] [TestCase(780f)] [TestCase(800f)]
        public void T16_ControlsAreLargeInsideAndApart(float height)
        {
            foreach (bool leftHanded in new[] { false, true })
            {
                var all = new HudLayout(height, leftHanded).All.ToList();
                foreach (KeyValuePair<Control, DpRect> a in all)
                {
                    Assert.That(a.Value.W, Is.GreaterThanOrEqualTo(HudLayout.MinTouch), a.Key.ToString());
                    Assert.That(a.Value.X >= 0f && a.Value.X + a.Value.W <= HudLayout.Width && a.Value.Y >= 0f && a.Value.Y + a.Value.H <= height, Is.True, a.Key.ToString());
                    foreach (KeyValuePair<Control, DpRect> b in all)
                        if (a.Key != b.Key) Assert.That(a.Value.Overlaps(b.Value), Is.False, a.Key + " and " + b.Key);
                }
            }
        }

        [TestCase(640f)] [TestCase(780f)] [TestCase(840f)]
        public void SidewaysTheControlsStayUnderTheThumbs(float width)
        {
            foreach (bool leftHanded in new[] { false, true })
            {
                var l = new HudLayout(width, 360f, leftHanded);
                Assert.That(l.Sideways, Is.True);
                // the text block in the corner and the speed in the middle
                var texts = new[] { new DpRect(17f, 9f, 300f, 187f), new DpRect(l.SpeedX - 30f, l.Height - 62f, 60f, 40f) };
                foreach (KeyValuePair<Control, DpRect> a in l.All)
                {
                    DpRect r = a.Value;
                    Assert.That(r.X >= 0f && r.X + r.W <= width && r.Y >= 0f && r.Y + r.H <= 360f && r.W >= HudLayout.MinTouch, Is.True, a.Key.ToString());
                    foreach (DpRect t in texts) Assert.That(r.Overlaps(t), Is.False, a.Key + " covers text");
                    foreach (KeyValuePair<Control, DpRect> b in l.All)
                        if (a.Key != b.Key) Assert.That(r.Overlaps(b.Value), Is.False, a.Key + " and " + b.Key);
                }
                Assert.That(l[Control.Steer].CenterX < width / 2f, Is.EqualTo(!leftHanded));
                Assert.That(l[Control.Gas].CenterX > width / 2f, Is.EqualTo(!leftHanded));
            }
            Assert.That(HudLayout.Scale(1920f, 1080f), Is.EqualTo(3f).Within(0.001f));
            Assert.That(HudLayout.Scale(1080f, 1920f), Is.EqualTo(3f).Within(0.001f));
        }

        /// <summary>Holds the phone turned by so many degrees, clockwise as the player sees it. The picture turns along.</summary>
        static void Hold(PhonePose p, float degrees, float seconds = 2f, float flat = 0f)
        {
            for (float t = 0f; t < seconds; t += 0.02f)
            {
                float shown = p.Now == Pose.TurnedRight ? 90f : p.Now == Pose.TurnedLeft ? -90f : 0f;
                double a = (degrees - shown) * Math.PI / 180.0;
                p.Step((float)Math.Sin(a) * (1f - flat), -(float)Math.Cos(a) * (1f - flat), 0.02f);
            }
        }

        [Test]
        public void TheGameKnowsHowThePhoneIsHeld()
        {
            var p = new PhonePose();
            Hold(p, 0f);
            Assert.That(p.Now, Is.EqualTo(Pose.Upright));
            Hold(p, 45f);
            Assert.That(p.Now, Is.EqualTo(Pose.Upright), "leaning is for looking around");
            Hold(p, 88f, 0.2f);
            Assert.That(p.Now, Is.EqualTo(Pose.Upright), "a short jerk");
            Hold(p, 88f);
            Assert.That(p.Now, Is.EqualTo(Pose.TurnedRight));
            Hold(p, 55f);
            Assert.That(p.Now, Is.EqualTo(Pose.TurnedRight), "leaning works sideways too");
            Hold(p, 5f, 2f, 0.8f);
            Assert.That(p.Now, Is.EqualTo(Pose.TurnedRight), "flat on the table says nothing");
            Hold(p, 5f);
            Assert.That(p.Now, Is.EqualTo(Pose.Upright));
            Hold(p, -90f);
            Assert.That(p.Now, Is.EqualTo(Pose.TurnedLeft));
            Hold(p, 90f);
            Assert.That(p.Now, Is.EqualTo(Pose.TurnedRight), "from one side straight to the other");
            Hold(p, 0f);
            Hold(p, 178f);
            Assert.That(p.Now, Is.EqualTo(Pose.Upright), "nobody plays upside down");
        }

        /// <summary>Android sends no news of a half turn, so the engine goes on reading gravity along the side before.</summary>
        [Test]
        public void AHalfTurnDoesNotMakeTheScreenFlicker()
        {
            var p = new PhonePose();
            float read = 0f;
            int turns = 0;
            void Old(float degrees, float seconds)
            {
                for (float t = 0f; t < seconds; t += 0.02f)
                {
                    double a = (degrees - read) * Math.PI / 180.0;
                    Pose before = p.Now;
                    if (!p.Step((float)Math.Sin(a), -(float)Math.Cos(a), 0.02f)) continue;
                    turns++;
                    // the engine only hears of a change between upright and sideways
                    if (before == Pose.Upright || p.Now == Pose.Upright) read = p.Now == Pose.TurnedRight ? 90f : p.Now == Pose.TurnedLeft ? -90f : 0f;
                }
            }
            Old(-90f, 3f);
            Old(90f, 10f);
            Assert.That(p.Now, Is.EqualTo(Pose.TurnedRight));
            Assert.That(turns, Is.EqualTo(2));
            Old(-90f, 10f);
            Assert.That(p.Now, Is.EqualTo(Pose.TurnedLeft));
            Assert.That(turns, Is.EqualTo(3));
            Old(0f, 3f);
            Assert.That(p.Now, Is.EqualTo(Pose.Upright));
            Old(90f, 3f);
            Assert.That(p.Now, Is.EqualTo(Pose.TurnedRight));
            Assert.That(turns, Is.EqualTo(5));
        }

        [Test]
        public void ThePlayerCanFixTheScreen()
        {
            var p = new PhonePose { Choice = PoseChoice.Upright };
            Hold(p, 90f);
            Assert.That(p.Now, Is.EqualTo(Pose.Upright));
            p.Choice = PoseChoice.Sideways;
            Hold(p, 0f);
            Assert.That(p.Now, Is.Not.EqualTo(Pose.Upright));
            Hold(p, 90f);
            Assert.That(p.Now, Is.EqualTo(Pose.TurnedRight));
            Hold(p, -90f);
            Assert.That(p.Now, Is.EqualTo(Pose.TurnedLeft));
            p.Choice = PoseChoice.Auto;
            Hold(p, 0f);
            Assert.That(p.Now, Is.EqualTo(Pose.Upright));
        }

        static TouchRouter Router(out HudLayout layout)
        {
            layout = new HudLayout(780f);
            return new TouchRouter(layout);
        }

        static void Press(TouchRouter r, HudLayout l, int finger, Control c, float dx = 0f)
        {
            r.Touch(finger, TouchPhaseKind.Down, l[c].CenterX + dx, l[c].CenterY);
        }

        [Test]
        public void T02_SteeringAndGasAtTheSameTime()
        {
            HudLayout l;
            TouchRouter r = Router(out l);
            Press(r, l, 0, Control.Steer, 46f);
            Press(r, l, 1, Control.Gas);
            Assert.That(r.Input.Steer, Is.EqualTo(1f).Within(0.01f));
            Assert.That(r.Input.Gas, Is.EqualTo(1f));
            r.Touch(1, TouchPhaseKind.Up, 0f, 0f);
            Press(r, l, 2, Control.Brake);
            Assert.That(r.Input.Steer, Is.EqualTo(1f).Within(0.01f), "steering survives the other thumb");
            Assert.That(r.Input.Gas, Is.Zero);
            Assert.That(r.Input.Brake, Is.EqualTo(1f));
            r.Touch(0, TouchPhaseKind.Move, l[Control.Steer].CenterX - 23f, 0f);
            Assert.That(r.Input.Steer, Is.EqualTo(-0.5f).Within(0.01f));
            r.Touch(0, TouchPhaseKind.Up, 0f, 0f);
            Assert.That(r.Input.Steer, Is.Zero);
        }

        [Test]
        public void SlidingBesideTheControlsTurnsTheHeadWhileDriving()
        {
            HudLayout l;
            TouchRouter r = Router(out l);
            var head = new HeadTurn();
            float right, down;
            Press(r, l, 0, Control.Steer, 23f);
            Press(r, l, 1, Control.Gas);
            r.Touch(2, TouchPhaseKind.Down, 180f, 330f);
            Assert.That(r.Looking, Is.True);
            Control c;
            Assert.That(r.TryTap(out c), Is.False, "looking presses nothing");
            r.Touch(2, TouchPhaseKind.Move, 100f, 330f);
            // over the pedals: still the finger that looks
            r.Touch(2, TouchPhaseKind.Move, l[Control.Brake].CenterX - 200f, l[Control.Brake].CenterY);
            r.TakeLook(out right, out down);
            Assert.That(right, Is.LessThan(-60f));
            Assert.That(r.Input.Steer, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(r.Input.Gas, Is.EqualTo(1f));
            Assert.That(r.Input.Brake, Is.Zero);
            head.Drag(-400f, 0f);
            for (int i = 0; i < 50; i++) head.Step(0.02f, true);
            Assert.That(head.Yaw, Is.EqualTo(-HeadTurn.MaxYaw).Within(0.5f), "as far as a neck goes, and no farther");
            r.Touch(2, TouchPhaseKind.Up, 100f, 330f);
            Assert.That(r.Looking, Is.False);
            head.LetGo();
            for (int i = 0; i < 100; i++) head.Step(0.02f, true);
            Assert.That(head.Yaw, Is.Zero.Within(1f), "eyes on the road again");
        }

        [Test]
        public void StandingStillTheDriverMayLookLonger()
        {
            var head = new HeadTurn();
            head.Drag(120f, 0f);
            head.LetGo();
            for (int i = 0; i < 100; i++) head.Step(0.02f, false);
            Assert.That(head.Yaw, Is.EqualTo(60f).Within(1f));
        }

        [TestCase(0f)] [TestCase(12f)]
        public void LeaningThePhoneTurnsTheHeadFromHoweverItIsHeld(float held)
        {
            var head = new HeadTurn();
            Lean(head, held);
            Assert.That(head.Yaw, Is.Zero, "the way it is held is straight ahead");
            Lean(head, held + 5f);
            Assert.That(head.Yaw, Is.Zero, "a hand may shake");
            Lean(head, held + 20f);
            Assert.That(head.Yaw, Is.InRange(40f, 70f));
            Lean(head, held - 40f);
            Assert.That(head.Yaw, Is.EqualTo(-HeadTurn.MaxYaw).Within(0.5f));
            head.StopLeaning();
            for (int i = 0; i < 100; i++) head.Step(0.02f, true);
            Assert.That(head.Yaw, Is.Zero.Within(1f));
        }

        static void Lean(HeadTurn head, float degrees)
        {
            double a = degrees * Math.PI / 180.0;
            for (int i = 0; i < 60; i++)
            {
                // the screen faces the player, tipped back by half
                head.Lean((float)Math.Sin(a), (float)(-Math.Cos(a) * 0.7), (float)(-Math.Cos(a) * 0.71));
                head.Step(0.02f, true);
            }
        }

        [Test]
        public void T02_LosingFocusReleasesEverything()
        {
            HudLayout l;
            TouchRouter r = Router(out l);
            Press(r, l, 0, Control.Steer, 30f);
            Press(r, l, 1, Control.Gas);
            r.Reset();
            Assert.That(r.Input.Gas, Is.Zero);
            Assert.That(r.Input.Steer, Is.Zero);
            r.Touch(1, TouchPhaseKind.Move, 10f, 10f);
            Assert.That(r.Held(Control.Gas), Is.False);
        }

        [Test]
        public void T02_TapsComeOnceAndHiddenButtonsAreDead()
        {
            HudLayout l;
            TouchRouter r = Router(out l);
            r.Show(Control.Action1, false);
            Press(r, l, 0, Control.Action1);
            Press(r, l, 1, Control.Camera);
            Control c;
            Assert.That(r.TryTap(out c), Is.True);
            Assert.That(c, Is.EqualTo(Control.Camera));
            Assert.That(r.TryTap(out c), Is.False);
        }

        [Test]
        public void HudShowsTheSameNumbersAsTheBooks()
        {
            Shift s = Fixture.Empty();
            Assert.That(HudState.Capacity(s), Is.EqualTo("7/10"));
            Assert.That(HudState.Fuel(s), Is.EqualTo("2,2 L"));
            Assert.That(Shift.Money(s.Ledger.Cash), Is.EqualTo("Rp60.000"));
            Assert.That(HudState.Setoran(s), Is.EqualTo("Rp0 / Rp100.000"));
        }

        [Test]
        public void StatusBarsFollowTheShift()
        {
            Shift s = Fixture.Empty();
            var bars = new HudBar[HudState.BarCount];
            HudState.Bars(s, bars);
            Assert.That(bars[0].Share, Is.EqualTo(0.7f).Within(0.001f));
            Assert.That(bars[2].Share, Is.EqualTo(s.Fuel.Liters / s.Rules.tankCapacityL).Within(0.001f));
            Assert.That(bars[3].Share, Is.EqualTo(1f));
            Assert.That(bars[3].Tone, Is.EqualTo(Tone.Good));
            Assert.That(bars[5].Share, Is.Zero);
            Assert.That(bars, Has.All.Matches<HudBar>(b => b.Name.Length > 0 && b.Share >= 0f && b.Share <= 1f));
        }

        [Test]
        public void DoorButtonAppearsOnlyWhereItWorks()
        {
            Shift s = Fixture.Empty();
            s.Car.X = -1.55f;
            Assert.That(HudState.Actions(s), Does.Not.Contain(DriverAction.Door), "not from the second lane");
            s.Car.X = -4.6f;
            Assert.That(HudState.Actions(s), Does.Contain(DriverAction.Door), "anywhere at the kerb");
            Fixture.PutAt(s, "KATEDRAL");
            Assert.That(HudState.Actions(s)[0], Is.EqualTo(DriverAction.Door));
            s.Car.Speed = 3f;
            Assert.That(HudState.Actions(s), Is.Empty);
        }
    }

    public sealed class DataTests
    {
        [Test]
        public void ShippedDataIsValid()
        {
            Fixture.Rules().Validate();
            Assert.That(Fixture.Stations().stations.Count(x => x.Modeled), Is.EqualTo(1));
            RouteMap map = Fixture.Map();
            Assert.That(map.routeId, Is.EqualTo("03"));
            Assert.That(map.name, Does.Contain("Baranangsiang").And.Contain("Bubulak"));
        }
    }
}
