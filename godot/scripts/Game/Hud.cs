using System.Collections.Generic;
using Godot;

namespace Angkot3D
{
    /// <summary>The driving display: floating text on top, round controls below. Reads the shift, changes nothing.</summary>
    public sealed class Hud
    {
        const float EventTime = 3.4f, Small = 0.82f, Button = 0.74f;
        static readonly Dictionary<DriverAction, Icon> ActionIcons = new Dictionary<DriverAction, Icon>
        {
            { DriverAction.Door, Icon.Door }, { DriverAction.Engine, Icon.Engine }, { DriverAction.Reverse, Icon.Reverse }, { DriverAction.Inspect, Icon.Inspect },
            { DriverAction.Refuel, Icon.Fuel }, { DriverAction.Repair, Icon.Wrench }, { DriverAction.Rescue, Icon.Fuel }, { DriverAction.FinishRit, Icon.Flag },
            { DriverAction.DriveOn, Icon.Go }, { DriverAction.PayDamage, Icon.Pay }, { DriverAction.RefusePay, Icon.Refuse }, { DriverAction.Sorry, Icon.Sorry }, { DriverAction.Call, Icon.Call }
        };

        readonly HudBar[] bars = new HudBar[HudState.BarCount];
        readonly MapPicture picture;
        HudLayout layout;
        TouchRouter router;
        ShiftEvent news;
        float newsLeft;

        /// <summary>What Action1 to Action3 do right now.</summary>
        public List<DriverAction> Actions { get; private set; } = new List<DriverAction>();

        public Hud(MapPicture picture) { this.picture = picture; }

        public void Use(HudLayout l, TouchRouter touches)
        {
            layout = l;
            router = touches;
        }

        public void Announce(ShiftEvent e)
        {
            news = e;
            newsLeft = EventTime;
        }

        /// <summary>Every picture, also when nothing is drawn yet: decides which actions can be touched.</summary>
        public void Refresh(Shift shift, float dt)
        {
            newsLeft -= dt;
            Actions = HudState.Actions(shift);
            for (int i = 0; i < 3; i++) router.Show(Control.Action1 + i, i < Actions.Count);
        }

        public void Quiet() { newsLeft = 0f; }

        /// <summary>The top block runs from margin to margin; sideways the small map has the corner.</summary>
        const float Margin = 17f, Gap = 13f;
        float End { get { return (layout.Sideways ? layout[Control.Map].X - 10f : layout.Across - 14f) / Small; } }
        float RouteX(float share) { return Margin + 3f + (End - Margin - 6f) * Mathf.Clamp(share, 0f, 1f); }

        public void Draw(Pen pen, Shift shift, CameraView view)
        {
            pen.EdgeShade(layout.Sideways ? 170f : 230f, true, 0.50f);
            pen.EdgeShade(layout.Sideways ? 120f : 240f, false, 0.24f);
            pen.Shade = 0.2f;
            Countdown(pen, shift);
            // the figures are for a glance, the street is what the player looks at
            float whole = pen.Scale;
            pen.Scale = whole * Small;
            Top(pen, shift);
            pen.Scale = whole;
            picture.Window(pen, shift, layout[Control.Map]);
            Controls(pen, shift, view);
            float x = layout.SpeedX;
            pen.Text(HudState.Speed(shift), x - 30f, layout.Height - 62f, 22f, Pen.Of(HudState.SpeedTone(shift)), true, Align.Center, 60f);
            pen.Text(shift.Car.Reverse ? "km/jam, MUNDUR" : shift.EngineOn ? "batas " + shift.SpeedLimit : "MESIN MATI", x - 40f, layout.Height - 34f, 8f, Pen.Ivory, false, Align.Center, 80f);
            pen.Shade = 0f;
        }

        /// <summary>What is left of this section, large at the top in the middle. In the last half minute it beats once a second.</summary>
        void Countdown(Pen pen, Shift shift)
        {
            float middle = layout.Across / 2f, left = shift.TimeLeft, beat = left < 30f && left > -3f ? 1f - (left - Mathf.Floor(left)) : 1f, size = 25f + 6f * (1f - Mathf.Min(1f, beat * 3f));
            Tone tone = HudState.CountdownTone(shift);
            pen.Display(HudState.Countdown(shift), middle - 60f, 20f - size * 0.62f, size, Pen.Of(tone), true, Align.Center, 120f);
            pen.Text(left < 0f ? "TELAT KE " + shift.SectionGoal.ToUpperInvariant() : "TAHAP " + shift.TripSection + " KE " + shift.SectionGoal.ToUpperInvariant(), middle - 90f, 38f, 7.5f, tone == Tone.Info ? Pen.Ivory : Pen.Of(tone), true, Align.Center, 180f);
        }

        void Top(Pen pen, Shift shift)
        {
            pen.Text(shift.Map.routeId, 17f, 5f, 18f, Pen.Citrus, true);
            pen.Text("KE " + shift.Map.call.ToUpperInvariant(), 46f, 13f, 8f, Pen.Ivory, true);
            pen.Text(shift.Clock.Text, 17f, 29f, 14f, Pen.Amber, true);
            MapSignal light = shift.Map.SignalAhead(shift.Car.Z, 60f);
            if (light != null && shift.Lights.Main(light) == Light.Red) pen.Text("Hijau dalam " + shift.Lights.RedLeft(light).ToString("0") + " dtk", 17f, 46f, 9f, Pen.Red);

            // line of the route with the real stops
            float x = RouteX(shift.RouteProgress);
            pen.Bar(new DpRect(20f, 65f, End - 23f, 1.5f), Pen.Fade(Pen.Ivory, 0.45f));
            if (x > 21f) pen.Bar(new DpRect(20f, 64.5f, x - 20f, 2.5f), Pen.Citrus);
            foreach (StopZone stop in shift.Map.stops)
                if (stop.Boarding || stop.Kind == StopKind.Fuel) pen.Disc(RouteX(shift.Map.Progress(stop.z)), 65.7f, 2f, stop.Kind == StopKind.Fuel ? Pen.Amber : Pen.Ivory);
            pen.Ring(x, 65.7f, 5f, Pen.Ivory, 1.2f);
            pen.Text(HudState.Place(shift).ToUpperInvariant() + ", RIT " + shift.Rit + ", LEVEL " + shift.Level.Number, 17f, 70.5f, 7.5f, Pen.Citrus);

            Tone tone;
            string goal = HudState.Goal(shift, out tone);
            bool fresh = newsLeft > 0f;
            pen.Text(fresh ? news.Text : goal, 17f, 81f, 12f, fresh ? Pen.Of(news.Tone) : tone == Tone.Info ? Pen.Citrus : Pen.Of(tone), true);
            pen.Text(fresh ? news.Detail : "Setoran " + HudState.Setoran(shift), 17f, 98f, 9f, Pen.Ivory);

            HudState.Bars(shift, bars);
            // one grid of four over the whole width: the state of the angkot above, the money and the rivals below
            float column = (End - Margin + Gap) / 4f;
            for (int i = 0; i < bars.Length; i++)
            {
                var r = new DpRect(Margin + i % 4 * column, 130f + i / 4 * 21f, column - Gap, 4f);
                pen.Text(bars[i].Name, r.X, r.Y - 13f, 8f, Pen.Ivory, true);
                pen.Text(bars[i].Value, r.X, r.Y - 13f, 8f, Pen.Ivory, true, Align.Right, r.W);
                pen.Track(r);
                // never shorter than its own rounded ends
                if (bars[i].Share > 0f) pen.Bar(new DpRect(r.X, r.Y, Mathf.Max(r.H, r.W * bars[i].Share), r.H), Pen.Of(bars[i].Tone));
                if (i == 1 && shift.Passengers.OnBoard > 0)
                {
                    Feeling mood = HudState.Mood(shift, out tone);
                    pen.Picture(Icon.Happy + (int)mood, r.X + 53f, r.Y - 7.5f, 12f, Pen.Of(tone));
                }
            }

            Rivalry(pen, shift, new DpRect(Margin + 2f * column, 151f, 2f * column - Gap, 4f));

            // one line on the road, the whole list is on the map page
            if (!shift.Fuel.Low || shift.Phase != ShiftPhase.Driving) return;
            foreach (StationOption o in shift.FuelOptions())
                if (o.Station.Modeled) pen.Text(Station(o), 17f, 159f, 9f, o.Reachable ? Pen.Citrus : Pen.Amber);
        }

        /// <summary>One bar shared by everybody who got on along the route: citrus is yours, amber went to the other drivers.</summary>
        public static void Rivalry(Pen pen, Shift shift, DpRect r)
        {
            int all = shift.Taken + shift.RivalTaken;
            pen.Text("Anda dapat " + shift.Taken, r.X, r.Y - 13f, 8f, Pen.Ivory, true);
            pen.Text("Sopir lain dapat " + shift.RivalTaken, r.X, r.Y - 13f, 8f, Pen.Ivory, true, Align.Right, r.W);
            pen.Track(r);
            if (all == 0) return;
            float mine = r.W * shift.Taken / all;
            if (shift.RivalTaken > 0) pen.Bar(new DpRect(r.X, r.Y, r.W, r.H), Pen.Amber);
            if (shift.Taken > 0) pen.Bar(new DpRect(r.X, r.Y, Mathf.Max(r.H, mine), r.H), Pen.Citrus);
        }

        public static string Station(StationOption o)
        {
            if (o.Km < 0f) return o.Station.name + ", sudah terlewat";
            return o.Station.name + ", " + o.Km.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " km, " + (!o.Station.Modeled ? "di seberang jalan" : o.Reachable ? "bisa dituju" : "cadangan tipis");
        }

        void Controls(Pen pen, Shift shift, CameraView view)
        {
            DriverInput input = router.Input;
            bool lit = shift.Signals.Lit;
            Bare(pen, Control.Steer, Icon.Steer, router.Held(Control.Steer), Pen.Citrus, input.Steer * 75f);
            Bare(pen, Control.Gas, Icon.Gas, input.Gas > 0f, Pen.Citrus);
            Bare(pen, Control.Brake, Icon.Brake, input.Brake > 0f, Pen.Red);
            Round(pen, Control.SignalLeft, Icon.Left, "SEIN KIRI", lit && shift.Signals.State == TurnSignal.Left, Pen.Citrus);
            Round(pen, Control.SignalRight, Icon.Right, "SEIN KANAN", lit && shift.Signals.State == TurnSignal.Right, Pen.Citrus);
            Round(pen, Control.Horn, Icon.Horn, "KLAKSON", shift.LastHornAgo < 0.35f, Pen.Amber);
            Round(pen, Control.Mirror, Icon.Mirror, "CEK SPION", shift.MirrorChecked, Pen.Citrus);
            Round(pen, Control.Pause, Icon.Pause, "", router.Held(Control.Pause), Pen.Citrus);
            Round(pen, Control.Camera, Icon.Camera, view == CameraView.Driver ? "POV" : "BELAKANG", router.Held(Control.Camera), Pen.Citrus);
            for (int i = 0; i < Actions.Count && i < 3; i++)
            {
                DriverAction a = Actions[i];
                bool on = a == DriverAction.Reverse && shift.Car.Reverse || a == DriverAction.Call && shift.Calling || router.Held(Control.Action1 + i);
                Round(pen, Control.Action1 + i, a == DriverAction.Inspect && shift.CanStepOut ? Icon.Walk : ActionIcons[a], HudState.Label(a, shift).ToUpperInvariant(), on, Pen.Citrus);
            }
        }

        /// <summary>Steering wheel and pedals: the picture itself is the control, without a circle or a caption.</summary>
        void Bare(Pen pen, Control c, Icon icon, bool active, Color accent, float degrees = 0f)
        {
            DpRect r = layout[c];
            // a pedal goes down under the foot
            float size = r.W * 0.82f * (active && icon != Icon.Steer ? 0.92f : 1f);
            // a soft dark copy underneath keeps the picture readable on a bright road
            pen.Picture(icon, r.CenterX, r.CenterY + 0.6f, size * 1.05f, Pen.Fade(Pen.Graphite, 0.42f), degrees);
            pen.Picture(icon, r.CenterX, r.CenterY, size, Pen.Fade(active ? accent : Pen.Ivory, active ? 1f : 0.88f), degrees);
        }

        /// <summary>Round see-through control with a thin ring. The finger may land a little outside it.</summary>
        void Round(Pen pen, Control control, Icon icon, string caption, bool active, Color accent)
        {
            DpRect r = layout[control];
            Color c = active ? accent : Pen.Ivory;
            float w = r.W * Button;
            pen.Disc(r.CenterX, r.CenterY, w / 2f, active ? Pen.Fade(c, 0.66f) : Pen.Fade(Pen.Charcoal, 0.22f));
            pen.Ring(r.CenterX, r.CenterY, w / 2f, Pen.Fade(c, active ? 1f : 0.5f), 0.8f);
            pen.Picture(icon, r.CenterX, r.CenterY, w * 0.52f, active ? Pen.Graphite : c);
            pen.Text(caption, r.X - 20f, r.CenterY + w / 2f + 1f, 6.5f, Pen.Ivory, false, Align.Center, r.W + 40f);
        }
    }
}
