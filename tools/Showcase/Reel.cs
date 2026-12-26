#if TOOLS
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace Angkot3D
{
    /// <summary>
    /// Films takes of the running game for the reel, picture by picture, at 24 pictures a second:
    ///   Reel=1 dotnet build godot; godot --path godot --resolution 720x1560 --fixed-fps 24 -- reel=trip t=203.5 out=/tmp/a frames=0-95 does="24 mirror;40 look 60"
    /// reel= garage | trip. frames= the pictures that are drawn and kept, the others only pass. every= keeps one of so many (draft).
    /// Built into the editor build only with the property Reel, see the project file of the game.
    /// </summary>
    public sealed partial class Game
    {
        const float StatusBar = 30f;
        Director director;
        List<int[]> wanted = new List<int[]>();
        readonly List<string[]> does = new List<string[]>();
        int picture = -1, last, every;
        float turnTo;
        string folder;
        readonly List<string> sounds = new List<string>();
        bool filming;

        /// <summary>The top of the window belongs to the status bar and the camera hole of the phone.</summary>
        partial void Notch(ref Rect2 whole)
        {
            // held sideways the game has the whole screen
            if (whole.Size.X > whole.Size.Y) return;
            float bar = StatusBar * whole.Size.X / 360f;
            whole = new Rect2(0f, bar, whole.Size.X, whole.Size.Y - bar);
        }

        partial void Film()
        {
            folder = wish["out"];
            every = (int)Number("every", 1f);
            foreach (string part in wish["frames"].Split(','))
            {
                string[] ends = part.Split('-');
                wanted.Add(new[] { int.Parse(ends[0]), int.Parse(ends[1]) });
            }
            last = wanted.Max(w => w[1]);
            if (wish.TryGetValue("does", out string list) && list.Length > 0) foreach (string one in list.Split(';')) does.Add(one.Trim().Split(' '));
            settings = new Settings { quality = (Quality)Number("quality", 1f), noVibration = true };
            pages.Settings = settings;
            Shift s = Director.Begin(GameData.Rules(), GameData.Map(), GameData.Stations(), GameData.Holidays(), (uint)Number("seed", 3f), (int)Number("level", 5f));
            Use(s);
            pages.Close();
            if (wish["reel"] == "garage") pages.Home();
            else
            {
                director = new Director(s, layout, router, roadside: wish.ContainsKey("roadside"));
                float from = Number("t", 0f), said = -99f;
                while (director.Time < from)
                {
                    HeadlessPhysics.Step(s, director.Step());
                    ShiftEvent e;
                    while (s.TryNextEvent(out e))
                    {
                        hud.Announce(e);
                        said = director.Time;
                    }
                }
                hud.Refresh(s, director.Time - said);
                Autopilot = now => director.Step();
                lastImpact = s.LastImpactAgo;
                opened = s.Day + "/" + s.Rit;
                angkot.Jump();
                traffic.Step(s.Traffic);
                street.Show(s.Car.Z, true);
                FollowSky();
                rig.Follow(s, wish.ContainsKey("rear") ? CameraView.Rear : CameraView.Driver);
                running = true;
            }
            // without a graphics card: what the picture can do without is a matter of hours
            atmosphere.Shadows = Number("shadows", 1f) > 0f;
            angkot.Mirrors = Number("mirrors", 1f) > 0f;
            GetViewport().Msaa3D = Number("msaa", 1f) > 0f ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled;
            GetViewport().ScreenSpaceAA = Number("msaa", 1f) > 0f ? Viewport.ScreenSpaceAAEnum.Disabled : Viewport.ScreenSpaceAAEnum.Fxaa;
            GetViewport().Scaling3DScale = Number("scale", GetViewport().Scaling3DScale);
            KeepLeavesGreen();
            System.IO.Directory.CreateDirectory(folder);
            RenderingServer.Singleton.Connect(RenderingServer.SignalName.FramePostDraw, Callable.From(Keep));
            filming = true;
            GD.Print("FILM at " + Time.GetTicksMsec() + " ms z=" + s.Car.Z.ToString("0"));
        }

        /// <summary>The software renderer turns cut-out leaves black as soon as their own shader is compiled; with a depth pass first it does not.</summary>
        void KeepLeavesGreen()
        {
            foreach (MultiMeshInstance3D m in street.GetChildren().OfType<MultiMeshInstance3D>())
                for (int i = 0; i < m.Multimesh.Mesh.GetSurfaceCount(); i++)
                    if ((m.MaterialOverride ?? m.Multimesh.Mesh.SurfaceGetMaterial(i)) is StandardMaterial3D s && s.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor) s.Transparency = BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass;
        }

        string PictureFile(int n) { return folder + "/" + n.ToString("0000") + ".png"; }

        /// <summary>A picture that is there already is not drawn again, so an interrupted take can go on.</summary>
        bool Wanted(int n) { return wanted.Any(w => n >= w[0] && n <= w[1] && (n - w[0]) % every == 0) && !System.IO.File.Exists(PictureFile(n)); }

        /// <summary>Called at the end of every _Process: what is on the stage now is picture number n.</summary>
        partial void Filmed()
        {
            if (!filming) return;
            picture++;
            // what the engine sounds like in this picture, for reel.py
            sounds.Add(string.Format(CultureInfo.InvariantCulture, "{0} {1:0.0} {2:0.000} {3} {4}", picture, note.Rpm, note.Load, running ? 1 : 0, rig.View == CameraView.Driver && !Shift.DriverOut ? 1 : 0));
            if (picture > last) System.IO.File.WriteAllLines(folder + "/engine.txt", sounds);
            if (picture > last)
            {
                GD.Print("FILMED " + folder + " at " + Time.GetTicksMsec() + " ms");
                OS.Kill(OS.GetProcessId());
                return;
            }
            // what the hands do in the next picture
            lookSpeed = Mathf.Abs(turnTo - rig.Head.Yaw) > 2f && turnTo != 0f ? Mathf.Clamp((turnTo - rig.Head.Yaw) / 30f, -0.5f, 0.5f) : turnTo != 0f ? 0.0001f : 0f;
            foreach (string[] d in does.Where(d => int.Parse(d[0]) == picture)) Do(d);
            // the picture after a pause is drawn twice: mirrors and shadows are one picture behind
            RenderingServer.RenderLoopEnabled = Wanted(picture) || Wanted(picture + 1) && every == 1 || every > 1 && Wanted(picture + 1);
        }

        void Do(string[] d)
        {
            float N(int i) { return float.Parse(d[i], CultureInfo.InvariantCulture); }
            switch (d[1])
            {
                case "mirror": director.Mirror(); break;
                case "horn": director.Horn(); break;
                case "camera": rig.Toggle(); break;
                case "look": turnTo = N(2); break;
                case "down": pages.Touch(TouchPhaseKind.Down, N(2), N(3)); break;
                case "move": pages.Touch(TouchPhaseKind.Move, N(2), N(3)); break;
                case "up": pages.Touch(TouchPhaseKind.Up, N(2), N(3)); break;
                default: throw new ArgumentException(d[1]);
            }
        }

        void Keep()
        {
            if (picture < 0 || !Wanted(picture)) return;
            GetViewport().GetTexture().GetImage().SavePng(PictureFile(picture));
            GD.Print("PICTURE " + picture + " at " + Time.GetTicksMsec() + " ms");
        }
    }
}
#endif
