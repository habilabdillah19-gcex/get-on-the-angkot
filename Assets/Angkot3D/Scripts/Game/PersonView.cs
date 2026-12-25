using System;
using UnityEngine;

namespace Angkot3D
{
    /// <summary>One person. Shape keys hold the poses, so there is no skeleton and no animator.</summary>
    [RequireComponent(typeof(ContactId))]
    public sealed class PersonView : MonoBehaviour
    {
        static readonly string[] Names = { "WalkA", "WalkB", "WalkC", "WalkD", "Sit", "Hail", "SitHappy", "SitScared", "SitAngry", "Sorry" };
        const int Sit = 4, Hail = 5, SitHappy = 6, SitScared = 7, SitAngry = 8, Sorry = 9;
        const float Stride = 1.35f;
        public SkinnedMeshRenderer skin;
        /// <summary>Words on the clothes, with the same poses as the body.</summary>
        public SkinnedMeshRenderer[] badges = new SkinnedMeshRenderer[0];
        public Collider solid;
        ContactId contact;
        int[] shapes;
        readonly float[] weight = new float[Names.Length], wanted = new float[Names.Length];
        Vector3 last;
        float walked, moving, raised, sorry;
        readonly float[] felt = new float[4];

        void Awake()
        {
            contact = GetComponent<ContactId>();
            shapes = Array.ConvertAll(Names, n => Part.HasShape(skin, n) ? Part.Shape(skin, n) : -1);
        }

        public void Appear(string id, bool collides)
        {
            contact.id = id;
            solid.enabled = collides;
            gameObject.SetActive(true);
            last = transform.position;
            moving = raised = sorry = 0f;
        }

        public void Stand(Vector3 position, float heading, bool hailing, bool hand = false, bool apologising = false)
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
            sorry = Mathf.MoveTowards(sorry, apologising ? 1f - moving : 0f, Time.deltaTime * 2.5f);
            Array.Clear(wanted, 0, wanted.Length);
            wanted[a] = (1f - t) * moving;
            wanted[b] = t * moving;
            wanted[Hail] = raised;
            wanted[Sorry] = sorry;
            Pose();
        }

        /// <summary>Sits and shows a feeling. The face and the hands change over about half a second.</summary>
        public void Seat(Vector3 position, Quaternion rotation, Feeling feels)
        {
            transform.SetPositionAndRotation(position, rotation);
            last = position;
            Array.Clear(wanted, 0, wanted.Length);
            float sum = 0f;
            for (int i = 0; i < felt.Length; i++) sum += felt[i] = Mathf.MoveTowards(felt[i], i == (int)feels ? 1f : 0f, Time.deltaTime * 2.2f) + 0.0001f;
            wanted[Sit] = felt[(int)Feeling.Calm] / sum;
            wanted[SitHappy] = felt[(int)Feeling.Happy] / sum;
            wanted[SitScared] = felt[(int)Feeling.Scared] / sum;
            wanted[SitAngry] = felt[(int)Feeling.Angry] / sum;
            Pose();
        }

        void Pose()
        {
            for (int i = 0; i < weight.Length; i++)
            {
                if (shapes[i] < 0 || Mathf.Abs(wanted[i] - weight[i]) < 0.002f) continue;
                weight[i] = wanted[i];
                skin.SetBlendShapeWeight(shapes[i], weight[i] * 100f);
                foreach (SkinnedMeshRenderer badge in badges) badge.SetBlendShapeWeight(shapes[i], weight[i] * 100f);
            }
        }
    }
}
