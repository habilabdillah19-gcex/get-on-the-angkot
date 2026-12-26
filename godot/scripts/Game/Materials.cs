using System;
using System.Collections.Generic;
using Godot;

namespace Angkot3D
{
    /// <summary>
    /// Turns art/materials.json into materials and puts them on imported models. The Blender scripts read the same
    /// file, so previews and game share one set of values.
    /// </summary>
    public sealed class Materials
    {
        const float MaxGlow = 9f;

        public sealed class Spec
        {
            public string name = "", albedo = "", normal = "", roughness = "", shader = "";
            public float[] color = { 1f, 1f, 1f };
            public float smoothness, metallic, emission, night = -1f, alpha, rust, dust, moss;
            public bool cutout, unlit, additive, nightOnly, wet;
        }

        sealed class Table { public Spec[] materials = new Spec[0]; }

        /// <summary>A material whose glow follows the time of day.</summary>
        sealed class Glow
        {
            public StandardMaterial3D Material;
            public float Dusk, Night;
            public bool Pool;
        }

        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        readonly List<Glow> glows = new List<Glow>();
        readonly List<StandardMaterial3D> ground = new List<StandardMaterial3D>();
        readonly List<ShaderMaterial> roads = new List<ShaderMaterial>(), paints = new List<ShaderMaterial>();
        readonly HashSet<Mesh> dressed = new HashSet<Mesh>();

        public Materials()
        {
            Spec[] all = GameData.Read<Table>("art/materials").materials;
            if (GameData.Route == "07")
            {
                // the angkots of this route are green over white and say 07
                Array.Find(all, s => s.name == "Signs").albedo = "Signs_07.png";
                Array.Find(all, s => s.name == "Angkot blue").color = Array.Find(all, s => s.name == "Angkot white").color;
            }
            foreach (Spec spec in all) materials.Add(spec.name, spec.shader.Length > 0 ? Worn(spec) : Make(spec));
        }

        public StandardMaterial3D this[string name] { get { return (StandardMaterial3D)Any(name); } }

        Material Any(string name)
        {
            Material found;
            if (!materials.TryGetValue(name, out found)) throw new InvalidOperationException("Material '" + name + "' is not in materials.json");
            return found;
        }

        static Texture2D Picture(string file) { return GD.Load<Texture2D>("res://art/textures/" + file); }

        /// <summary>Car paint and asphalt with their age: see the shader of that name.</summary>
        ShaderMaterial Worn(Spec spec)
        {
            var m = new ShaderMaterial { ResourceName = spec.name, Shader = GD.Load<Shader>("res://art/shaders/" + spec.shader + ".gdshader") };
            if (spec.shader == "leaves")
            {
                // brighter than 1, so it stays linear
                m.SetShaderParameter("tint", new Vector4(spec.color[0], spec.color[1], spec.color[2], 1f));
                m.SetShaderParameter("albedo", Picture(spec.albedo));
                return m;
            }
            if (spec.shader == "grime")
            {
                m.SetShaderParameter("tint", new Vector4(spec.color[0], spec.color[1], spec.color[2], 1f));
                m.SetShaderParameter("wear", Picture("Wear.png"));
                if (spec.albedo.Length > 0) m.SetShaderParameter("albedo", Picture(spec.albedo));
                if (spec.normal.Length > 0) m.SetShaderParameter("bumps", Picture(spec.normal));
                if (spec.roughness.Length > 0) m.SetShaderParameter("rough", Picture(spec.roughness));
                m.SetShaderParameter("smoothness", spec.roughness.Length > 0 ? 0f : spec.smoothness);
                m.SetShaderParameter("dirt", spec.dust);
                m.SetShaderParameter("moss", spec.moss);
                if (spec.wet) roads.Add(m);
                return m;
            }
            m.SetShaderParameter("tint", new Color(spec.color[0], spec.color[1], spec.color[2]).LinearToSrgb());
            m.SetShaderParameter("wear", Picture("Wear.png"));
            if (spec.shader == "road")
            {
                m.SetShaderParameter("albedo", Picture("Asphalt.jpg"));
                m.SetShaderParameter("bumps", Picture("Asphalt_N.jpg"));
                m.SetShaderParameter("rough", Picture("Asphalt_R.png"));
                m.SetShaderParameter("paint", spec.name == "Asphalt" ? 0f : 1f);
                roads.Add(m);
                return m;
            }
            m.SetShaderParameter("smoothness", spec.smoothness);
            m.SetShaderParameter("metal", spec.metallic);
            m.SetShaderParameter("rust", spec.rust);
            m.SetShaderParameter("dust", spec.dust);
            paints.Add(m);
            return m;
        }

        StandardMaterial3D Make(Spec spec)
        {
            // colours are linear in the table, Godot expects sRGB
            Color tint = new Color(spec.color[0], spec.color[1], spec.color[2]).LinearToSrgb();
            bool glass = spec.alpha > 0f;
            tint.A = glass ? spec.alpha : 1f;
            var m = new StandardMaterial3D { ResourceName = spec.name, AlbedoColor = tint, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
            if (spec.albedo.Length > 0) m.AlbedoTexture = Picture(spec.albedo);
            if (glass) m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            if (spec.additive) m.BlendMode = BaseMaterial3D.BlendModeEnum.Add;
            if (spec.cutout)
            {
                m.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
                m.AlphaScissorThreshold = 0.45f;
            }
            if (spec.cutout || spec.unlit) m.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            if (spec.unlit)
            {
                m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
                m.DisableFog = spec.additive;
                if (spec.nightOnly) glows.Add(new Glow { Material = m, Pool = true, Dusk = 0f, Night = tint.A });
                return m;
            }

            m.Metallic = spec.metallic;
            m.Roughness = 1f - spec.smoothness;
            if (spec.roughness.Length > 0)
            {
                m.Roughness = 1f;
                m.RoughnessTexture = Picture(spec.roughness);
                m.RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Red;
            }
            if (spec.normal.Length > 0)
            {
                m.NormalEnabled = true;
                m.NormalTexture = Picture(spec.normal);
            }
            if (spec.wet) ground.Add(m);
            float night = spec.night >= 0f ? spec.night : spec.emission;
            if (spec.emission <= 0f && night <= 0f) return m;
            m.EmissionEnabled = true;
            m.Emission = new Color(tint.R, tint.G, tint.B);
            m.EmissionEnergyMultiplier = Mathf.Min(spec.emission, MaxGlow);
            if (spec.albedo.Length > 0)
            {
                m.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply;
                m.EmissionTexture = m.AlbedoTexture;
            }
            if (night != spec.emission) glows.Add(new Glow { Material = m, Dusk = Mathf.Min(spec.emission, MaxGlow), Night = Mathf.Min(night, MaxGlow) });
            return m;
        }

        /// <summary>Lit windows, signs and pools of lamp light grow with the dark.</summary>
        public void SetNight(float n)
        {
            foreach (Glow g in glows)
            {
                float v = Mathf.Lerp(g.Dusk, g.Night, n);
                if (!g.Pool)
                {
                    g.Material.EmissionEnergyMultiplier = v;
                    continue;
                }
                Color c = g.Material.AlbedoColor;
                c.A = v;
                g.Material.AlbedoColor = c;
            }
        }

        /// <summary>Dirt and rust sit low on a car, so the paint must know where the floor is.</summary>
        public void SetGround(float y) { foreach (ShaderMaterial m in paints) m.SetShaderParameter("ground", y); }

        public void SetWet(float wet)
        {
            foreach (ShaderMaterial m in roads) m.SetShaderParameter("wet", wet);
            foreach (StandardMaterial3D m in ground)
            {
                if (!m.HasMeta("dry")) m.SetMeta("dry", m.Roughness);
                m.Roughness = m.GetMeta("dry").AsSingle() * Mathf.Lerp(1f, 0.45f, wet);
            }
        }

        /// <summary>Replaces every imported material by the one with the same name.</summary>
        public void Dress(Node node)
        {
            if (node is MeshInstance3D part && dressed.Add(part.Mesh))
                for (int i = 0; i < part.Mesh.GetSurfaceCount(); i++)
                {
                    Material imported = part.Mesh.SurfaceGetMaterial(i);
                    if (imported == null) throw new InvalidOperationException("Empty material slot on " + part.Name);
                    part.Mesh.SurfaceSetMaterial(i, Any(imported.ResourceName));
                }
            foreach (Node child in node.GetChildren()) Dress(child);
        }
    }

    /// <summary>Makes nodes from the imported models, dressed and facing forward.</summary>
    public sealed class Models
    {
        public readonly Materials Materials = new Materials();
        readonly Dictionary<string, PackedScene> loaded = new Dictionary<string, PackedScene>();

        /// <summary>A node that looks along the road, with the model inside.</summary>
        public Node3D New(string name)
        {
            PackedScene scene;
            if (!loaded.TryGetValue(name, out scene)) loaded.Add(name, scene = GD.Load<PackedScene>("res://art/models/" + name + ".fbx"));
            var model = scene.Instantiate<Node3D>();
            Materials.Dress(model);
            var frame = new Node3D { Name = name };
            // imported models look the other way
            model.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi), Vector3.Zero) * model.Transform;
            frame.AddChild(model);
            return frame;
        }

        /// <summary>A flat picture lying on the ground, or standing across the road.</summary>
        public MeshInstance3D Quad(Node3D parent, string name, string material, Vector3 at, float wide, float deep, bool standing = false)
        {
            var quad = new MeshInstance3D
            {
                Name = name, Position = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Mesh = new PlaneMesh { Size = new Vector2(wide, deep), Orientation = standing ? PlaneMesh.OrientationEnum.Z : PlaneMesh.OrientationEnum.Y },
                MaterialOverride = Materials[material]
            };
            parent.AddChild(quad);
            return quad;
        }

        public static T Find<T>(Node root, string name) where T : Node
        {
            // Godot cannot keep a dot in a name
            if (root.FindChild(name.Replace('.', '_'), true, false) is T found) return found;
            throw new InvalidOperationException("'" + name + "' not found in " + root.Name);
        }

        public static IEnumerable<MeshInstance3D> Meshes(Node root)
        {
            if (root is MeshInstance3D m) yield return m;
            foreach (Node child in root.GetChildren())
                foreach (MeshInstance3D inner in Meshes(child)) yield return inner;
        }

        /// <summary>Where a node stands inside a parent further up, also before both are in the scene.</summary>
        public static Transform3D Within(Node3D root, Node3D node)
        {
            Transform3D t = Transform3D.Identity;
            for (Node3D n = node; n != root; n = n.GetParent<Node3D>()) t = n.Transform * t;
            return t;
        }
    }
}
