using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Angkot3D
{
    /// <summary>
    /// The street with its buildings, trees, lamps and traffic lights. The route is 9 km long, a phone draws about
    /// 500 m of it at a time in stretches of 100 m. Fog and trees hide where it ends.
    /// </summary>
    public sealed partial class Street : Node3D
    {
        const float Step = 100f, Behind = 160f, Ahead = 340f, Pavement = 0.16f;

        /// <summary>One material of a building of the kit, read back once so that another thread can work with it.</summary>
        sealed class Shape
        {
            public Material Material;
            public Vector3[] Points, Normals;
            public float[] Tangents;
            public Vector2[] Uv;
            public int[] Corners;
        }

        /// <summary>A building of the kit or a cart, standing somewhere.</summary>
        readonly struct Piece
        {
            public readonly List<Shape> Shapes;
            public readonly Transform3D At;
            public Piece(List<Shape> shapes, Transform3D at) { Shapes = shapes; At = at; }
        }

        /// <summary>Everything of one material in a stretch.</summary>
        sealed class Batch
        {
            public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<float> Tangents = new List<float>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<int> Corners = new List<int>();
        }

        sealed class Stretch
        {
            public float MinZ, MaxZ;
            /// <summary>Long pieces and repeated ones: always loaded, only switched on and off.</summary>
            public readonly List<Node3D> Fixed = new List<Node3D>();
            /// <summary>Joined into one mesh per material shortly before the angkot gets there.</summary>
            public readonly List<Piece> Pieces = new List<Piece>();
            public MeshInstance3D Joined;
            public Task<Dictionary<Material, Batch>> Work;
        }

        sealed class Pole
        {
            public MapSignal Signal;
            public bool Cross;
            public Node3D Red, Yellow, Green;
        }

        public sealed class Shop
        {
            public Vector3 At;
            public Color Color;
            public float Range;
        }

        readonly List<Stretch> stretches = new List<Stretch>();
        readonly SortedDictionary<int, Stretch> grid = new SortedDictionary<int, Stretch>();
        readonly List<Pole> poles = new List<Pole>();
        readonly RouteMap map;
        /// <summary>Lamp heads along the street, and lights of shops, stops and yards.</summary>
        public readonly List<Vector3> Lamps = new List<Vector3>();
        public readonly List<Shop> Shops = new List<Shop>();

        public Street(Models models, RouteMap map)
        {
            this.map = map;
            Name = "Street";
            foreach (string name in new[] { "Route_Ground", "Route_Places", "Kapten_Muslihat" }) AddGround(models, name);

            GameData.PropTable table = GameData.Props();
            var repeated = new Dictionary<(int, string), List<Transform3D>>();
            var kits = new Dictionary<string, List<Piece>>();
            foreach (GameData.Prop p in table.props)
            {
                var pose = new Transform3D(Space.Yaw(p.yaw) * Basis.FromScale(new Vector3(p.scale * p.stretch, p.scale, p.scale * p.deep)), Space.At(p.x, OnPavement(p.x, p.z) ? Pavement : 0f, p.z));
                int k = Mathf.FloorToInt(p.z / Step);
                if (p.model == "TrafficSignal") AddPole(models, p, pose, At(k));
                else if (p.model == "Tree" || p.model == "StreetLamp")
                {
                    if (!repeated.TryGetValue((k, p.model), out List<Transform3D> all)) repeated.Add((k, p.model), all = new List<Transform3D>());
                    all.Add(pose);
                }
                else
                {
                    if (!kits.TryGetValue(p.model, out List<Piece> parts))
                    {
                        Node3D sample = models.New(p.model);
                        kits.Add(p.model, parts = new List<Piece>());
                        foreach (MeshInstance3D m in Models.Meshes(sample)) parts.Add(new Piece(Read(m.Mesh), Models.Within(sample, m)));
                        sample.Free();
                    }
                    foreach (Piece part in parts) At(k).Pieces.Add(new Piece(part.Shapes, pose * part.At));
                }
            }
            foreach (KeyValuePair<(int, string), List<Transform3D>> group in repeated) AddMany(models, group.Key.Item2, group.Value, At(group.Key.Item1));

            foreach (StopZone s in map.stops)
            {
                if (s.Kind == StopKind.Restricted) continue;
                bool fuel = s.Kind == StopKind.Fuel;
                Shops.Add(new Shop { At = Space.At(fuel ? s.x : s.waitX, fuel ? 4.6f : 2.6f, s.z), Color = fuel ? new Color(0.88f, 0.95f, 1f) : new Color(1f, 0.82f, 0.58f), Range = fuel ? 12f : 7f });
            }
            foreach (GameData.Flood f in table.floods) Shops.Add(new Shop { At = Space.At(f.x, f.y, f.z), Color = f.cool ? new Color(0.88f, 0.95f, 1f) : new Color(1f, 0.84f, 0.6f), Range = 13f });
        }

        bool OnPavement(float x, float z)
        {
            foreach (MapRect r in map.sidewalks) if (r.Contains(x, z)) return true;
            foreach (MapRect r in map.parks) if (r.Contains(x, z)) return true;
            return false;
        }

        Stretch At(int k)
        {
            if (grid.TryGetValue(k, out Stretch s)) return s;
            grid.Add(k, s = new Stretch { MinZ = k * Step, MaxZ = (k + 1) * Step });
            stretches.Add(s);
            return s;
        }

        void AddGround(Models models, string name)
        {
            Node3D whole = models.New(name);
            foreach (MeshInstance3D m in new List<MeshInstance3D>(Models.Meshes(whole)))
            {
                Transform3D place = Models.Within(whole, m);
                Aabb box = place * m.Mesh.GetAabb();
                m.GetParent().RemoveChild(m);
                m.Owner = null;
                m.Transform = place;
                AddChild(m);
                string id = m.Name;
                // seen flat on, or too far away for the shadow distance
                if (id.StartsWith("Road_", StringComparison.Ordinal) || id.StartsWith("Skyline_", StringComparison.Ordinal) || id == "Lots_Ground") m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                float near = -box.End.Z, far = -box.Position.Z;
                Stretch s;
                if (far - near > 1.6f * Step) stretches.Add(s = new Stretch { MinZ = near, MaxZ = far });
                else s = At(Mathf.FloorToInt((near + far) / 2f / Step));
                s.MinZ = Mathf.Min(s.MinZ, near);
                s.MaxZ = Mathf.Max(s.MaxZ, far);
                s.Fixed.Add(m);
            }
            whole.Free();
        }

        void AddPole(Models models, GameData.Prop p, Transform3D pose, Stretch s)
        {
            Node3D pole = models.New("TrafficSignal");
            pole.Transform = pose;
            AddChild(pole);
            s.Fixed.Add(pole);
            poles.Add(new Pole { Signal = map.Signal(p.signal), Cross = p.cross, Red = Models.Find<Node3D>(pole, "Signal_Red"), Yellow = Models.Find<Node3D>(pole, "Signal_Yellow"), Green = Models.Find<Node3D>(pole, "Signal_Green") });
        }

        void AddMany(Models models, string name, List<Transform3D> places, Stretch s)
        {
            Node3D sample = models.New(name);
            if (name == "StreetLamp")
            {
                Vector3 head = Models.Within(sample, Models.Find<Node3D>(sample, "LampHead")).Origin;
                foreach (Transform3D p in places) Lamps.Add(p * head);
                models.Quad(sample, "Pool", "Lamp pool", new Vector3(head.X, 0.03f, head.Z), 11f, 13f);
            }
            foreach (MeshInstance3D m in Models.Meshes(sample))
            {
                Transform3D inside = Models.Within(sample, m);
                var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = m.Mesh, InstanceCount = places.Count };
                for (int i = 0; i < places.Count; i++) many.SetInstanceTransform(i, places[i] * inside);
                var node = new MultiMeshInstance3D { Name = name + " " + s.MinZ, Multimesh = many, MaterialOverride = m.MaterialOverride, CastShadow = m.CastShadow };
                AddChild(node);
                s.Fixed.Add(node);
            }
            sample.Free();
        }

        static List<Shape> Read(Mesh mesh)
        {
            var shapes = new List<Shape>();
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            {
                Godot.Collections.Array a = mesh.SurfaceGetArrays(i);
                shapes.Add(new Shape
                {
                    Material = mesh.SurfaceGetMaterial(i), Points = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(), Normals = a[(int)Mesh.ArrayType.Normal].AsVector3Array(),
                    Tangents = a[(int)Mesh.ArrayType.Tangent].AsFloat32Array(), Uv = a[(int)Mesh.ArrayType.TexUV].AsVector2Array(), Corners = a[(int)Mesh.ArrayType.Index].AsInt32Array()
                });
            }
            return shapes;
        }

        /// <summary>Joins the buildings of a stretch, one batch per material. Runs on another thread and does not touch the engine.</summary>
        static Dictionary<Material, Batch> Join(List<Piece> pieces)
        {
            var batches = new Dictionary<Material, Batch>();
            foreach (Piece p in pieces)
            {
                Basis turn = p.At.Basis, normal = turn.Inverse().Transposed();
                foreach (Shape s in p.Shapes)
                {
                    if (!batches.TryGetValue(s.Material, out Batch b)) batches.Add(s.Material, b = new Batch());
                    int first = b.Points.Count;
                    foreach (Vector3 v in s.Points) b.Points.Add(p.At * v);
                    foreach (Vector3 n in s.Normals) b.Normals.Add((normal * n).Normalized());
                    b.Uv.AddRange(s.Uv);
                    for (int i = 0; i + 3 < s.Tangents.Length; i += 4)
                    {
                        Vector3 t = (turn * new Vector3(s.Tangents[i], s.Tangents[i + 1], s.Tangents[i + 2])).Normalized();
                        b.Tangents.Add(t.X);
                        b.Tangents.Add(t.Y);
                        b.Tangents.Add(t.Z);
                        b.Tangents.Add(s.Tangents[i + 3]);
                    }
                    foreach (int c in s.Corners) b.Corners.Add(first + c);
                }
            }
            return batches;
        }

        static ArrayMesh Upload(Dictionary<Material, Batch> batches)
        {
            var joined = new ArrayMesh();
            foreach (KeyValuePair<Material, Batch> item in batches)
            {
                Batch b = item.Value;
                var a = new Godot.Collections.Array();
                a.Resize((int)Mesh.ArrayType.Max);
                a[(int)Mesh.ArrayType.Vertex] = b.Points.ToArray();
                a[(int)Mesh.ArrayType.Normal] = b.Normals.ToArray();
                if (b.Tangents.Count == b.Points.Count * 4) a[(int)Mesh.ArrayType.Tangent] = b.Tangents.ToArray();
                if (b.Uv.Count == b.Points.Count) a[(int)Mesh.ArrayType.TexUV] = b.Uv.ToArray();
                a[(int)Mesh.ArrayType.Index] = b.Corners.ToArray();
                joined.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a, null, null, (Mesh.ArrayFormat)(long)Mesh.ArrayFormat.FlagCompressAttributes);
                joined.SurfaceSetMaterial(joined.GetSurfaceCount() - 1, item.Key);
            }
            return joined;
        }

        /// <summary>Switches the stretches around z on. With wait the buildings are there at once, for a start or a jump.</summary>
        public void Show(float z, bool wait = false)
        {
            bool uploaded = false;
            foreach (Stretch s in stretches)
            {
                bool near = s.MaxZ > z - Behind && s.MinZ < z + Ahead;
                foreach (Node3D n in s.Fixed) if (n.Visible != near) n.Visible = near;
                if (s.Pieces.Count == 0) continue;
                bool soon = s.MaxZ > z - Behind - 80f && s.MinZ < z + Ahead + 80f;
                if (soon && s.Joined == null)
                {
                    if (s.Work == null) s.Work = Task.Run(() => Join(s.Pieces));
                    if (wait || s.Work.IsCompleted && !uploaded)
                    {
                        s.Joined = new MeshInstance3D { Name = "Buildings " + s.MinZ, Mesh = Upload(s.Work.GetAwaiter().GetResult()) };
                        s.Work = null;
                        AddChild(s.Joined);
                        // one stretch per picture, so that the ride does not stutter
                        if (!wait) uploaded = true;
                    }
                }
                else if (!soon && s.Joined != null)
                {
                    s.Joined.QueueFree();
                    s.Joined = null;
                }
                if (s.Joined != null) s.Joined.Visible = near;
            }
        }

        public void Lights(SignalController lights)
        {
            foreach (Pole p in poles)
            {
                Light now = lights.Of(p.Signal, p.Cross);
                p.Red.Visible = now == Light.Red;
                p.Yellow.Visible = now == Light.Yellow;
                p.Green.Visible = now == Light.Green;
            }
        }
    }
}
