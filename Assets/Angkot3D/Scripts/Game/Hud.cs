using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Angkot3D
{
    /// <summary>The driving display: floating text on top, round controls below. Reads the shift, changes nothing.</summary>
    public sealed class Hud : MonoBehaviour
    {
        const float EventTime = 3.4f, SlowEvery = 0.2f;
        static readonly Dictionary<DriverAction, Icon> ActionIcons = new Dictionary<DriverAction, Icon>
        {
            { DriverAction.Door, Icon.Door }, { DriverAction.Engine, Icon.Engine }, { DriverAction.Reverse, Icon.Reverse }, { DriverAction.Inspect, Icon.Inspect },
            { DriverAction.Refuel, Icon.Fuel }, { DriverAction.Repair, Icon.Wrench }, { DriverAction.Rescue, Icon.Fuel }, { DriverAction.FinishRit, Icon.Flag },
            { DriverAction.DriveOn, Icon.Go }, { DriverAction.PayDamage, Icon.Pay }, { DriverAction.RefusePay, Icon.Refuse }, { DriverAction.Sorry, Icon.Sorry }
        };

        Shift shift;
        TouchRouter router;
        HudLayout layout;
        MapPicture picture;
        RectTransform root;
        MapView map;
        readonly Dictionary<Control, RoundControl> controls = new Dictionary<Control, RoundControl>();
        readonly List<Image> stopDots = new List<Image>();
        Text clock, revenue, here, title, detail, speed, gear, redLight;
        readonly Text[] barNames = new Text[HudState.BarCount], barValues = new Text[HudState.BarCount];
        readonly Image[] barFills = new Image[HudState.BarCount];
        readonly HudBar[] bars = new HudBar[HudState.BarCount];
        Text station;
        Image progress, traveller, face;
        float slow, eventLeft;
        ShiftEvent shown;
        CameraRig rig;

        /// <summary>What Action1 to Action3 do right now.</summary>
        public List<DriverAction> Actions { get; private set; } = new List<DriverAction>();
        public bool Visible { set { if (root != null) root.gameObject.SetActive(value); } }

        public void Build(RectTransform parent, HudLayout l, TouchRouter touches, MapPicture mapPicture, CameraRig cameraRig)
        {
            layout = l;
            router = touches;
            picture = mapPicture;
            rig = cameraRig;
            if (root != null) Destroy(root.gameObject);
            controls.Clear();
            stopDots.Clear();
            map = null;
            root = UiKit.Fill("Hud", parent);
            UiKit.EdgeShade("Top shade", root, l.Sideways ? 260f : 420f, true, 0.62f);
            UiKit.EdgeShade("Bottom shade", root, l.Sideways ? 170f : 330f, false, 0.32f);

            Label(new DpRect(17, 9, 40, 20), 18, UiKit.Citrus, true).text = "03";
            Label(new DpRect(46, 14, 240, 14), 10, UiKit.Ivory, true).text = "BARANANGSIANG → BUBULAK";
            clock = Label(new DpRect(17, 33, 60, 18), 14, UiKit.Amber, true);
            revenue = Label(new DpRect(66, 35, 110, 16), 12, UiKit.Ivory, true);
            redLight = Label(new DpRect(150, 37, 130, 12), 9, UiKit.Red);

            // line of the route with the real stops of this segment
            Image line = UiKit.Picture("Route", root, null, new Color(UiKit.Ivory.r, UiKit.Ivory.g, UiKit.Ivory.b, 0.45f));
            UiKit.Place(line.rectTransform, new DpRect(20, 60, 270, 1.5f));
            progress = UiKit.Picture("Done", root, null, UiKit.Citrus);
            UiKit.Place(progress.rectTransform, new DpRect(20, 59.5f, 0, 2.5f));
            traveller = UiKit.Picture("Angkot", root, UiKit.Ring, UiKit.Ivory);
            here = Label(new DpRect(17, 68, 280, 11), 8, UiKit.Citrus);

            title = Label(new DpRect(17, 84, 280, 16), 12, UiKit.Citrus, true);
            detail = Label(new DpRect(17, 100, 280, 12), 9, UiKit.Ivory);
            for (int i = 0; i < HudState.BarCount; i++)
            {
                DpRect r = BarRect(i);
                barNames[i] = Label(new DpRect(r.X, r.Y - 12f, r.W, 10), 8, UiKit.Ivory, true);
                barValues[i] = Label(new DpRect(r.X, r.Y - 12f, r.W, 10), 8, UiKit.Ivory, true, TextAnchor.UpperRight);
                UiKit.Bar("Bar", root, r, new Color(UiKit.Ivory.r, UiKit.Ivory.g, UiKit.Ivory.b, 0.28f));
                barFills[i] = UiKit.Bar("Level", root, r, UiKit.Citrus);
            }
            DpRect calm = BarRect(1);
            face = UiKit.Picture("Mood", root, UiKit.IconSprite(Icon.Calm), UiKit.Ivory);
            UiKit.Place(face.rectTransform, new DpRect(calm.X + 46f, calm.Y - 13.5f, 12, 12));
            station = Label(new DpRect(17, 184, 290, 11), 9, UiKit.Amber);

            Round(Control.Pause, Icon.Pause, "");
            Round(Control.Camera, Icon.Camera, "POV");
            Round(Control.Steer, Icon.Steer, "", true);
            Round(Control.SignalLeft, Icon.Left, "SEIN KIRI");
            Round(Control.SignalRight, Icon.Right, "SEIN KANAN");
            Round(Control.Gas, Icon.Gas, "", true);
            Round(Control.Brake, Icon.Brake, "", true);
            Round(Control.Horn, Icon.Horn, "KLAKSON");
            Round(Control.Mirror, Icon.Mirror, "CEK SPION");
            foreach (Control c in new[] { Control.Action1, Control.Action2, Control.Action3 }) Round(c, Icon.Door, "");
            speed = Label(new DpRect(l.SpeedX - 30f, l.Height - 62, 60, 26), 22, UiKit.Ivory, true, TextAnchor.UpperCenter);
            gear = Label(new DpRect(l.SpeedX - 40f, l.Height - 34, 80, 11), 8, UiKit.Ivory, false, TextAnchor.UpperCenter);
        }

        Text Label(DpRect r, float size, Color color, bool bold = false, TextAnchor align = TextAnchor.UpperLeft) { return UiKit.Label("Text", root, r, size, color, bold, align); }
        void Round(Control c, Icon icon, string caption, bool bare = false) { controls.Add(c, new RoundControl(root, c.ToString(), layout[c], icon, caption, bare)); }

        public void Show(Shift s)
        {
            shift = s;
            if (map == null)
            {
                map = new MapView(root, picture, s.Map, layout[Control.Map], 92f);
                Image ring = UiKit.Picture("Map ring", root, UiKit.Ring, new Color(UiKit.Ivory.r, UiKit.Ivory.g, UiKit.Ivory.b, 0.6f));
                UiKit.Place(ring.rectTransform, layout[Control.Map]);
                foreach (StopZone stop in s.Map.stops)
                {
                    if (!stop.Boarding && stop.Kind != StopKind.Fuel) continue;
                    Image dot = UiKit.Picture("Stop " + stop.id, root, UiKit.Disc, stop.Kind == StopKind.Fuel ? UiKit.Amber : UiKit.Ivory);
                    UiKit.Place(dot.rectTransform, new DpRect(RouteX(s.Map.Progress(stop.z)) - 2f, 58.7f, 4, 4));
                    stopDots.Add(dot);
                }
            }
            slow = eventLeft = 0f;
        }

        /// <summary>Two columns of three under the goal.</summary>
        static DpRect BarRect(int i) { return new DpRect(17f + i % 2 * 120f, 130f + i / 2 * 19f, 106f, 4f); }

        static float RouteX(float share) { return 20f + 270f * Mathf.Clamp01(share); }

        public void Announce(ShiftEvent e)
        {
            shown = e;
            eventLeft = EventTime;
            slow = 0f;
        }

        void Update()
        {
            if (shift == null) return;
            DriverInput input = router.Input;
            controls[Control.Steer].Set(router.Held(Control.Steer));
            controls[Control.Steer].Turn(-input.Steer * 75f);
            controls[Control.Gas].Set(input.Gas > 0f);
            controls[Control.Brake].Set(input.Brake > 0f, UiKit.Red);
            controls[Control.SignalLeft].Set(shift.Signals.Lit && shift.Signals.State == TurnSignal.Left);
            controls[Control.SignalRight].Set(shift.Signals.Lit && shift.Signals.State == TurnSignal.Right);
            controls[Control.Horn].Set(shift.LastHornAgo < 0.35f, UiKit.Amber);
            controls[Control.Mirror].Set(shift.MirrorChecked);
            controls[Control.Pause].Set(router.Held(Control.Pause));
            controls[Control.Camera].Set(router.Held(Control.Camera));
            for (int i = 0; i < 3; i++)
            {
                bool reverseIn = i < Actions.Count && Actions[i] == DriverAction.Reverse && shift.Car.Reverse;
                controls[Control.Action1 + i].Set(reverseIn || router.Held(Control.Action1 + i));
            }
            map.Refresh(shift);
            float x = RouteX(shift.RouteProgress);
            UiKit.Place(progress.rectTransform, new DpRect(20, 59.5f, x - 20f, 2.5f));
            UiKit.Place(traveller.rectTransform, new DpRect(x - 5f, 55.7f, 10, 10));

            eventLeft -= Time.unscaledDeltaTime;
            slow -= Time.unscaledDeltaTime;
            if (slow > 0f) return;
            slow = SlowEvery;
            Texts();
            Buttons();
        }

        void Texts()
        {
            clock.text = shift.Clock.Text;
            revenue.text = Shift.Money(shift.Ledger.Revenue);
            here.text = HudState.Place(shift).ToUpperInvariant() + ", RIT " + shift.Rit;
            Tone tone;
            string goal = HudState.Goal(shift, out tone);
            bool news = eventLeft > 0f;
            title.text = news ? shown.Text : goal;
            title.color = news ? UiKit.ToneColor(shown.Tone) : tone == Tone.Info ? UiKit.Citrus : UiKit.ToneColor(tone);
            detail.text = news ? shown.Detail : "Setoran " + HudState.Setoran(shift);
            HudState.Bars(shift, bars);
            for (int i = 0; i < bars.Length; i++)
            {
                DpRect r = BarRect(i);
                barNames[i].text = bars[i].Name;
                barValues[i].text = bars[i].Value;
                barFills[i].enabled = bars[i].Share > 0f;
                barFills[i].color = UiKit.ToneColor(bars[i].Tone);
                // never shorter than its own rounded ends
                UiKit.Place(barFills[i].rectTransform, new DpRect(r.X, r.Y, Mathf.Max(r.H, r.W * bars[i].Share), r.H));
            }
            MapSignal light = shift.Map.SignalAhead(shift.Car.Z, 60f);
            redLight.text = light != null && shift.Lights.Main(light) == Light.Red ? "Hijau dalam " + shift.Lights.RedLeft(light).ToString("0") + " dtk" : "";
            face.enabled = shift.Passengers.OnBoard > 0;
            face.sprite = UiKit.IconSprite(Icon.Happy + (int)HudState.Mood(shift, out tone));
            face.color = UiKit.ToneColor(tone);
            speed.text = HudState.Speed(shift);
            speed.color = UiKit.ToneColor(HudState.SpeedTone(shift));
            gear.text = shift.Car.Reverse ? "km/jam, MUNDUR" : shift.EngineOn ? "batas " + shift.SpeedLimit : "MESIN MATI";

            // one line on the road, the whole list is on the map page
            station.text = "";
            if (shift.Fuel.Low && shift.Phase == ShiftPhase.Driving)
                foreach (StationOption o in shift.FuelOptions())
                    if (o.Station.Modeled)
                    {
                        station.text = Station(o);
                        station.color = o.Reachable ? UiKit.Citrus : UiKit.Amber;
                    }
        }

        public static string Station(StationOption o)
        {
            if (o.Km < 0f) return o.Station.name + ", sudah terlewat";
            return o.Station.name + ", " + o.Km.ToString("0.0").Replace('.', ',') + " km, " + (!o.Station.Modeled ? "di seberang jalan" : o.Reachable ? "bisa dituju" : "cadangan tipis");
        }

        void Buttons()
        {
            Actions = HudState.Actions(shift);
            for (int i = 0; i < 3; i++)
            {
                Control c = Control.Action1 + i;
                bool on = i < Actions.Count;
                controls[c].Visible = on;
                router.Show(c, on);
                if (!on) continue;
                controls[c].Change(Actions[i] == DriverAction.Inspect && shift.CanStepOut ? Icon.Walk : ActionIcons[Actions[i]], HudState.Label(Actions[i], shift).ToUpperInvariant());
            }
            controls[Control.Camera].Change(Icon.Camera, rig.View == CameraView.Driver ? "POV" : "BELAKANG");
        }
    }
}
