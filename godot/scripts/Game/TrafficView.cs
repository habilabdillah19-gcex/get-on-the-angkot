using System.Collections.Generic;
using Godot;

namespace Angkot3D
{
    /// <summary>One car, truck, angkot or motorcycle of the traffic.</summary>
    public sealed partial class TrafficBody : Node3D
    {
        /// <summary>Hips of the driver who shouts from the right front window.</summary>
        static readonly Dictionary<string, Vector3> Windows = new Dictionary<string, Vector3>
        {
            { "Car_Taxi", new Vector3(0.64f, 0.70f, 0.05f) }, { "Car_Mpv", new Vector3(0.68f, 0.84f, 0.10f) }, { "Car_Suv", new Vector3(0.70f, 0.94f, 0.10f) },
            { "Car_Angkot", new Vector3(0.54f, 0.96f, 0.60f) }, { "Car_Angkot_02", new Vector3(0.54f, 0.96f, 0.60f) }, { "Car_Truck", new Vector3(0.80f, 1.32f, 1.75f) }
        };

        readonly Models models;
        readonly string model;
        readonly MeshInstance3D brakeGlow, headGlow;
        MeshInstance3D scolder;
        int shake, calm;
        Transform3D from, to;
        readonly float tail;
        /// <summary>Old engines smoke: angkots, trucks and motorcycles.</summary>
        public readonly bool Smokes;
        public Vector3 Pipe { get { return Transform * new Vector3(0.45f, 0.3f, tail); } }

        public TrafficBody(Models models, string model)
        {
            this.models = models;
            this.model = model;
            Node3D body = models.New(model);
            AddChild(body);
            var box = new Aabb();
            foreach (MeshInstance3D m in Models.Meshes(body))
            {
                Aabb part = Models.Within(body, m) * m.Mesh.GetAabb();
                box = box.Size == Vector3.Zero ? part : box.Merge(part);
            }
            tail = box.End.Z;
            Smokes = model.StartsWith("Car_Angkot") || model == "Car_Truck" || model.StartsWith("Rider");
            // forward is -Z
            float front = box.Position.Z, back = box.End.Z, middle = (front + back) / 2f;
            models.Quad(this, "Contact shadow", "Contact shadow", new Vector3(0f, 0.022f, middle), box.Size.X * 1.35f, box.Size.Z * 1.18f);
            brakeGlow = models.Quad(this, "Brake glow", "Brake glow", new Vector3(0f, 0.85f, back + 0.06f), box.Size.X * 1.15f, 0.55f, true);
            headGlow = models.Quad(this, "Head light on road", "Lamp pool", new Vector3(0f, 0.026f, front - 3.4f), 4.4f, 8f);
        }

        static Transform3D Pose(TrafficCar car) { return Space.Pose(car.X, 0f, car.Z, car.Heading); }

        public void Appear(TrafficCar car)
        {
            Transform = from = to = Pose(car);
            Visible = true;
        }

        /// <summary>After every step of the rules.</summary>
        public void Step(TrafficCar car)
        {
            from = to;
            to = Pose(car);
            brakeGlow.Visible = car.BrakeLight;
            bool angry = car.AngryFor > 0f;
            // flashes the head lights while shouting
            headGlow.Visible = !angry || car.AngryFor % 0.5f < 0.25f;
            // whoever talks to the driver of the angkot also leans out, but keeps the arm still
            bool leans = (angry || car.Talking) && Windows.ContainsKey(model);
            if (leans && scolder == null) LeanOut();
            if (scolder == null) return;
            scolder.Visible = leans;
            if (!leans) return;
            scolder.SetBlendShapeValue(shake, angry ? 0.5f + 0.5f * Mathf.Sin(car.AngryFor * 11f) : 0f);
            scolder.SetBlendShapeValue(calm, angry ? 0f : 1f);
        }

        void LeanOut()
        {
            Node3D driver = models.New("Scolder");
            Vector3 w = Windows[model];
            driver.Transform = new Transform3D(Space.Around(-24f, new Vector3(0f, 0f, 1f)), Space.At(w.X, w.Y, w.Z));
            AddChild(driver);
            scolder = Models.Find<MeshInstance3D>(driver, "Scolder_Mesh");
            scolder.CustomAabb = scolder.Mesh.GetAabb().Grow(0.5f);
            shake = AngkotView.Shape(scolder, "Shake");
            calm = AngkotView.Shape(scolder, "Calm");
        }

        public void Refresh(float share) { Transform = from.InterpolateWith(to, share); }
    }

    /// <summary>Shows the traffic of the shift with pooled models.</summary>
    public sealed partial class TrafficView : Node3D
    {
        /// <summary>Which models stand for which kind of traffic.</summary>
        static readonly Dictionary<CarKind, string[]> Kinds = new Dictionary<CarKind, string[]>
        {
            { CarKind.Sedan, new[] { "Car_Taxi" } }, { CarKind.Mpv, new[] { "Car_Mpv" } }, { CarKind.Suv, new[] { "Car_Suv" } }, { CarKind.Truck, new[] { "Car_Truck" } },
            { CarKind.Angkot, new[] { "Car_Angkot", "Car_Angkot_02" } }, { CarKind.Motor, new[] { "Rider_A", "Rider_B", "Rider_C" } }
        };

        readonly Models models;
        readonly Dictionary<string, TrafficBody> shown = new Dictionary<string, TrafficBody>();
        readonly Dictionary<string, string> source = new Dictionary<string, string>();
        readonly Dictionary<string, Stack<TrafficBody>> free = new Dictionary<string, Stack<TrafficBody>>();
        readonly HashSet<string> alive = new HashSet<string>();
        readonly List<string> gone = new List<string>();

        public TrafficView(Models models)
        {
            this.models = models;
            Name = "Traffic";
        }

        /// <summary>After every step of the rules.</summary>
        public void Step(Traffic traffic)
        {
            alive.Clear();
            foreach (TrafficCar car in traffic.Cars)
            {
                alive.Add(car.Id);
                TrafficBody body;
                if (shown.TryGetValue(car.Id, out body)) body.Step(car);
                else Add(car);
            }
            gone.Clear();
            foreach (string id in shown.Keys)
                if (!alive.Contains(id)) gone.Add(id);
            foreach (string id in gone)
            {
                shown[id].Visible = false;
                free[source[id]].Push(shown[id]);
                shown.Remove(id);
                source.Remove(id);
            }
        }

        public void Refresh(float share)
        {
            foreach (TrafficBody b in shown.Values) b.Refresh(share);
        }

        /// <summary>Exhaust pipes of the smoking vehicles closest to a place, nearest first.</summary>
        public void Pipes(Vector3 from, float reach, int count, List<Vector3> found)
        {
            found.Clear();
            foreach (TrafficBody b in shown.Values)
            {
                if (!b.Smokes) continue;
                Vector3 p = b.Pipe;
                float d = p.DistanceSquaredTo(from);
                if (d > reach * reach) continue;
                int i = found.Count;
                while (i > 0 && found[i - 1].DistanceSquaredTo(from) > d) i--;
                if (i >= count) continue;
                found.Insert(i, p);
                if (found.Count > count) found.RemoveAt(count);
            }
        }

        void Add(TrafficCar car)
        {
            string[] choice = Kinds[car.Kind];
            // the same car keeps its look: string hashes differ between runs, so add up the letters
            int sum = 0;
            foreach (char c in car.Id) sum = sum * 31 + c;
            string model = choice[(sum & 0x7fffffff) % choice.Length];
            Stack<TrafficBody> pool;
            if (!free.TryGetValue(model, out pool)) free.Add(model, pool = new Stack<TrafficBody>());
            TrafficBody body;
            if (pool.Count > 0) body = pool.Pop();
            else AddChild(body = new TrafficBody(models, model));
            body.Appear(car);
            body.Step(car);
            shown.Add(car.Id, body);
            source.Add(car.Id, model);
        }
    }
}
