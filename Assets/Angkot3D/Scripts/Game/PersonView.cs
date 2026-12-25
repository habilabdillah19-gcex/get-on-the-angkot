using System;
using UnityEngine;

namespace Angkot3D
{
    /// <summary>One person. Shape keys hold the poses, so there is no skeleton and no animator.</summary>
    [RequireComponent(typeof(ContactId))]
    public sealed class PersonView : MonoBehaviour
    {
        static readonly string[] Names = { "WalkA", "WalkB", "WalkC", "WalkD", "Sit", "Hail" };
        const int Sit = 4, Hail = 5;
        const float Stride = 1.35f;
        public SkinnedMeshRenderer skin;
        /// <summary>Words on the clothes, with the same poses as the body.</summary>
        public SkinnedMeshRenderer[] badges = new SkinnedMeshRenderer[0];
        public Collider solid;
        ContactId contact;
        int[] shapes;
        readonly float[] weight = new float[6];
        Vector3 last;
        float walked, moving, raised;

        void Awake()
        {
            contact = GetComponent<ContactId>();
            shapes = Array.ConvertAll(Names, n => Part.Shape(skin, n));
        }

        public void Appear(string id, bool collides)
        {
            contact.id = id;
            solid.enabled = collides;
            gameObject.SetActive(true);
            last = transform.position;
            moving = raised = 0f;
        }

        public void Stand(Vector3 position, float heading, bool hailing, bool hand = false)
        {
            transform.SetPositionAndRotation(position, Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, heading * Mathf.Rad2Deg, 0f), 1f - Mathf.Exp(-10f * Time.deltaTime)));
            Vector3 step = position - last;
            step.y = 0f;
            last = position;
            float travelled = step.magnitude;
            if (travelled < 1f) walked += travelled / Stride;
            float speed = Time.deltaTime > 0f ? travelled / Time.deltaTime : 0f;
            moving = Mathf.MoveTowards(moving, speed > 0.25f ? 1f : 0f, Time.deltaTime * 6f);
            float phase = Mathf.Repeat(walked, 1f) * 4f;
            int a = (int)phase % 4, b = (a + 1) % 4;
            float t = phase - Mathf.Floor(phase);
            // an arm held out towards the cars while crossing, a wave while waiting for an angkot
            raised = Mathf.MoveTowards(raised, hand ? 0.85f : hailing ? (1f - moving) * (0.75f + 0.25f * Mathf.Sin(Time.time * 7f)) : 0f, Time.deltaTime * 4f);
            Pose(a, (1f - t) * moving, b, t * moving, 0f, raised);
        }

        public void Seat(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            last = position;
            Pose(0, 0f, 1, 0f, 1f, 0f);
        }

        void Pose(int a, float wa, int b, float wb, float sit, float hail)
        {
            for (int i = 0; i < weight.Length; i++)
            {
                float w = i == a ? wa : i == b ? wb : i == Sit ? sit : i == Hail ? hail : 0f;
                if (Mathf.Abs(w - weight[i]) < 0.002f) continue;
                weight[i] = w;
                skin.SetBlendShapeWeight(shapes[i], w * 100f);
                foreach (SkinnedMeshRenderer badge in badges) badge.SetBlendShapeWeight(shapes[i], w * 100f);
            }
        }
    }
}
