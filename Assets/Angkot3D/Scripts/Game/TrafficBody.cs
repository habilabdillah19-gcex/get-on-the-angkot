using UnityEngine;

namespace Angkot3D
{
    /// <summary>A pooled traffic car. The kinematic body follows the rules, so the player's angkot can hit it.</summary>
    [RequireComponent(typeof(Rigidbody), typeof(ContactId))]
    public sealed class TrafficBody : MonoBehaviour
    {
        public Renderer brakeGlow;
        public Renderer[] headGlow = new Renderer[0];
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
        }

        static void Pose(TrafficCar car, out Vector3 position, out Quaternion rotation)
        {
            position = new Vector3(car.X, 0f, car.Z);
            rotation = Quaternion.Euler(0f, car.Heading * Mathf.Rad2Deg, 0f);
        }
    }
}
