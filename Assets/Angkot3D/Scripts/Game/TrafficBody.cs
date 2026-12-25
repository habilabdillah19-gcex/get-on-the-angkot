using UnityEngine;

namespace Angkot3D
{
    /// <summary>A pooled traffic car. The kinematic body follows the rules, so the player's angkot can hit it.</summary>
    [RequireComponent(typeof(Rigidbody), typeof(ContactId))]
    public sealed class TrafficBody : MonoBehaviour
    {
        public Renderer brakeGlow;
        public Renderer[] headGlow = new Renderer[0];
        /// <summary>The driver leaning out of the window. Motorcycle riders have none.</summary>
        public SkinnedMeshRenderer scolder;
        Rigidbody body;
        ContactId contact;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            contact = GetComponent<ContactId>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        public void Appear(TrafficCar car)
        {
            contact.id = car.Id;
            Vector3 position;
            Quaternion rotation;
            Pose(car, out position, out rotation);
            gameObject.SetActive(true);
            transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
        }

        public void Move(TrafficCar car)
        {
            Vector3 position;
            Quaternion rotation;
            Pose(car, out position, out rotation);
            body.MovePosition(position);
            body.MoveRotation(rotation);
            brakeGlow.enabled = car.BrakeLight;
            bool angry = car.AngryFor > 0f;
            // flashes the head lights while shouting
            foreach (Renderer glow in headGlow) glow.enabled = !angry || Mathf.Repeat(car.AngryFor, 0.5f) < 0.25f;
            if (scolder == null) return;
            // whoever talks to the driver of the angkot also leans out, but keeps the arm still
            scolder.enabled = angry || car.Talking;
            if (!scolder.enabled) return;
            scolder.SetBlendShapeWeight(Part.Shape(scolder, "Shake"), angry ? 50f + 50f * Mathf.Sin(car.AngryFor * 11f) : 0f);
            scolder.SetBlendShapeWeight(Part.Shape(scolder, "Calm"), angry ? 0f : 100f);
        }

        static void Pose(TrafficCar car, out Vector3 position, out Quaternion rotation)
        {
            position = new Vector3(car.X, 0f, car.Z);
            rotation = Quaternion.Euler(0f, car.Heading * Mathf.Rad2Deg, 0f);
        }
    }
}
