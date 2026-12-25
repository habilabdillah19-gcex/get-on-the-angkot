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
        public void T05_PlacesLieWhereTheyAreInBogor()
        {
            RouteMap map = Fixture.Map();
            // metres along Jalan Kapten Muslihat from Jalan Paledang, OpenStreetMap data, see tools/map/kapten_muslihat.json
            float juanda = (map.Road("cross_street").minZ + map.Road("cross_street").maxZ) / 2f, zero = juanda - 440f;
            Func<string, float> along = id => (map.Road(id).minZ + map.Road(id).maxZ) / 2f - zero;
            Assert.That(along("mayor_oking"), Is.EqualTo(-21f).Within(1f));
            Assert.That(along("paledang"), Is.EqualTo(1f).Within(1f));
            Assert.That(along("dewi_sartika"), Is.EqualTo(210f).Within(1f));
            Assert.That(map.footbridgeZ - zero, Is.EqualTo(89f).Within(1f));
            Assert.That(map.rail.minZ - zero, Is.EqualTo(94.4f).Within(1f));
            MapRect park = Array.Find(map.parks, p => p.id == "alun_alun");
            Assert.That(park.minZ - zero, Is.EqualTo(130f).Within(1f));
            Assert.That(park.maxZ, Is.LessThan(map.Road("dewi_sartika").minZ));
            float[] z = { map.start.z, map.Stop("A").z, map.footbridgeZ, map.Stop("LARANGAN").z, map.Stop("B").z, map.Stop("C").z, map.Signal("main").z };
            Assert.That(z, Is.Ordered);
        }

        [Test]
        public void T05_StopsLieOnRoadsAndClearOfWalls()
        {
            RouteMap map = Fixture.Map();
            foreach (StopZone s in map.stops)
            {
                bool drivable = map.roads.Concat(map.forecourts).Any(r => r.Contains(s.x, s.z));
                Assert.That(drivable, Is.True, s.id);
                var parked = new Box(new Pt(s.x, s.z), s.id == "END" ? 1.5708f : 0f, VehicleModel.Length, VehicleModel.Width);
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
            foreach (string id in new[] { "A", "B", "END" })
            {
                Fixture.PutAt(s, id);
                Assert.That(s.RouteProgress, Is.EqualTo(s.Graph.NodeProgress(id)).Within(0.01f), id);
            }
        }

        [Test]
        public void T05_DistancesFollowTheRoadNetwork()
        {
            var graph = new RouteGraph(Fixture.Map());
            Assert.That(graph.DistanceTo("B", -4f, -222f), Is.EqualTo(180f).Within(1f));
            Assert.That(graph.DistanceTo("A", -4f, -42f), Is.EqualTo(-1f), "behind on a one way route");
            float direct = new Pt(70f + 1.4f, 164.6f - 140f).Length;
            Assert.That(graph.DistanceTo("END", -1.4f, 140f), Is.GreaterThan(direct));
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
            Assert.That(HudState.Capacity(s), Is.EqualTo("9/10"));
            Assert.That(HudState.Fuel(s), Is.EqualTo("1,7 L"));
            Assert.That(Shift.Money(s.Ledger.Cash), Is.EqualTo("Rp60.000"));
            Assert.That(HudState.Setoran(s), Is.EqualTo("Rp0 / Rp80.000"));
        }

        [Test]
        public void StatusBarsFollowTheShift()
        {
            Shift s = Fixture.Empty();
            var bars = new HudBar[HudState.BarCount];
            HudState.Bars(s, bars);
            Assert.That(bars[0].Share, Is.EqualTo(0.9f).Within(0.001f));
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
            Fixture.PutAt(s, "A");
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
            Assert.That(map.name + map.direction, Does.Not.Contain("Kujang").And.Not.Contain("Botani"));
        }
    }
}
