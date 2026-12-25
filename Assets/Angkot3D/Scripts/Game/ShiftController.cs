using System;
using UnityEngine;
using UnityEngine.UI;

namespace Angkot3D
{
    /// <summary>Connects the rules to the scene: input in, physics in, picture out, save on the way.</summary>
    [DefaultExecutionOrder(-10)]
    public sealed class ShiftController : MonoBehaviour
    {
        const float SaveEvery = 20f;
        public PlayerAngkot player;
        public AngkotView angkot;
        public CameraRig cameraRig;
        public TrafficView traffic;
        public PeopleView people;
        public Atmosphere atmosphere;
        public StreetChunks street;
        public SignalView[] signals = new SignalView[0];
        public Hud hud;
        public Pages pages;
        public Canvas canvas;
        public RectTransform safeArea;

        /// <summary>For PlayMode tests: another folder for the save, and a screen size that replaces the window.</summary>
        public static string SaveFolder;
        public static Vector2Int? TestScreen;

        SaveStore store;
        Settings settings;
        MapPicture picture;
        readonly PhonePose pose = new PhonePose();
        HudLayout layout;
        TouchRouter router;
        Rect usedArea;
        Vector2Int usedScreen;
        float sinceSave, lastImpact;
        bool running;

        public Shift Shift { get; private set; }
        public TouchRouter Router { get { return router; } }
        /// <summary>Set by PlayMode tests: replaces the thumbs.</summary>
        public Func<Shift, DriverInput> Autopilot;
        public bool Running { get { return running; } }

        void Awake()
        {
            // gravity along the picture, however the screen is turned
            Input.compensateSensors = true;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Time.fixedDeltaTime = Shift.FixedStep;
            Time.maximumDeltaTime = 0.1f;
            QualitySettings.vSyncCount = 0;
            Input.multiTouchEnabled = true;
            store = new SaveStore(SaveFolder);
            settings = Settings.Load();
            Screen.orientation = ScreenOrientation.Portrait;
            pages.Settings = settings;
            pages.Resume = Resume;
            pages.NewGame = () => { Use(Fresh()); Resume(); };
            pages.SettingsChanged = ApplySettings;
            player.Hit += Hit;
            picture = new MapPicture(GameData.Map());
        }

        void Start()
        {
            SaveData saved = store.Read();
            Shift start = null;
            if (saved != null)
            {
                try { start = Angkot3D.Shift.Load(saved, GameData.Rules(), GameData.Map(), GameData.Stations(), GameData.Holidays()); }
                catch (Exception e) { Debug.LogWarning("Save cannot be used: " + e.Message); }
            }
            Use(start ?? Fresh());
            pages.Welcome(start != null);
        }

        public static Shift Fresh(uint seed = 0)
        {
            DateTime today = DateTime.Now.Date;
            if (seed == 0) seed = (uint)DateTime.Now.Ticks | 1u;
            return new Shift(GameData.Rules(), GameData.Map(), GameData.Stations(), GameData.Holidays(), today, seed, seed % 10 < 3 ? Weather.Rain : Weather.Clear);
        }

        /// <summary>Puts a shift on stage, new or loaded.</summary>
        public void Use(Shift shift)
        {
            running = false;
            Shift = shift;
            lastImpact = shift.LastImpactAgo;
            player.Follow(shift.Car);
            angkot.Show(shift);
            people.Use(shift.Map);
            traffic.Sync(shift.Traffic);
            street.Show(shift.Car.Z);
            atmosphere.Follow(shift, angkot);
            foreach (SignalView s in signals) s.Follow(shift.Lights, shift.Map);
            Layout();
            cameraRig.Follow(shift, settings.rearCamera ? CameraView.Rear : CameraView.Driver);
            ApplySettings();
            Physics.SyncTransforms();
        }

        void Resume()
        {
            pages.Close();
            if (pages.ForPhase()) return;
            player.Follow(Shift.Car);
            router.Reset();
            cameraRig.Head.Reset();
            running = true;
            hud.Visible = true;
        }

        /// <summary>For tests and the start page.</summary>
        public void Play() { Resume(); }

        void Halt(Action page)
        {
            running = false;
            router.Reset();
            player.Follow(Shift.Car);
            hud.Visible = false;
            page();
            Save();
        }

        void ApplySettings()
        {
            settings.Save();
            pose.Choice = settings.pose;
            Application.targetFrameRate = settings.highFrameRate ? 60 : 30;
            cameraRig.ShakeScale = settings.reducedMotion ? 0f : 1f;
            if (layout != null && layout.LeftHanded != settings.leftHanded) Layout();
        }

        // ------------------------------------------------------------ screen

        static Vector2Int Size { get { return TestScreen ?? new Vector2Int(Screen.width, Screen.height); } }
        static Rect Area { get { return TestScreen.HasValue ? new Rect(0f, 0f, TestScreen.Value.x, TestScreen.Value.y) : Screen.safeArea; } }

        void Layout()
        {
            usedArea = Area;
            usedScreen = Size;
            float dp = HudLayout.Scale(usedArea.width, usedArea.height);
            layout = new HudLayout(usedArea.width / dp, usedArea.height / dp, settings.leftHanded);
            canvas.scaleFactor = dp;
            safeArea.anchorMin = safeArea.anchorMax = Vector2.zero;
            safeArea.pivot = Vector2.zero;
            // on a very wide screen the display stays in the middle
            float width = layout.Across * dp;
            safeArea.anchoredPosition = new Vector2(usedArea.x + (usedArea.width - width) / 2f, usedArea.y) / dp;
            safeArea.sizeDelta = new Vector2(layout.Across, usedArea.height / dp);
            if (router == null) router = new TouchRouter(layout);
            else router.Use(layout);
            hud.Build(safeArea, layout, router, picture, cameraRig);
            hud.Show(Shift);
            hud.Visible = running;
            pages.Use(safeArea, layout, () => Shift);
        }

        /// <summary>Upright or sideways: the screen follows the hand of the player, or the choice in the menu.</summary>
        void FollowPhone()
        {
            if (TestScreen.HasValue || !Application.isMobilePlatform) return;
            Vector3 g = Input.acceleration;
            if (!pose.Step(g.x, g.y, Time.unscaledDeltaTime)) return;
            cameraRig.Head.Reset();
            Screen.orientation = pose.Now == Pose.TurnedLeft ? ScreenOrientation.LandscapeLeft : pose.Now == Pose.TurnedRight ? ScreenOrientation.LandscapeRight : ScreenOrientation.Portrait;
        }

        void ReadTouches()
        {
            float dp = canvas.scaleFactor;
            Vector2 origin = safeArea.anchoredPosition * dp;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                TouchPhaseKind kind = t.phase == TouchPhase.Began ? TouchPhaseKind.Down : t.phase == TouchPhase.Ended ? TouchPhaseKind.Up : t.phase == TouchPhase.Canceled ? TouchPhaseKind.Cancel : TouchPhaseKind.Move;
                Send(t.fingerId, kind, t.position, origin, dp);
            }
            if (Input.touchCount > 0 || !Input.mousePresent) return;
            if (Input.GetMouseButtonDown(0)) Send(-1, TouchPhaseKind.Down, Input.mousePosition, origin, dp);
            else if (Input.GetMouseButtonUp(0)) Send(-1, TouchPhaseKind.Up, Input.mousePosition, origin, dp);
            else if (Input.GetMouseButton(0)) Send(-1, TouchPhaseKind.Move, Input.mousePosition, origin, dp);
        }

        void Send(int finger, TouchPhaseKind kind, Vector2 pixel, Vector2 origin, float dp)
        {
            router.Touch(finger, kind, (pixel.x - origin.x) / dp, layout.Height - (pixel.y - origin.y) / dp);
        }

        /// <summary>A sliding finger, the leaning phone when chosen, or Q and E turn the head in the driver's view.</summary>
        void TurnHead()
        {
            HeadTurn head = cameraRig.Head;
            float right, down;
            router.TakeLook(out right, out down);
            bool here = cameraRig.View == CameraView.Driver && !Shift.DriverOut;
            float keys = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
            if (here && keys != 0f) head.Drag(keys * 300f * Time.deltaTime, 0f);
            else if (here && router.Looking) head.Drag(right, down);
            else head.LetGo();
            if (here && settings.tiltLook)
            {
                Vector3 g = Input.acceleration;
                head.Lean(g.x, g.y, g.z);
            }
            else head.StopLeaning();
            if (here && Mathf.Abs(head.Yaw) > HeadTurn.Aside) Shift.LookAside(head.Yaw < 0f ? TurnSignal.Left : TurnSignal.Right);
        }

        /// <summary>Keyboard for the editor and for phones with a keyboard. Adds to the thumbs.</summary>
        static DriverInput WithKeys(DriverInput touch)
        {
            float steer = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            bool gas = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow), brake = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.Space);
            return new DriverInput(steer != 0f ? steer : touch.Steer, gas ? 1f : touch.Gas, brake ? 1f : touch.Brake);
        }

        // ------------------------------------------------------------ loop

        void Update()
        {
            if (Area != usedArea || Size != usedScreen)
            {
                Layout();
                cameraRig.Head.Reset();
                if (!running) pages.Reopen();
            }
            FollowPhone();
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (running) Halt(pages.Pause);
                else if (Shift.Phase == ShiftPhase.Driving) Resume();
                return;
            }
            people.Sync(Shift);
            if (!running) return;
            ReadTouches();
            TurnHead();
            Control tapped;
            while (running && router.TryTap(out tapped)) Tap(tapped);
            ShiftEvent e;
            while (Shift.TryNextEvent(out e)) hud.Announce(e);
            if (Shift.LastImpactAgo < lastImpact)
            {
                cameraRig.Bump(Mathf.Clamp01(Shift.LastImpactSpeed / 6f));
                Vibrate();
            }
            lastImpact = Shift.LastImpactAgo;
            sinceSave += Time.deltaTime;
            if (sinceSave > SaveEvery) Save();
        }

        void FixedUpdate()
        {
            if (!running) return;
            player.Measure();
            Shift.Step(Time.fixedDeltaTime, Autopilot != null ? Autopilot(Shift) : WithKeys(router.Input));
            player.Command();
            traffic.Sync(Shift.Traffic);
            street.Show(Shift.Car.Z);
            if (Shift.Phase == ShiftPhase.RitDone || Shift.Phase == ShiftPhase.Towed || Shift.Phase == ShiftPhase.Incident) Halt(() => pages.ForPhase());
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
                    cameraRig.Toggle();
                    settings.rearCamera = cameraRig.View == CameraView.Rear;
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
                case DriverAction.Refuel: Halt(pages.Fuel); break;
            }
        }

        void Hit(string other, Pt mine, Pt point)
        {
            if (!running) return;
            TrafficCar car = Shift.Traffic.Find(other);
            Shift.Touch(Contact.Between(other, Shift.Car, mine, car == null ? default(Pt) : car.Velocity, point));
            if (Shift.Car.Stopped) player.Command();
        }

        void Vibrate()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!settings.reducedMotion) Handheld.Vibrate();
#endif
        }

        // ------------------------------------------------------------ life cycle

        public void Save()
        {
            sinceSave = 0f;
            if (Shift != null) store.Write(Shift.Save());
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus && router != null) router.Reset();
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused || Shift == null) return;
            if (running) Halt(pages.Pause);
            else Save();
        }

        void OnDestroy() { player.Hit -= Hit; }
    }
}
