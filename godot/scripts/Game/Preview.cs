#if TOOLS
using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;

namespace Angkot3D
{
    /// <summary>
    /// Pictures of the running game for a check on a computer without a phone:
    ///   godot --path godot --resolution 1080x2340 -- shot=/tmp/a.png z=2700 kmh=30 seconds=3 view=rear
    /// Also: x=, night=0..1, look=degrees, mirror, weather=rain, page=menu|pause|map|fuel, entry=0..12, entries=0,1,2, flat (no street), quality=0..2, taps=x:y;x:y:hold in dp, input=gas,brake,left,right, seed=, stats.
    /// It is compiled only for the editor build, never into the app.
    /// </summary>
    public sealed partial class Game
    {
        readonly Dictionary<string, string> wish = new Dictionary<string, string>();
        float shotIn = -1f;
        int still;

        float Number(string key, float other) { return wish.TryGetValue(key, out string v) ? float.Parse(v, CultureInfo.InvariantCulture) : other; }

        partial void Prepared()
        {
            foreach (string a in OS.GetCmdlineUserArgs())
            {
                string[] pair = a.Split('=', 2);
                wish[pair[0]] = pair.Length > 1 ? pair[1] : "";
            }
            if (!wish.ContainsKey("shot") && !wish.ContainsKey("stats")) return;
            wish.TryGetValue("shot", out string file);
            wish["base"] = file ?? "";
            shotIn = Number("seconds", 2f);
            settings = new Settings { rearCamera = wish.TryGetValue("view", out string v) && v == "rear", leftHanded = wish.ContainsKey("lefty"), quality = (Quality)Number("quality", 1f) };
            pages.Settings = settings;
            Shift s = Fresh((uint)Number("seed", 7f), wish.ContainsKey("weather") ? Weather.Rain : Weather.Clear);
            s.Clock.Advance(Number("later", 0f));
            s.Car.Place(Number("x", s.Car.X), Number("z", s.Car.Z), 0f);
            s.Car.Speed = Number("kmh", 0f) / 3.6f;
            float wanted = s.Car.Speed;
            string input = wish.TryGetValue("input", out string w) ? w : "";
            if (!wish.ContainsKey("taps")) Autopilot = now => new DriverInput(input.Contains("left") ? -1f : input.Contains("right") ? 1f : 0f, input.Contains("gas") || now.Car.Speed < wanted ? 1f : 0f, input.Contains("brake") ? 1f : 0f);
            // fill the road before the picture, and see what the rules cost
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Traffic(s, 200);
            GD.Print("RULES " + (watch.Elapsed.TotalMilliseconds / 200).ToString("0.00") + " ms per step");
            Traffic(s, (int)(Number("before", 0f) * 50f));
            Use(s);
            pages.Close();
            string page = wish.TryGetValue("page", out string p) ? p : "";
            if (page == "menu") pages.Jump((int)Number("entry", 0f));
            else if (page == "pause") pages.Pause();
            else if (page == "map") pages.Map();
            else if (page == "fuel") pages.Fuel();
            else Resume();
            if (wish.ContainsKey("flat")) Flat();
        }

        static void Traffic(Shift s, int steps) { for (int i = 0; i < steps; i++) s.Step(Shift.FixedStep, new DriverInput(0f, 0f, 1f)); }

        partial void Drawn()
        {
            if (shotIn < 0f) return;
            if (wish.TryGetValue("taps", out string list) && list.Length > 0)
            {
                string[] left = list.Split(';', 2);
                wish["taps"] = left.Length > 1 ? left[1] : "";
                string[] at = left[0].Split(':');
                Vector2 pixel = screen.Pen.At(float.Parse(at[0], CultureInfo.InvariantCulture), float.Parse(at[1], CultureInfo.InvariantCulture));
                bool hold = at.Length > 2;
                Input.ParseInputEvent(new InputEventScreenTouch { Index = hold ? 1 : 0, Position = pixel, Pressed = true });
                if (!hold) Input.ParseInputEvent(new InputEventScreenTouch { Index = 0, Position = pixel, Pressed = false });
                GD.Print("TAP " + left[0]);
                return;
            }
            if (wish.ContainsKey("slow")) GD.Print("picture at " + Time.GetTicksMsec() + " ms");
            shotIn -= (float)GetProcessDeltaTime();
            lookSpeed = wish.ContainsKey("look") && Mathf.Abs(rig.Head.Yaw - Number("look", 0f)) > 3f ? Math.Sign(Number("look", 0f) - rig.Head.Yaw) : 0f;
            if (wish.ContainsKey("mirror") && shotIn < 0.8f && Shift.MirrorAgo > 3f) Shift.CheckMirrors();
            if (shotIn >= 0f) return;
            // two more pictures, so that everything is on the screen
            shotIn = 0f;
            if (++still < 3) return;
            shotIn = -1f;
            Finish();
        }

        /// <summary>entries=0,1,2 takes one picture of each page of the menu: a.png, a1.png, a2.png.</summary>
        bool NextPage()
        {
            if (!wish.TryGetValue("entries", out string list) || list.Length == 0) return false;
            string[] left = list.Split(',', 2);
            wish["entries"] = left.Length > 1 ? left[1] : "";
            pages.Jump(int.Parse(left[0]));
            wish["shot"] = wish["base"].Replace(".png", left[0] + ".png");
            shotIn = 0.25f;
            garage.Snap();
            if (wish.ContainsKey("flat")) Flat();
            still = 0;
            return true;
        }

        /// <summary>The pages lie over a dark street, and only their text is checked.</summary>
        void Flat()
        {
            GetViewport().Disable3D = true;
            angkot.Mirrors = false;
        }

        async void Finish()
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (wish.TryGetValue("shot", out string path)) GetViewport().GetTexture().GetImage().SavePng(path);
            if (NextPage()) return;
            Rid view = GetViewport().GetViewportRid();
            GD.Print("SHOT running=" + running + " kmh=" + (Shift.Car.Speed * 3.6f).ToString("0") + " z=" + Shift.Car.Z.ToString("0") + " draws=" + RenderingServer.ViewportGetRenderInfo(view, RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.DrawCallsInFrame)
                + " shadow draws=" + RenderingServer.ViewportGetRenderInfo(view, RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.DrawCallsInFrame)
                + " tris=" + RenderingServer.ViewportGetRenderInfo(view, RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.PrimitivesInFrame)
                + " video=" + Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576 + "MB cars=" + Shift.Traffic.Cars.Count + " script=" + (Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000).ToString("0.0") + "ms");
            OS.Kill(OS.GetProcessId());                 // see Leave() in Game.cs
        }
    }
}
#endif
