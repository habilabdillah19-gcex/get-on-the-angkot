using UnityEngine;

namespace Angkot3D
{
    public enum CameraView { Driver, Rear }

    /// <summary>Driver's eye or a camera behind the angkot. Switching glides, a mirror check glances to the side.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        const float GlideTime = 0.45f, DriverFov = 72f, RearFov = 56f;
        public AngkotView angkot;
        Camera view;
        Shift shift;
        Vector3 rearPosition;
        float rearYaw, blend, glance, roll, pitch, shake, seed;

        public CameraView View { get; private set; }
        public float ShakeScale = 1f;

        void Awake() { view = GetComponent<Camera>(); }

        public void Follow(Shift s, CameraView start)
        {
            shift = s;
            Use(start);
            blend = start == CameraView.Rear ? 1f : 0f;
            rearYaw = angkot.model.eulerAngles.y;
        }

        public void Use(CameraView next) { View = next; }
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

            // the driver leans a little with the car and looks into the turn
            float ease = 1f - Mathf.Exp(-6f * dt);
            roll = Mathf.Lerp(roll, Mathf.Clamp(m.YawRate * m.Speed * 0.35f, -2.2f, 2.2f), ease);
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(-m.LastAcceleration * 0.35f, -1.6f, 1.6f), ease);
            glance = Mathf.Lerp(glance, shift.MirrorChecked && View == CameraView.Driver ? 24f : 0f, 1f - Mathf.Exp(-8f * dt));
            shake = Mathf.MoveTowards(shake, 0f, dt * 1.8f);
            seed += dt * 24f;
            float road = Mathf.Min(1f, m.Kmh / 45f) * 0.0035f;
            Vector3 rattle = new Vector3(Noise(0f), Noise(7f), 0f) * ((road + shake * 0.045f) * ShakeScale);

            Quaternion inside = car.rotation * Quaternion.Euler(6.5f + pitch, -5.5f + glance + m.WheelAngle * Mathf.Rad2Deg * 0.25f, -roll);
            Vector3 eye = angkot.Eye + car.rotation * rattle;

            rearYaw = Mathf.LerpAngle(rearYaw, car.eulerAngles.y, 1f - Mathf.Exp(-4.5f * dt));
            Quaternion behind = Quaternion.Euler(0f, rearYaw, 0f);
            Vector3 back = car.position + behind * new Vector3(0f, 2.75f, -6.3f - Mathf.Min(1.2f, m.Kmh * 0.02f)) + behind * rattle * 2f;
            Quaternion look = behind * Quaternion.Euler(9.4f, 0f, 0f);

            transform.SetPositionAndRotation(Vector3.Lerp(eye, back, t), Quaternion.Slerp(inside, look, t));
            view.fieldOfView = Mathf.Lerp(DriverFov, RearFov, t);
            view.nearClipPlane = t < 0.5f ? 0.04f : 0.15f;
            angkot.Exterior = t > 0.25f;
        }

        float Noise(float offset) { return Mathf.PerlinNoise(seed, offset) * 2f - 1f; }
    }
}
