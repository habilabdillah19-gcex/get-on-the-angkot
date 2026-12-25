using UnityEngine;

namespace Angkot3D
{
    public enum CameraView { Driver, Rear }

    /// <summary>Driver's eye or a camera behind the angkot. Switching glides, a mirror check looks back at the road behind.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        const float GlideTime = 0.45f, DriverFov = 72f, BackFov = 100f, RearFov = 56f;
        /// <summary>A picture on its side is wide already, so it needs less height.</summary>
        const float SidewaysFov = 0.74f;
        public AngkotView angkot;
        Camera view;
        Shift shift;
        Vector3 rearPosition;
        bool outside;
        float rearYaw, blend, glance, wide, roll, pitch, shake, seed;

        public CameraView View { get; private set; }
        public float ShakeScale = 1f;
        /// <summary>Where the player turned the head of the driver.</summary>
        public readonly HeadTurn Head = new HeadTurn();

        void Awake() { view = GetComponent<Camera>(); }

        public void Follow(Shift s, CameraView start)
        {
            shift = s;
            Use(start);
            blend = start == CameraView.Rear ? 1f : 0f;
            rearYaw = angkot.model.eulerAngles.y;
            Head.Reset();
        }

        public void Use(CameraView next)
        {
            View = next;
            Head.Reset();
        }

        public void Toggle() { Use(View == CameraView.Driver ? CameraView.Rear : CameraView.Driver); }
        public void Bump(float strength) { shake = Mathf.Max(shake, strength); }

        void LateUpdate()
        {
            if (shift == null) return;
            float dt = Time.deltaTime;
            Transform car = angkot.model;
            VehicleModel m = shift.Car;
            blend = Mathf.MoveTowards(blend, View == CameraView.Rear ? 1f : 0f, dt / GlideTime);
            float t = Mathf.SmoothStep(0f, 1f, blend);
            if (shift.DriverOut)
            {
                WatchTheTalk(dt);
                return;
            }
            outside = false;

            // the driver leans a little with the car and looks into the turn
            float ease = 1f - Mathf.Exp(-6f * dt);
            roll = Mathf.Lerp(roll, Mathf.Clamp(m.YawRate * m.Speed * 0.35f, -2.2f, 2.2f), ease);
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(-m.LastAcceleration * 0.35f, -1.6f, 1.6f), ease);
            // while an officer gives orders, half an eye on them
            float aside = shift.Patrol.State == PatrolState.Ordering ? -12f : 0f;
            glance = Mathf.Lerp(glance, View == CameraView.Driver ? aside : 0f, 1f - Mathf.Exp(-3f * dt));
            // "Cek spion": the head goes all the way round, the road behind fills the picture, then back
            float turned = LookBack.Share(shift.MirrorAgo), round = LookBack.Yaw(shift.MirrorAgo, shift.MirrorSide);
            shake = Mathf.MoveTowards(shake, 0f, dt * 1.8f);
            seed += dt * 24f;
            float road = Mathf.Min(1f, m.Kmh / 45f) * 0.0035f;
            Vector3 rattle = new Vector3(Noise(0f), Noise(7f), 0f) * ((road + shake * 0.045f) * ShakeScale);

            // the player looks left or right; "Cek spion" goes first
            Head.Step(dt, m.Kmh > 3f);
            float free = 1f - turned, sideways = Mathf.Abs(Head.Yaw) / HeadTurn.MaxYaw * free;
            Quaternion inside = car.rotation * Quaternion.Euler(Mathf.Lerp(6.5f + pitch + Head.Pitch, 6f, turned), (-5.5f + glance + m.WheelAngle * Mathf.Rad2Deg * 0.25f) * (free - sideways) + Head.Yaw * free + round, -roll * free);
            // leans towards the aisle to see past the seats
            Vector3 eye = angkot.Eye + car.rotation * (rattle + new Vector3(-0.32f, 0.10f, -0.38f) * turned + new Vector3(0f, 0.02f, 0.10f) * sideways);

            rearYaw = Mathf.LerpAngle(rearYaw, car.eulerAngles.y, 1f - Mathf.Exp(-4.5f * dt));
            Quaternion behind = Quaternion.Euler(0f, rearYaw, 0f);
            // on the other side of the road the camera falls back and moves left, so the car being passed stays in the picture
            wide = Mathf.Lerp(wide, m.X > 0f && Mathf.Cos(m.Heading) > 0.5f ? 1f : 0f, 1f - Mathf.Exp(-1.8f * dt));
            Vector3 back = car.position + behind * new Vector3(-1.3f * wide, 2.75f + 0.8f * wide, -6.3f - 3.4f * wide - Mathf.Min(1.2f, m.Kmh * 0.02f)) + behind * rattle * 2f;
            Quaternion look = behind * Quaternion.Euler(Mathf.Lerp(9.4f, 5f, turned), round, 0f);

            // the glide starts outside the rear window: a path through the cabin would show the inside of the roof
            Vector3 gliding = Vector3.Lerp(car.position + behind * new Vector3(0f, 2.35f, -4.1f), back, Mathf.InverseLerp(0.25f, 1f, t));
            transform.SetPositionAndRotation(t <= 0.25f ? eye : gliding, t <= 0.25f ? inside : look);
            view.fieldOfView = (t <= 0.25f ? Mathf.Lerp(DriverFov, BackFov, turned) : RearFov) * (view.aspect > 1f ? SidewaysFov : 1f);
            view.nearClipPlane = t <= 0.25f ? 0.04f : 0.15f;
            angkot.Exterior = t > 0.25f;
        }

        /// <summary>The driver is on foot: a camera at eye height that shows both people.</summary>
        void WatchTheTalk(float dt)
        {
            Pt eye, look;
            shift.Encounter.Seen(out eye, out look);
            var from = new Vector3(eye.x, 1.75f, eye.z);
            Quaternion turn = Quaternion.LookRotation(new Vector3(look.x, 1.2f, look.z) - from);
            float ease = outside ? 1f - Mathf.Exp(-3f * dt) : 1f;
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, from, ease), Quaternion.Slerp(transform.rotation, turn, ease));
            outside = true;
            view.fieldOfView = RearFov * (view.aspect > 1f ? SidewaysFov : 1f);
            view.nearClipPlane = 0.15f;
            angkot.Exterior = true;
        }

        float Noise(float offset) { return Mathf.PerlinNoise(seed, offset) * 2f - 1f; }
    }
}
