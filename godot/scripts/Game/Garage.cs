using System.Collections.Generic;
using Godot;

namespace Angkot3D
{
    /// <summary>What the garage page is about, in the order of its words. Cockpit is the view behind the settings.</summary>
    public enum Spot { Angkot, Engine, Brakes, Seats, Route, Money, Career, Cockpit }

    /// <summary>
    /// The workshop behind the menu: a dark hall with light tubes, a polished floor and the angkot in the middle. It
    /// stands far below the street, which is hidden meanwhile.
    /// </summary>
    public sealed partial class Garage : Node3D
    {
        internal static readonly Vector3 Below = new Vector3(0f, -400f, 0f);
        const uint Under = 2;
        const float Wide = 6.4f, Deep = 8.5f, High = 4.3f;
        /// <summary>Where the camera stands: angle from the nose, height, distance, and what it looks at.</summary>
        readonly struct View
        {
            public readonly float Angle, Height, Far;
            public readonly Vector3 At;
            public View(float angle, float height, float far, Vector3 at) { Angle = angle; Height = height; Far = far; At = at; }
        }
        static readonly View[] Views =
        {
            new View(36f, 1.3f, 8.1f, Space.At(0.2f, 0.75f, 0.55f)), new View(16f, 1.15f, 3.5f, Space.At(0.1f, 0.72f, 1.5f)), new View(58f, 0.62f, 3.0f, Space.At(0.7f, 0.42f, 1.2f)),
            new View(-58f, 1.5f, 3.1f, Space.At(-0.35f, 0.95f, 0.1f)), new View(158f, 1.5f, 5.0f, Space.At(0f, 0.95f, -1.2f)), new View(74f, 1.45f, 3.4f, Space.At(0.5f, 1.05f, 0.6f)), new View(20f, 1.4f, 4.4f, Space.At(0.75f, 0.95f, 0.9f))
        };

        readonly AngkotView angkot;
        readonly PersonView driver;
        readonly Transform3D stand;
        View now;
        float turned, drift, door;
        bool snap;
        /// <summary>Goes to the next place without gliding.</summary>
        public void Snap() { snap = true; }

        /// <summary>Degrees the player has turned the angkot with a finger.</summary>
        public float Turned { set { turned = value; } get { return turned; } }

        public Garage(Models models, AngkotView angkot, RouteMap map)
        {
            this.angkot = angkot;
            Name = "Garage";
            Position = Below;
            stand = new Transform3D(Basis.Identity, Below);
            now = Views[0];
            Room(models, map);
            // the floor is polished: the same angkot upside down below it, seen through the dark
            Node3D copy = models.New("Angkot");
            copy.Scale = new Vector3(1f, -1f, 1f);
            AddChild(copy);
            foreach (MeshInstance3D m in Models.Meshes(copy))
            {
                m.Layers = Under;
                m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                if (m.Name.ToString().StartsWith("Damage") || m.Name.ToString().StartsWith("Lamp_") || m.Name == "ANGKOT_DriverArms" || m.Name.ToString().StartsWith("Tell_")) m.Visible = false;
            }
            AddChild(driver = new PersonView(models, "Driver_Foot"));
            driver.Appear(Space.At(1.45f, 0f, 1.2f), 0.5f);
            Visible = false;
        }

        void Room(Models models, RouteMap map)
        {
            var floor = new StandardMaterial3D { AlbedoColor = new Color(0.055f, 0.06f, 0.066f, 0.93f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.28f, NormalEnabled = true, NormalTexture = GD.Load<Texture2D>("res://art/textures/Plaster_Grey_N.jpg"), NormalScale = 0.25f, Uv1Scale = new Vector3(5f, 7f, 1f) };
            AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(Wide * 2f, Deep * 2f) }, MaterialOverride = floor, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            var under = new StandardMaterial3D { AlbedoColor = new Color(0.02f, 0.022f, 0.025f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
            Box(under, 0f, -5f, 0f, Wide * 4f, 0.1f, Deep * 4f);
            Material wall = Tiled("Plaster_Worn", new Color(0.36f, 0.4f, 0.42f)), low = Plain(new Color(0.05f, 0.2f, 0.16f), 0.45f), dark = Plain(new Color(0.05f, 0.055f, 0.06f), 0.7f);
            foreach (float x in new[] { -Wide, Wide })
            {
                Box(wall, x, High / 2f, 0f, 0.2f, High, Deep * 2f);
                Box(low, x * 0.99f, 0.6f, 0f, 0.14f, 1.2f, Deep * 2f);
            }
            foreach (float z in new[] { -Deep, Deep }) Box(wall, 0f, High / 2f, z, Wide * 2f, High, 0.2f);
            Box(dark, 0f, High, 0f, Wide * 2f, 0.1f, Deep * 2f);
            for (float z = -Deep + 1.4f; z < Deep; z += 2.8f) Box(dark, 0f, High - 0.22f, z, Wide * 2f, 0.34f, 0.16f);
            // roller doors in front and behind
            Material shutter = Tiled("Shutter", new Color(0.5f, 0.54f, 0.56f));
            foreach (float z in new[] { -Deep + 0.14f, Deep - 0.14f }) Box(shutter, 0f, 1.6f, z, 4.6f, 3.2f, 0.06f);

            // light tubes along the hall
            var tube = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.9f, 0.97f, 1f) * 3.2f };
            var warm = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1f, 0.72f, 0.3f) * 2.6f };
            foreach (float x in new[] { -1.9f, 1.9f }) foreach (float z in new[] { -3.4f, 0f, 3.4f }) Box(tube, x, High - 0.5f, z, 0.1f, 0.06f, 2.6f);
            foreach (float x in new[] { -Wide + 0.13f, Wide - 0.13f }) Box(warm, x, 1.24f, 0f, 0.03f, 0.035f, Deep * 1.7f);

            Things(models, map);
            Lamp(new Vector3(-1.9f, High - 0.6f, 1.6f), new Color(0.88f, 0.95f, 1f), 7f, 8.5f, true);
            Lamp(new Vector3(1.9f, High - 0.6f, -1.6f), new Color(0.88f, 0.95f, 1f), 7f, 8.5f, false);
            Lamp(new Vector3(3.4f, 1.5f, -3.4f), new Color(1f, 0.75f, 0.4f), 4.2f, 7f, false);
            Lamp(new Vector3(-4.6f, 1.2f, 0.6f), new Color(1f, 0.7f, 0.36f), 3f, 6f, false);
            // the copy below has its own light, from below
            foreach (float z in new[] { -2.5f, 2.5f })
                AddChild(new OmniLight3D { Position = new Vector3(z * 0.8f, -3.2f, z), LightColor = new Color(0.85f, 0.93f, 1f), LightEnergy = 4.5f, OmniRange = 8f, LightCullMask = Under });
            AddChild(new ReflectionProbe { Position = new Vector3(0f, 1.6f, 0f), Size = new Vector3(Wide * 2f, High * 2f, Deep * 2f), BoxProjection = true, Interior = true, CullMask = 4, UpdateMode = ReflectionProbe.UpdateModeEnum.Once, AmbientMode = ReflectionProbe.AmbientModeEnum.Disabled });
        }

        void Lamp(Vector3 at, Color color, float energy, float range, bool shadow)
        {
            AddChild(new OmniLight3D { Position = at, LightColor = color, LightEnergy = energy, OmniRange = range, OmniAttenuation = 1.2f, ShadowEnabled = shadow, LightCullMask = ~Under, LightSize = 0.3f });
        }

        void Things(Models models, RouteMap map)
        {
            Material red = Plain(new Color(0.42f, 0.035f, 0.03f), 0.35f), steel = Plain(new Color(0.3f, 0.32f, 0.34f), 0.35f, 0.8f), blue = Plain(new Color(0.03f, 0.13f, 0.36f), 0.45f), wood = Plain(new Color(0.24f, 0.13f, 0.06f), 0.8f), rubber = Plain(new Color(0.02f, 0.02f, 0.022f), 0.85f);
            // tool chest, work bench with a vice, oil drums and old tyres along the walls
            Box(red, 5.7f, 0.55f, -2.6f, 0.9f, 1.1f, 1.5f);
            for (int i = 0; i < 5; i++) Box(steel, 5.23f, 0.2f + i * 0.2f, -2.6f, 0.03f, 0.03f, 1.2f);
            Box(wood, 5.7f, 0.9f, 1.4f, 1.0f, 0.08f, 3.2f);
            foreach (float z in new[] { -0.1f, 2.9f }) Box(steel, 5.7f, 0.43f, z, 0.9f, 0.86f, 0.08f);
            Box(steel, 5.4f, 1.05f, 2.2f, 0.22f, 0.22f, 0.3f);
            Box(blue, 5.8f, 1.12f, 0.5f, 0.5f, 0.36f, 0.6f);
            foreach (Vector2 p in new[] { new Vector2(-5.6f, -5.2f), new Vector2(-4.9f, -5.7f), new Vector2(-5.7f, -6.2f) })
                AddChild(Solid(new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.3f, Height = 0.9f, RadialSegments = 24, Rings = 1 }, p.X < -5.65f ? red : blue, new Vector3(p.X, 0.45f, p.Y)));
            for (int i = 0; i < 9; i++)
                AddChild(Solid(new TorusMesh { InnerRadius = 0.17f, OuterRadius = 0.31f, Rings = 28, RingSegments = 14 }, rubber, new Vector3(-5.6f + i / 4 * 0.05f, 0.09f + i % 5 * 0.165f, -2.2f + i / 5 * 0.72f)));
            Words(map.routeId, new Vector3(-Wide + 0.12f, 2.6f, -0.4f), 90f, 3.4f, new Color(0.93f, 0.7f, 0.18f));
            Words(map.direction.ToUpperInvariant().Replace(" KE ", "\n"), new Vector3(Wide - 0.12f, 2.7f, -0.6f), -90f, 0.95f, new Color(0.85f, 0.83f, 0.74f));
            Words(map.routeId, new Vector3(0f, 2.1f, -Deep + 0.2f), 0f, 2.6f, new Color(0.93f, 0.7f, 0.18f));
        }

        void Words(string text, Vector3 at, float yaw, float tall, Color color)
        {
            AddChild(new Label3D { Text = text, Position = at, RotationDegrees = new Vector3(0f, yaw, 0f), Font = GD.Load<Font>("res://art/fonts/BarlowCondensed-ExtraBoldItalic.ttf"), FontSize = 200, PixelSize = tall / 200f, OutlineSize = 0, Modulate = color, Shaded = true, DoubleSided = false, LineSpacing = -40f, Layers = 1 | 4 });
        }

        static StandardMaterial3D Plain(Color c, float rough, float metal = 0f) { return new StandardMaterial3D { AlbedoColor = c.LinearToSrgb(), Roughness = rough, Metallic = metal }; }

        static StandardMaterial3D Tiled(string name, Color tint)
        {
            string at = "res://art/textures/" + name;
            return new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>(at + ".jpg"), AlbedoColor = tint, NormalEnabled = true, NormalTexture = GD.Load<Texture2D>(at + "_N.jpg"), RoughnessTexture = GD.Load<Texture2D>(at + "_R.png"), Uv1Triplanar = true, Uv1Scale = new Vector3(0.45f, 0.45f, 0.45f) };
        }

        void Box(Material m, float x, float y, float z, float w, float h, float d) { AddChild(Solid(new BoxMesh { Size = new Vector3(w, h, d) }, m, new Vector3(x, y, z))); }

        static MeshInstance3D Solid(Mesh mesh, Material m, Vector3 at) { return new MeshInstance3D { Mesh = mesh, MaterialOverride = m, Position = at, Layers = 1 | 4 }; }

        public void Enter()
        {
            Visible = true;
            angkot.Place = stand;
        }

        public void Exit()
        {
            Visible = false;
            // the scene before the trip may have moved it already
            if (angkot.Place == stand) angkot.Place = null;
            angkot.DoorShown = null;
        }

        /// <summary>Moves the camera towards the part the page is about. Points of the car can be asked afterwards.</summary>
        public void Refresh(Camera3D camera, Spot spot, Vector2 screen, float dt, bool calm)
        {
            driver.Visible = spot == Spot.Career;
            angkot.ArmsAway = spot != Spot.Cockpit;
            driver.Stand(Space.At(1.45f, 0f, 1.2f), 0.45f, dt, false);
            door = Mathf.MoveToward(door, spot == Spot.Seats ? 1f : 0f, dt * 1.6f);
            angkot.DoorShown = Space.Smooth(door);
            if (spot == Spot.Cockpit) return;
            View goal = Views[(int)spot];
            float t = calm || snap ? 1f : Space.Ease(4.2f, dt);
            if (snap) door = spot == Spot.Seats ? 1f : 0f;
            snap = false;
            drift += calm ? 0f : dt;
            turned = Mathf.Lerp(turned, 0f, spot == Spot.Angkot ? 0f : Space.Ease(2f, dt));
            // the short way round
            float from = now.Angle + Mathf.Wrap(goal.Angle - now.Angle, -180f, 180f) * t;
            now = new View(from, Mathf.Lerp(now.Height, goal.Height, t), Mathf.Lerp(now.Far, goal.Far, t), now.At.Lerp(goal.At, t));
            bool upright = screen.Y > screen.X;
            float far = now.Far * (upright ? 1f : 0.92f), angle = now.Angle + turned + 3f * Mathf.Sin(drift * 0.35f);
            Vector3 at = Below + now.At, eye = Below + new Vector3(now.At.X, 0f, now.At.Z) + Space.Yaw(angle) * Space.At(0f, now.Height, far);
            // never through a wall
            eye.X = Mathf.Clamp(eye.X, -Wide + 0.4f, Wide - 0.4f);
            eye.Z = Mathf.Clamp(eye.Z, -Deep + 0.5f, Deep - 0.5f);
            float tall = 2f * far * Mathf.Tan(Mathf.DegToRad(camera.Fov / 2f));
            camera.Fov = upright ? 58f : 40f;
            // upright the words are below the angkot, sideways they are to its left
            var aim = new Transform3D(Basis.LookingAt(at - eye), eye);
            camera.Transform = upright ? aim.RotatedLocal(Vector3.Right, -Mathf.Atan(0.33f * Mathf.Tan(Mathf.DegToRad(camera.Fov / 2f)))) : aim.TranslatedLocal(new Vector3(-0.32f * tall, -0.02f * tall, 0f));
            camera.Near = 0.1f;
        }

        /// <summary>Point of the angkot in the hall, for a word beside it.</summary>
        public static Vector3 Point(Vector3 onCar) { return Below + onCar; }
    }
}
