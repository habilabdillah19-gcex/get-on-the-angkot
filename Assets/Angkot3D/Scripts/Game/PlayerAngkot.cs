using System;
using UnityEngine;

namespace Angkot3D
{
    /// <summary>
    /// The physical angkot. The rules decide speed and turn rate, the Rigidbody moves and collides, and the
    /// measured pose goes back into the rules before the next step.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public sealed class PlayerAngkot : MonoBehaviour
    {
        Rigidbody body;
        VehicleModel car;
        Vector3 commanded;

        /// <summary>Who was hit, the angkot's velocity from before the hit, and where.</summary>
        public event Action<string, Pt, Pt> Hit = delegate { };

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.mass = 1300f;
            body.linearDamping = 0f;
            body.angularDamping = 0f;
            body.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        public void Follow(VehicleModel model)
        {
            car = model;
            var pose = Quaternion.Euler(0f, model.Heading * Mathf.Rad2Deg, 0f);
            transform.SetPositionAndRotation(new Vector3(model.X, 0f, model.Z), pose);
            body.position = transform.position;
            body.rotation = pose;
            body.linearVelocity = body.angularVelocity = commanded = Vector3.zero;
        }

        /// <summary>Before the rules step: where did physics leave the car?</summary>
        public void Measure()
        {
            car.X = body.position.x;
            car.Z = body.position.z;
            car.Heading = body.rotation.eulerAngles.y * Mathf.Deg2Rad;
            if ((body.linearVelocity - commanded).sqrMagnitude > 0.01f)
                car.Speed = Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward);
        }

        /// <summary>After the rules step.</summary>
        public void Command()
        {
            commanded = body.rotation * Vector3.forward * car.Speed;
            body.linearVelocity = commanded;
            body.angularVelocity = new Vector3(0f, car.YawRate, 0f);
        }

        void OnCollisionEnter(Collision collision)
        {
            var other = collision.collider.GetComponentInParent<ContactId>();
            if (car == null || other == null || collision.contactCount == 0) return;
            Vector3 point = collision.GetContact(0).point;
            Hit(other.id, new Pt(commanded.x, commanded.z), new Pt(point.x, point.z));
        }
    }
}
