using System;
using System.Collections.Generic;
using Godot;

namespace Angkot3D
{
    /// <summary>Connects the rules to the scene: input in, movement on, picture out, save on the way.</summary>
    public sealed partial class Game : Node3D
    {
        const float SaveEvery = 20f;

        SaveStore store;
        Settings settings;
        Street street;
        Atmosphere atmosphere;
        AngkotView angkot;
        TrafficView traffic;
        PeopleView people;
        CameraRig rig;
        Garage garage;
        RitScene scene;
        /// <summary>The trip whose first scene has been shown, or that was loaded on the way.</summary>
        string opened = "";
        string tried = "";
        float triedFor;
        Screen screen;
        Hud hud;
        Pages pages;
        HudLayout layout;
        TouchRouter router;
        readonly PhonePose pose = new PhonePose();
        readonly EngineNote note = new EngineNote();
        EngineSound sound;
        Exhaust exhaust;
        Rect2 usedArea;
        float sinceSave, lastImpact, lookSpeed;
        int waited, arrived;
        readonly WarmUp warm = new WarmUp();
        bool running;

        public Shift Shift { get; private set; }
        /// <summary>Set by checks of the picture: replaces the thumbs.</summary>
        public Func<Shift, DriverInput> Autopilot;

        /// <summary>Draws the display or the open page over the street.</summary>
        sealed partial class Screen : Godot.Control
        {
            public Action<Pen> Paint = delegate { };
            public Pen Pen;

            public override void _Ready()
            {
                SetAnchorsPreset(LayoutPreset.FullRect);
                MouseFilter = MouseFilterEnum.Ignore;
                TextureFilter = TextureFilterEnum.LinearWithMipmaps;
                Pen = new Pen(this);
            }

            public override void _Draw() { Paint(Pen); }
        }

        public override void _Ready()
        {
            settings = Settings.Load();
            store = new SaveStore();
            var layer = new CanvasLayer();
            AddChild(layer);
            layer.AddChild(screen = new Screen());
            screen.Paint = PaintLoading;
            // darker corners, under the display
            var lens = new CanvasLayer { Layer = -1 };
            AddChild(lens);
            var corners = new ColorRect { MouseFilter = Godot.Control.MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/lens.gdshader") } };
            lens.AddChild(corners);
            corners.SetAnchorsPreset(Godot.Control.LayoutPreset.FullRect);
        }

        void PaintLoading(Pen pen)
        {
            Vector2 size = GetViewport().GetVisibleRect().Size;
            pen.Scale = HudLayout.Scale(size.X, size.Y);
            pen.Corner = Vector2.Zero;
            pen.Veil(1f);
            pen.Text("Get On The Angkot", 28f, 64f, 20f, Pen.Ivory, true);
            pen.Text("Menyiapkan jalan", 28f, 92f, 10f, Pen.Citrus);
        }

        void Build()
        {
            SaveData saved = store.Read();
            GameData.Route = saved != null && Array.IndexOf(GameData.Routes, saved.route) >= 0 ? saved.route : GameData.Routes[0];
            Asked();
            RouteMap map = GameData.Map();
            var models = new Models();
            AddChild(street = new Street(models, map));
            AddChild(angkot = new AngkotView(models));
            AddChild(traffic = new TrafficView(models));
            AddChild(people = new PeopleView(models, angkot, map));
            AddChild(atmosphere = new Atmosphere(models.Materials, street));
            AddChild(rig = new CameraRig(angkot));
            AddChild(sound = new EngineSound());
            AddChild(exhaust = new Exhaust());
            AddChild(garage = new Garage(models, angkot, map));
            AddChild(scene = new RitScene(models, angkot));

            var picture = new MapPicture(map);
            hud = new Hud(picture);
            pages = new Pages(screen.Pen, picture, settings, () => Shift) { Resume = Resume, GoTo = GoTo, NewGame = () => Use(Fresh()), SettingsChanged = ApplySettings, Stamped = () => { if (!settings.noVibration) Input.VibrateHandheld(120); }, Project = p => rig.UnprojectPosition(p), Tried = name => { tried = name; triedFor = 1.6f; if (name == "Getaran" && !settings.noVibration) Input.VibrateHandheld(80); } };

            Shift start = null;
            if (saved != null)
            {
                try { start = Shift.Load(saved, GameData.Rules(), GameData.Map(), GameData.Stations(), GameData.Holidays()); }
                catch (Exception e) { GD.PushWarning("Save cannot be used: " + e.Message); }
            }
            Use(start ?? Fresh());
            if (moved) pages.HomeAtRoute();
            else pages.Home();
            moved = false;
            Prepared();
        }

        /// <summary>For checks of the picture on a computer, see Preview.cs. Not part of the app.</summary>
        partial void Asked();
        partial void Prepared();
        partial void Drawn();
        partial void Notch(ref Rect2 whole);

        public static Shift Fresh(uint seed = 0, Weather? weather = null)
        {
            if (seed == 0) seed = (uint)DateTime.Now.Ticks | 1u;
            return new Shift(GameData.Rules(), GameData.Map(), GameData.Stations(), GameData.Holidays(), DateTime.Now.Date, seed, weather);
        }

        /// <summary>The game was just started again for another route.</summary>
        static bool moved;

        /// <summary>Another route is another street: the angkot is saved there and everything is built again.</summary>
        void GoTo(string route)
        {
            if (!Shift.CanChangeRoute) return;
            store.Write(Shift.OnRoute(GameData.Map(route), GameData.Stations(route), GameData.Holidays()).Save());
            running = false;
            moved = true;
            GetTree().ReloadCurrentScene();
        }

        /// <summary>Puts a shift on stage, new or loaded.</summary>
        void Use(Shift shift)
        {
            running = false;
            opened = "";
            pages.Forget();
            Shift = shift;
            lastImpact = shift.LastImpactAgo;
            hud.Quiet();
            angkot.Follow(shift);
            traffic.Step(shift.Traffic);
            street.Show(shift.Car.Z, true);
            Layout();
            rig.Follow(shift, settings.rearCamera ? CameraView.Rear : CameraView.Driver);
            ApplySettings();
        }

        void Resume()
        {
            pages.Close();
            if (pages.ForPhase()) return;
            // a new trip starts somewhere else
            angkot.Jump();
            street.Show(Shift.Car.Z, true);
            router.Reset();
            rig.Head.Reset();
            FollowSky();
            string trip = Shift.Day + "/" + Shift.Rit;
            if (opened == trip || Shift.Car.Z > Shift.Map.startZ + 1f)
            {
                running = true;
                return;
            }
            opened = trip;
            scene.Play(true, Shift, settings.reducedMotion, () => running = true);
        }

        void Halt(Action page)
        {
            running = false;
            router.Reset();
            page();
            Save();
        }

        void ApplySettings()
        {
            settings.Save();
            pose.Choice = settings.pose;
            bool smooth = settings.quality == Quality.Smooth, saving = settings.quality == Quality.Saving;
            Engine.MaxFps = smooth ? 60 : 30;
            GetViewport().Msaa3D = saving ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa2X;
            GetViewport().MeshLodThreshold = saving ? 4f : 2f;
            atmosphere.Shadows = !saving;
            angkot.Mirrors = !saving;
            Sharpness();
            router.SteerTravel = settings.SteerTravel;
            FollowSky();
            rig.ShakeScale = settings.reducedMotion ? 0f : 1f;
            if (layout != null && layout.LeftHanded != settings.leftHanded) Layout();
        }

        // ------------------------------------------------------------ screen

        /// <summary>The part of the window that no camera hole or rounded corner covers.</summary>
        Rect2 Area()
        {
            var whole = new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size);
            Notch(ref whole);
            if (!OS.HasFeature("mobile")) return whole;
            Rect2I safe = DisplayServer.GetDisplaySafeArea();
            Rect2 part = whole.Intersection(new Rect2(safe.Position, safe.Size));
            return part.Area > whole.Area * 0.5f ? part : whole;
        }

        void Layout()
        {
            usedArea = Area();
            float dp = HudLayout.Scale(usedArea.Size.X, usedArea.Size.Y);
            layout = new HudLayout(usedArea.Size.X / dp, usedArea.Size.Y / dp, settings.leftHanded);
            screen.Pen.Scale = dp;
            // on a very wide screen the display stays in the middle
            screen.Pen.Corner = usedArea.Position + new Vector2((usedArea.Size.X - layout.Across * dp) / 2f, 0f);
            if (router == null) router = new TouchRouter(layout);
            else router.Use(layout);
            hud.Use(layout, router);
            pages.Use(layout);
            Sharpness();
        }

        /// <summary>The street is drawn with at most this many pixels across, text always with all of them.</summary>
        void Sharpness()
        {
            Vector2 window = GetViewport().GetVisibleRect().Size;
            float across = settings.quality == Quality.Saving ? 640f : settings.quality == Quality.Normal ? 860f : 1080f;
            GetViewport().Scaling3DScale = Mathf.Clamp(across / Mathf.Min(window.X, window.Y), 0.4f, 1f);
        }

        /// <summary>Rain or not when the player chose; otherwise each trip has its own.</summary>
        void FollowSky()
        {
            Shift.Sky = settings.sky == SkyChoice.Auto ? (Weather?)null : settings.sky == SkyChoice.Rain ? Weather.Rain : Weather.Clear;
            Shift.LookAtSky();
            atmosphere.Rain(Shift.Demand.Weather == Weather.Rain);
        }

        void Paint(Pen pen)
        {
            if (scene.Active) scene.Draw(pen, layout);
            else if (pages.Open) pages.Draw();
            else hud.Draw(pen, Shift, rig.View);
        }

        /// <summary>Upright or sideways: the screen follows the hand of the player, or the choice in the menu.</summary>
        void FollowPhone(float dt)
        {
            if (!OS.HasFeature("mobile")) return;
            Vector3 g = Gravity();
            if (!pose.Step(g.X, g.Y, dt)) return;
            rig.Head.Reset();
            DisplayServer.ScreenSetOrientation(pose.Now == Pose.TurnedLeft ? DisplayServer.ScreenOrientation.Landscape : pose.Now == Pose.TurnedRight ? DisplayServer.ScreenOrientation.ReverseLandscape : DisplayServer.ScreenOrientation.Portrait);
        }

        /// <summary>Gravity along the picture as it is shown now, 1 long: x to its right edge, y to its top.</summary>
        static Vector3 Gravity()
        {
            Vector3 g = Input.GetGravity();
            // some phones have no gravity sensor
            return (g == Vector3.Zero ? Input.GetAccelerometer() : g) / 9.81f;
        }

        public override void _Input(InputEvent e)
        {
            if (router == null) return;
            if (e is InputEventScreenTouch t) Send(t.Index, t.Canceled ? TouchPhaseKind.Cancel : t.Pressed ? TouchPhaseKind.Down : TouchPhaseKind.Up, t.Position);
            else if (e is InputEventScreenDrag d) Send(d.Index, TouchPhaseKind.Move, d.Position);
            else if (e is InputEventMouseButton b && b.ButtonIndex == MouseButton.Left) Send(-1, b.Pressed ? TouchPhaseKind.Down : TouchPhaseKind.Up, b.Position);
            else if (e is InputEventMouseMotion m && (m.ButtonMask & MouseButtonMask.Left) != 0) Send(-1, TouchPhaseKind.Move, m.Position);
            else if (e.IsActionPressed("ui_cancel")) Back();
        }

        void Send(int finger, TouchPhaseKind phase, Vector2 pixel)
        {
            Vector2 dp = (pixel - screen.Pen.Corner) / screen.Pen.Scale;
            if (scene.Active)
            {
                if (phase == TouchPhaseKind.Up) scene.Skip();
            }
            else if (running) router.Touch(finger, phase, dp.X, dp.Y);
            else pages.Touch(phase, dp.X, dp.Y);
        }

        void Back()
        {
            if (scene.Active) scene.Skip();
            else if (running) Halt(pages.Pause);
            else if (!pages.Return() && pages.AtHome) Leave();
        }

        /// <summary>
        /// Android puts the game into the background, like any app at its first page. On a computer the process ends at
        /// once: Godot 4.8 waits forever in its own clean-up after this scene was drawn, and all there is to keep is saved.
        /// </summary>
        void Leave()
        {
            Save();
            if (Engine.HasSingleton("AndroidRuntime")) Engine.GetSingleton("AndroidRuntime").Call("getActivity").AsGodotObject().Call("moveTaskToBack", true);
            else OS.Kill(OS.GetProcessId());
        }

        static float Keys(Key less, Key more) { return (Input.IsPhysicalKeyPressed(more) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(less) ? 1f : 0f); }

        /// <summary>A sliding finger, the leaning phone when chosen, or Q and E turn the head in the driver's view.</summary>
        void TurnHead(float dt)
        {
            HeadTurn head = rig.Head;
            float right, down;
            router.TakeLook(out right, out down);
            bool here = rig.View == CameraView.Driver && !Shift.DriverOut;
            float keys = Keys(Key.Q, Key.E) + lookSpeed;
            if (here && keys != 0f) head.Drag(keys * 300f * dt, 0f);
            else if (here && router.Looking) head.Drag(right, down);
            else head.LetGo();
            if (here && settings.tiltLook)
            {
                Vector3 g = Gravity();
                float same = pose.Stale ? -1f : 1f;
                head.Lean(g.X * same, g.Y * same, g.Z);
            }
            else head.StopLeaning();
            if (here && Mathf.Abs(head.Yaw) > HeadTurn.Aside) Shift.LookAside(head.Yaw < 0f ? TurnSignal.Left : TurnSignal.Right);
        }

        /// <summary>Keyboard for the computer. Adds to the thumbs.</summary>
        static DriverInput WithKeys(DriverInput touch)
        {
            float steer = Mathf.Clamp(Keys(Key.A, Key.D) + Keys(Key.Left, Key.Right), -1f, 1f);
            bool gas = Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up), brake = Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down) || Input.IsPhysicalKeyPressed(Key.Space);
            return new DriverInput(steer != 0f ? steer : touch.Steer, gas ? 1f : touch.Gas, brake ? 1f : touch.Brake);
        }

        // ------------------------------------------------------------ loop

        public override void _Process(double delta)
        {
            var dt = (float)Math.Min(delta, 0.1);
            screen.QueueRedraw();
            if (Shift == null)
            {
                // the first pictures show the title while everything loads
                if (++waited > 2) Build();
                return;
            }
            if (Area() != usedArea)
            {
                Layout();
                rig.Head.Reset();
            }
            FollowPhone(dt);
            if (running) Play(dt);
            hud.Refresh(Shift, dt);

            float share = running ? (float)Engine.GetPhysicsInterpolationFraction() : 1f;
            angkot.Refresh(dt, share, rig.View == CameraView.Driver || scene.Active);
            traffic.Refresh(share);
            people.Sync(Shift, dt);
            street.Lights(Shift.Lights);
            Indoors(dt);
            atmosphere.Refresh(Shift.Clock.Night, angkot.Transform, angkot, dt);
            if (scene.Active)
            {
                Shift.StreetGoesOn(dt);
                traffic.Step(Shift.Traffic);
                angkot.Exterior = false;
            }
            sound.Refresh(note, running && !settings.noSound ? 1f : 0f, rig.View == CameraView.Driver && !Shift.DriverOut, dt);
            exhaust.Visible = !pages.AtHome && !scene.Active;
            if (exhaust.Visible) exhaust.Refresh(angkot.Transform, note, traffic, Shift.Clock.Night, dt);
            if (!scene.Active || !scene.Refresh(rig, GetViewport().GetVisibleRect().Size, dt)) rig.Refresh(dt);
            if (!warm.Done) warm.Step(dt);
            // the angkot needs one more picture to arrive in the garage
            else if (screen.Paint == PaintLoading) { if (++arrived > 1) screen.Paint = Paint; }
            else Drawn();
        }

        /// <summary>The garage instead of the street while its page is open, and the answer of the cockpit to a setting.</summary>
        void Indoors(float dt)
        {
            // the street comes first, hidden by the title, so that it is ready when the first trip starts
            bool inside = pages.AtHome && warm.Done;
            if (inside != garage.Visible)
            {
                if (inside) garage.Enter();
                else garage.Exit();
                street.Visible = traffic.Visible = people.Visible = !inside;
                atmosphere.Indoors = inside;
                rig.Garage = inside ? garage : null;
            }
            rig.Spot = pages.Spot;
            garage.Turned += pages.Turn;
            pages.Turn = 0f;
            triedFor = Mathf.Max(0f, triedFor - dt);
            float wave = Mathf.Sin(triedFor / 1.6f * Mathf.Tau) * (triedFor > 0f ? 1f : 0f);
            angkot.SteerShown = inside && tried == "Setir" ? wave * (settings.steering == 0 ? 18f : settings.steering == 1 ? 34f : 58f) : (float?)null;
            rig.ShowYaw = tried == "Menengok" ? wave * 38f : 0f;
            rig.ShowShake = tried == "Goyangan" && !settings.reducedMotion ? triedFor / 1.6f : 0f;
        }

        void Play(float dt)
        {
            TurnHead(dt);
            Control tapped;
            while (running && router.TryTap(out tapped)) Tap(tapped);
            ShiftEvent e;
            while (Shift.TryNextEvent(out e)) hud.Announce(e);
            if (Shift.LastImpactAgo < lastImpact)
            {
                rig.Bump(Mathf.Clamp(Shift.LastImpactSpeed / 6f, 0f, 1f));
                if (!settings.noVibration) Input.VibrateHandheld(80);
            }
            lastImpact = Shift.LastImpactAgo;
            atmosphere.Rain(Shift.Demand.Weather == Weather.Rain);
            sinceSave += dt;
            if (sinceSave > SaveEvery) Save();
        }

        public override void _PhysicsProcess(double delta)
        {
            if (!running) return;
            DriverInput input = Autopilot != null ? Autopilot(Shift) : WithKeys(router.Input);
            HeadlessPhysics.Step(Shift, input);
            note.Step((float)delta, Shift.Car.Kmh, input.Clean().Gas, Shift.EngineOn);
            angkot.Step();
            traffic.Step(Shift.Traffic);
            street.Show(Shift.Car.Z);
            if (Shift.Phase == ShiftPhase.RitDone || Shift.Phase == ShiftPhase.Towed || Shift.Phase == ShiftPhase.Incident) Halt(Ended);
        }

        /// <summary>A trip that reached the terminal ends with its scene, then comes the result.</summary>
        void Ended()
        {
            if (Shift.Phase == ShiftPhase.RitDone) scene.Play(false, Shift, settings.reducedMotion, () => pages.ForPhase());
            else pages.ForPhase();
        }

        void Tap(Control c)
        {
            switch (c)
            {
                case Control.SignalLeft: Shift.PressSignal(TurnSignal.Left); break;
                case Control.SignalRight: Shift.PressSignal(TurnSignal.Right); break;
                case Control.Horn: Shift.Horn(); break;
                case Control.Mirror: Shift.CheckMirrors(); break;
                case Control.Camera:
                    rig.Toggle();
                    settings.rearCamera = rig.View == CameraView.Rear;
                    settings.Save();
                    break;
                case Control.Pause: Halt(pages.Pause); break;
                case Control.Map: Halt(pages.Map); break;
                case Control.Action1:
                case Control.Action2:
                case Control.Action3:
                    int i = c - Control.Action1;
                    if (i < hud.Actions.Count) Act(hud.Actions[i]);
                    break;
            }
        }

        void Act(DriverAction a)
        {
            switch (a)
            {
                case DriverAction.Door: Shift.ToggleDoor(); break;
                case DriverAction.Engine: Shift.ToggleEngine(); break;
                case DriverAction.Reverse: Shift.ToggleReverse(); break;
                case DriverAction.Inspect: Shift.Inspect(); break;
                case DriverAction.Repair: Shift.RepairAtWorkshop(); break;
                case DriverAction.Rescue: Shift.CallRescue(); break;
                case DriverAction.FinishRit: Shift.FinishRit(); break;
                case DriverAction.DriveOn: Shift.DriveOn(); break;
                case DriverAction.PayDamage: Shift.PayDamage(); break;
                case DriverAction.RefusePay: Shift.RefusePay(); break;
                case DriverAction.Sorry: Shift.SaySorry(); break;
                case DriverAction.Call: Shift.CallOut(); break;
                case DriverAction.Refuel: Halt(pages.Fuel); break;
            }
        }

        // ------------------------------------------------------------ life cycle

        void Save()
        {
            sinceSave = 0f;
            if (Shift == null) return;
            try { store.Write(Shift.Save()); }
            catch (System.IO.IOException e) { GD.PushWarning("Not saved: " + e.Message); }
        }

        public override void _Notification(int what)
        {
            if (what == NotificationWMGoBackRequest && Shift != null) Back();
            if (what == NotificationWMCloseRequest) Leave();
            if (what == NotificationApplicationFocusOut) router?.Reset();
            if (what != NotificationApplicationPaused || Shift == null) return;
            if (running) Halt(pages.Pause);
            else Save();
        }
    }
}
