using System;
using System.Collections.Generic;
using Godot;

namespace Angkot3D
{
    /// <summary>One person. Shape keys hold the poses, so there is no skeleton and no animation file.</summary>
    public sealed partial class PersonView : Node3D
    {
        static readonly string[] Names = { "WalkA", "WalkB", "WalkC", "WalkD", "Sit", "Hail", "SitHappy", "SitScared", "SitAngry", "Sorry", "Blink", "Talk", "Smile", "Glum" };
        const int Sit = 4, Hail = 5, SitHappy = 6, SitScared = 7, SitAngry = 8, Sorry = 9, Blink = 10, Talk = 11, Smile = 12, Glum = 13;
        const float Stride = 1.35f;
        readonly List<KeyValuePair<MeshInstance3D, int[]>> skins = new List<KeyValuePair<MeshInstance3D, int[]>>();
        readonly float[] weight = new float[Names.Length], wanted = new float[Names.Length], felt = new float[4];
        Vector3 last;
        float walked, moving, raised, sorry, heading, clock;
        // everybody has a face of their own: some smile by themselves, some look sour, nobody blinks at the same moment
        float faceClock = GD.Randf() * 60f, nextBlink = GD.Randf() * 4f, blink, smile, glum;
        readonly float cheer = GD.Randf() * 1.5f - 0.75f;

        public PersonView(Models models, string model)
        {
            Node3D body = models.New(model);
            AddChild(body);
            foreach (MeshInstance3D m in Models.Meshes(body))
            {
                skins.Add(new KeyValuePair<MeshInstance3D, int[]>(m, Array.ConvertAll(Names, n => AngkotView.Shape(m, n))));
                // poses reach further than the resting mesh
                m.CustomAabb = m.Mesh.GetAabb().Grow(0.5f);
            }
            models.Quad(this, "Contact shadow", "Contact shadow", new Vector3(0f, 0.015f, 0f), 0.75f, 0.75f);
        }

        public void Appear(Vector3 at, float faces)
        {
            last = at;
            heading = faces;
            moving = raised = sorry = 0f;
            Visible = true;
        }

        public void Stand(Vector3 position, float faces, float dt, bool hailing, bool hand = false, bool apologising = false)
        {
            heading = Mathf.LerpAngle(heading, faces, Space.Ease(10f, dt));
            Transform = new Transform3D(Space.Yaw(Mathf.RadToDeg(heading)), position);
            Vector3 step = position - last;
            step.Y = 0f;
            last = position;
            float travelled = step.Length();
            if (travelled < 1f) walked += travelled / Stride;
            moving = Mathf.MoveToward(moving, dt > 0f && travelled / dt > 0.25f ? 1f : 0f, dt * 6f);
            float phase = Mathf.PosMod(walked, 1f) * 4f;
            int a = (int)phase % 4, b = (a + 1) % 4;
            float t = phase - Mathf.Floor(phase);
            clock += dt;
            // an arm held out towards the cars while crossing, a wave while waiting for an angkot
            raised = Mathf.MoveToward(raised, hand ? 0.85f : hailing ? (1f - moving) * (0.75f + 0.25f * Mathf.Sin(clock * 7f)) : 0f, dt * 4f);
            sorry = Mathf.MoveToward(sorry, apologising ? 1f - moving : 0f, dt * 2.5f);
            Array.Clear(wanted, 0, wanted.Length);
            wanted[a] = (1f - t) * moving;
            wanted[b] = t * moving;
            wanted[Hail] = raised;
            wanted[Sorry] = sorry;
            Face(dt, hailing ? 0.7f : cheer, hailing || Chats, sorry);
            Pose();
        }

        /// <summary>Sits and shows a feeling. The face and the hands change over about half a second.</summary>
        public void Seat(Transform3D place, Feeling feels, float dt)
        {
            Transform = place;
            last = place.Origin;
            Array.Clear(wanted, 0, wanted.Length);
            float sum = 0f;
            for (int i = 0; i < felt.Length; i++) sum += felt[i] = Mathf.MoveToward(felt[i], i == (int)feels ? 1f : 0f, dt * 2.2f) + 0.0001f;
            wanted[Sit] = felt[(int)Feeling.Calm] / sum;
            wanted[SitHappy] = felt[(int)Feeling.Happy] / sum;
            wanted[SitScared] = felt[(int)Feeling.Scared] / sum;
            wanted[SitAngry] = felt[(int)Feeling.Angry] / sum;
            // fear and anger have their own face already; an angry passenger complains, the others chat now and then
            Face(dt, feels == Feeling.Calm ? cheer * 0.8f : 0f, feels != Feeling.Scared, 0f, feels == Feeling.Angry);
            Pose();
        }

        /// <summary>Set for people who are speaking to the player.</summary>
        public bool Chats;
        /// <summary>An officer on duty does not smile.</summary>
        public bool Stern;
        /// <summary>Faces move only near this place. Further away nobody sees it, and every change costs the phone work.</summary>
        public static Vector3 Watcher;
        const float Seen = 22f;

        /// <summary>Blinks, moves the lips while talking and wears a mood from -1 sour to 1 cheerful.</summary>
        void Face(float dt, float mood, bool talks, float busy, bool loud = false)
        {
            faceClock += dt;
            if (Position.DistanceSquaredTo(Watcher) > Seen * Seen) return;
            if (Stern) mood = -1f;
            nextBlink -= dt;
            if (nextBlink < 0f)
            {
                nextBlink = 1.8f + GD.Randf() * 3.6f;
                blink = 1f;
            }
            blink = Mathf.Max(0f, blink - dt * 5.5f);
            smile = Mathf.MoveToward(smile, Mathf.Max(0f, mood), dt * 1.5f);
            glum = Mathf.MoveToward(glum, Mathf.Max(0f, -mood), dt * 1.5f);
            // sentences with pauses in between, syllables inside them
            bool sentence = Chats || loud ? Mathf.Sin(faceClock * 1.9f) > -0.5f : Mathf.Sin(faceClock * 0.61f) + Mathf.Sin(faceClock * 0.23f) > 1.1f;
            wanted[Blink] = blink > 0.5f ? 2f - 2f * blink : 2f * blink;
            wanted[Talk] = talks && sentence ? 0.5f + 0.5f * Mathf.Sin(faceClock * 17f) * Mathf.Sin(faceClock * 5.3f) : 0f;
            wanted[Smile] = smile * (1f - busy);
            wanted[Glum] = glum * (1f - busy);
        }

        void Pose()
        {
            for (int i = 0; i < weight.Length; i++)
            {
                if (Mathf.Abs(wanted[i] - weight[i]) < 0.004f) continue;
                weight[i] = wanted[i];
                foreach (KeyValuePair<MeshInstance3D, int[]> skin in skins)
                    if (skin.Value[i] >= 0) skin.Key.SetBlendShapeValue(skin.Value[i], weight[i]);
            }
        }
    }

    /// <summary>Passengers and pedestrians of the shift, pooled per look.</summary>
    public sealed partial class PeopleView : Node3D
    {
        const float Pavement = 0.16f;
        const int Looks = 8;
        readonly Models models;
        readonly AngkotView angkot;
        readonly RouteMap map;
        readonly Dictionary<string, PersonView> shown = new Dictionary<string, PersonView>();
        readonly Dictionary<string, int> look = new Dictionary<string, int>();
        readonly Stack<PersonView>[] free = new Stack<PersonView>[Looks];
        readonly HashSet<string> alive = new HashSet<string>();
        readonly List<string> gone = new List<string>();
        readonly PersonView guard, walker;

        public PeopleView(Models models, AngkotView angkot, RouteMap map)
        {
            this.models = models;
            this.angkot = angkot;
            this.map = map;
            Name = "People";
            for (int i = 0; i < free.Length; i++) free[i] = new Stack<PersonView>();
            AddChild(guard = new PersonView(models, "Officer") { Stern = true });
            AddChild(walker = new PersonView(models, "Driver_Foot") { Visible = false });
        }

        public void Sync(Shift shift, float dt)
        {
            alive.Clear();
            PersonView.Watcher = angkot.Position;
            foreach (Pedestrian p in shift.People.People) Get(p.Id, p.Look, p.X, p.Z, p.Heading).Stand(Ground(p.X, p.Z), p.Heading, dt, false, p.Hand);
            foreach (Pedestrian p in shift.People.Left) Get(p.Id, p.Look, p.X, p.Z, p.Heading).Stand(Ground(p.X, p.Z), p.Heading, dt, false);
            foreach (Pedestrian p in shift.Strollers.People) Get(p.Id, p.Look, p.X, p.Z, p.Heading).Stand(Ground(p.X, p.Z), p.Heading, dt, false);
            foreach (Passenger p in shift.Passengers.All)
            {
                if (p.state == PassengerState.Completed || p.state == PassengerState.Abandoned) continue;
                PersonView person = Get(p.id, p.look, p.x, p.z, p.heading);
                if (p.Inside) person.Seat(angkot.Seat(p.seatIndex) * new Transform3D(Facing(p.seatIndex), Vector3.Zero), p.Feeling, dt);
                else person.Stand(Ground(p.x, p.z), p.heading, dt, p.state == PassengerState.Hailing);
            }
            Driver(shift, dt);
            Patrol patrol = shift.Patrol;
            guard.Stand(Ground(patrol.X, patrol.Z), patrol.Heading, dt, patrol.State == PatrolState.Ordering);
            gone.Clear();
            foreach (string id in shown.Keys)
                if (!alive.Contains(id)) gone.Add(id);
            foreach (string id in gone)
            {
                shown[id].Visible = false;
                free[look[id]].Push(shown[id]);
                shown.Remove(id);
                look.Remove(id);
            }
        }

        /// <summary>The driver out on the street, on the way to somebody or with them.</summary>
        void Driver(Shift shift, float dt)
        {
            if (!shift.DriverOut)
            {
                walker.Visible = false;
                return;
            }
            Encounter e = shift.Encounter;
            if (!walker.Visible) walker.Appear(Ground(e.X, e.Z), e.Heading);
            walker.Chats = !e.Moving;
            walker.Stand(Ground(e.X, e.Z), e.Heading, dt, false, false, e.Fault && !e.Moving);
        }

        /// <summary>Seat 1 looks forward, the two benches face the aisle.</summary>
        static Basis Facing(int seat) { return Space.Yaw(seat == 0 ? 0f : seat <= 5 ? -90f : 90f); }

        PersonView Get(string id, int wanted, float x, float z, float heading)
        {
            alive.Add(id);
            PersonView person;
            if (shown.TryGetValue(id, out person)) return person;
            int k = (wanted & 0x7fffffff) % Looks;
            if (free[k].Count > 0) person = free[k].Pop();
            else AddChild(person = new PersonView(models, "Person_" + (k + 1)));
            person.Appear(Ground(x, z), heading);
            shown.Add(id, person);
            look.Add(id, k);
            return person;
        }

        Vector3 Ground(float x, float z)
        {
            bool road = Mathf.Abs(x) < map.roadHalfWidth;
            if (!road) foreach (MapRect r in map.roads) road |= r.Contains(x, z);
            foreach (MapRect r in map.forecourts) road |= r.Contains(x, z);
            return Space.At(x, road ? 0f : Pavement, z);
        }
    }
}
