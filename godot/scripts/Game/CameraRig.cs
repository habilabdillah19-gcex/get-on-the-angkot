using Godot;

namespace Angkot3D
{
    public enum CameraView { Driver, Rear }

    /// <summary>Driver's eye or a camera behind the angkot. Switching glides, a mirror check looks back at the road behind.</summary>
    public sealed partial class CameraRig : Camera3D
    {
        const float GlideTime = 0.45f, DriverFov = 72f, BackFov = 100f, RearFov = 56f;
        /// <summary>A picture on its side is wide already, so it needs less height.</summary>
        const float SidewaysFov = 0.74f;
        readonly AngkotView angkot;
        readonly FastNoiseLite noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = 1f };
        Shift shift;
        bool outside;
        float rearYaw, blend, glance, wide, roll, pitch, shake, seed;

        public CameraView View { get; private set; }
        public float ShakeScale = 1f;
        /// <summary>Set while the garage is open: it moves the camera itself, except in the driver's seat.</summary>
        public Garage Garage;
        public Spot Spot;
        /// <summary>Shown in the seat when a setting is tried: a look aside in degrees and a shake.</summary>
        public float ShowYaw, ShowShake;
        /// <summary>Where the player turned the head of the driver.</summary>
        public readonly HeadTurn Head = new HeadTurn();

        public CameraRig(AngkotView angkot)
        {
            this.angkot = angkot;
            Name = "Camera";
            Far = 345f;
            Current = true;
        }

        public void Follow(Shift s, CameraView start)
        {
            shift = s;
            Use(start);
            blend = start == CameraView.Rear ? 1f : 0f;
            rearYaw = s.Car.Heading;
            outside = false;
        }

        public void Use(CameraView next)
        {
            View = next;
            Head.Reset();
        }

        public void Toggle() { Use(View == CameraView.Driver ? CameraView.Rear : CameraView.Driver); }
        public void Bump(float strength) { shake = Mathf.Max(shake, strength); }

        /// <summary>After the angkot has its place for this picture.</summary>
        public void Refresh(float dt)
        {
            Vector2 size = GetViewport().GetVisibleRect().Size;
            float squeeze = size.X > size.Y ? SidewaysFov : 1f;
            Transform3D car = angkot.Transform;
            VehicleModel m = shift.Car;
            blend = Mathf.MoveToward(blend, View == CameraView.Rear ? 1f : 0f, dt / GlideTime);
            float t = Space.Smooth(blend);
            if (Garage != null)
            {
                angkot.Exterior = false;
                if (Spot == Spot.Cockpit) Seat(size, dt);
                else Garage.Refresh(this, Spot, size, dt, ShakeScale == 0f);
                return;
            }
            if (shift.DriverOut)
            {
                WatchTheTalk(dt, squeeze);
                return;
            }
            outside = false;

            // the driver leans a little with the car and looks into the turn
            float ease = Space.Ease(6f, dt);
            roll = Mathf.Lerp(roll, Mathf.Clamp(m.YawRate * m.Speed * 0.35f, -2.2f, 2.2f), ease);
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(-m.LastAcceleration * 0.35f, -1.6f, 1.6f), ease);
            // while an officer gives orders, half an eye on them
            float aside = shift.Patrol.State == PatrolState.Ordering ? -12f : 0f;
            glance = Mathf.Lerp(glance, View == CameraView.Driver ? aside : 0f, Space.Ease(3f, dt));
            // "Cek spion": the head goes all the way round, the road behind fills the picture, then back
            float turned = LookBack.Share(shift.MirrorAgo), round = LookBack.Yaw(shift.MirrorAgo, shift.MirrorSide);
            shake = Mathf.MoveToward(shake, 0f, dt * 1.8f);
            seed += dt * 24f;
            float road = Mathf.Min(1f, m.Kmh / 45f) * 0.0035f;
            Vector3 rattle = new Vector3(noise.GetNoise2D(seed, 0f), noise.GetNoise2D(seed, 70f), 0f) * ((road + shake * 0.045f) * ShakeScale * 1.6f);

            // the player looks left or right; "Cek spion" goes first
            Head.Step(dt, m.Kmh > 3f);
            float free = 1f - turned, sideways = Mathf.Abs(Head.Yaw) / HeadTurn.MaxYaw * free;
            Basis inside = car.Basis * Space.Turn(Mathf.Lerp(6.5f + pitch + Head.Pitch, 6f, turned), (-5.5f + glance + Mathf.RadToDeg(m.WheelAngle) * 0.25f) * (free - sideways) + Head.Yaw * free + round, -roll * free);
            // leans towards the aisle to see past the seats
            Vector3 eye = angkot.Eye + car.Basis * (rattle + Space.At(-0.32f, 0.10f, -0.38f) * turned + Space.At(0f, 0.02f, 0.10f) * sideways);

            rearYaw = Mathf.LerpAngle(rearYaw, m.Heading, Space.Ease(4.5f, dt));
            Basis behind = Space.Yaw(Mathf.RadToDeg(rearYaw));
            // on the other side of the road the camera falls back and moves left, so the car being passed stays in the picture
            wide = Mathf.Lerp(wide, m.X > 0f && Mathf.Cos(m.Heading) > 0.5f ? 1f : 0f, Space.Ease(1.8f, dt));
            Vector3 back = car.Origin + behind * Space.At(-1.3f * wide, 3.55f + 0.5f * wide, -7.3f - 2.4f * wide - Mathf.Min(1.2f, m.Kmh * 0.02f)) + behind * rattle * 2f;
            Basis look = behind * Space.Turn(Mathf.Lerp(14.5f, 6f, turned), round);

            // the glide starts outside the rear window: a path through the cabin would show the inside of the roof
            bool within = t <= 0.25f;
            Vector3 gliding = (car.Origin + behind * Space.At(0f, 2.35f, -4.1f)).Lerp(back, Mathf.Clamp((t - 0.25f) / 0.75f, 0f, 1f));
            Transform = new Transform3D(within ? inside : look, within ? eye : gliding);
            Fov = (within ? Mathf.Lerp(DriverFov, BackFov, turned) : RearFov) * squeeze;
            Near = within ? 0.05f : 0.15f;
            angkot.Exterior = !within;
        }

        /// <summary>Behind the wheel in the garage, with the dashboard in the upper part of the picture.</summary>
        void Seat(Vector2 size, float dt)
        {
            bool upright = size.Y > size.X;
            Garage.Refresh(this, Spot, size, dt, ShakeScale == 0f);
            seed += dt * 24f;
            Vector3 rattle = new Vector3(noise.GetNoise2D(seed, 0f), noise.GetNoise2D(seed, 70f), 0f) * (ShowShake * 0.06f);
            Transform3D car = angkot.Transform;
            Transform = new Transform3D(car.Basis * Space.Turn(upright ? 61f : 24f, (upright ? 0f : -26f) + ShowYaw), angkot.Eye + car.Basis * (rattle + Space.At(0f, 0.05f, -0.12f)));
            Fov = upright ? 78f : 60f;
            Near = 0.05f;
        }

        /// <summary>The driver is on foot: a camera at eye height that shows both people.</summary>
        void WatchTheTalk(float dt, float squeeze)
        {
            Pt eye, look;
            shift.Encounter.Seen(out eye, out look);
            Vector3 from = Space.At(eye, 1.75f);
            Basis turn = Basis.LookingAt(Space.At(look, 1.2f) - from);
            float ease = outside ? Space.Ease(3f, dt) : 1f;
            Transform = new Transform3D(Transform.Basis.Orthonormalized().Slerp(turn, ease), Transform.Origin.Lerp(from, ease));
            outside = true;
            Fov = RearFov * squeeze;
            Near = 0.15f;
            angkot.Exterior = true;
        }
    }
}
