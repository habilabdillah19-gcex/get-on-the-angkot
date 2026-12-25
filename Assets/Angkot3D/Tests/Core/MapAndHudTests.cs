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
            Assert.That(HudState.Actions(s), Does.Not.Contain(DriverAction.Door));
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
