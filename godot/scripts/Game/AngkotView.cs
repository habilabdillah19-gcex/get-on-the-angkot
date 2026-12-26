using System;
using System.Collections.Generic;
using Godot;

namespace Angkot3D
{
    /// <summary>
    /// Moves a node of an imported model around axes of the whole model. Imported nodes keep Blender's own axes, so
    /// every turn is expressed in the space of the model frame, relative to the rest pose.
    /// </summary>
    public sealed class Part
    {
        readonly Node3D node;
        readonly Transform3D parent, rest;
        public Vector3 Rest { get { return rest.Origin; } }

        public Part(Node3D frame, string name)
        {
            node = Models.Find<Node3D>(frame, name);
            rest = Models.Within(frame, node);
            parent = Models.Within(frame, node.GetParent<Node3D>()).AffineInverse();
        }

        public void Turn(Basis turn, Vector3 move = default(Vector3)) { node.Transform = parent * new Transform3D(turn * rest.Basis, rest.Origin + move); }
    }

    /// <summary>Everything that moves or lights up on the player's angkot. Only reads the shift.</summary>
    public sealed partial class AngkotView : Node3D
    {
        const float WheelTurn = 60f, WheelLock = 12f, DialLean = 66f;
        static readonly Color HeadLight = new Color(1f, 0.9f, 0.74f);
        readonly Node3D frame, driver;
        readonly SpotLight3D headLeft, headRight;
        readonly OmniLight3D cabin;
        readonly Part steering, speedNeedle, fuelNeedle, door, charm;
        readonly Part[] wheels;
        readonly Vector3 steeringAxis, dialAxis, eye;
        readonly MeshInstance3D arms;
        readonly int[] armShapes;
        readonly List<KeyValuePair<MeshInstance3D, int[]>> dents = new List<KeyValuePair<MeshInstance3D, int[]>>();
        readonly MeshInstance3D[] damageMarks;
        readonly MeshInstance3D tail, brake, reverse, signalLeft, signalRight, tellLeft, tellRight;
        readonly Transform3D[] seats = new Transform3D[10];
        readonly SubViewport mirror;
        readonly Camera3D rear;
        Shift shift;
        Transform3D from, to;
        float spin, needleSpeed, charmAngle, charmSpeed;
        int frames;

        /// <summary>The mirrors show the road behind. That costs a second small picture.</summary>
        public bool Mirrors = true;
        /// <summary>Stands in the garage instead of on the road. Door and steering wheel can be moved there for show.</summary>
        public Transform3D? Place;
        public float? DoorShown, SteerShown;
        /// <summary>In the garage nobody holds the wheel, except while the driver's seat is shown.</summary>
        public bool ArmsAway;

        public Vector3 Eye { get { return Transform * eye; } }
        public Transform3D Seat(int index) { return Transform * new Transform3D(Basis.Identity, seats[index].Origin); }
        /// <summary>Seen from outside. The driver sits there unless they are out on the street.</summary>
        public bool Exterior { set { driver.Visible = value && !shift.DriverOut && !Place.HasValue; } }

        public AngkotView(Models models)
        {
            Name = "Angkot";
            AddChild(frame = models.New("Angkot"));
            steering = new Part(frame, "ANGKOT_SteeringWheel");
            speedNeedle = new Part(frame, "Analog speed needle");
            fuelNeedle = new Part(frame, "Analog fuel needle");
            // their faces look away from the driver
            models.Materials["Needle"].CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            door = new Part(frame, "ANGKOT_SlidingDoor");
            charm = new Part(frame, "ANGKOT_Charm");
            wheels = new[] { new Part(frame, "ANGKOT_Wheel_FL"), new Part(frame, "ANGKOT_Wheel_FR"), new Part(frame, "ANGKOT_Wheel_RL"), new Part(frame, "ANGKOT_Wheel_RR") };
            steeringAxis = Flip(Spot("SteeringAxis") - steering.Rest);
            float lean = Mathf.DegToRad(DialLean);
            dialAxis = new Vector3(0f, Mathf.Cos(lean), -Mathf.Sin(lean));
            eye = Spot("EyePoint");

            arms = Mesh("ANGKOT_DriverArms");
            armShapes = Array.ConvertAll(new[] { "SteerLeft30", "SteerLeft60", "SteerRight30", "SteerRight60" }, n => Shape(arms, n));
            string[] zones = Enum.GetNames(typeof(ImpactZone));
            // seen from half a metre, so never the simplified shapes
            foreach (MeshInstance3D m in Models.Meshes(frame)) m.LodBias = 16f;
            foreach (MeshInstance3D m in Models.Meshes(frame))
                if (m != arms && m.GetBlendShapeCount() > 0) dents.Add(new KeyValuePair<MeshInstance3D, int[]>(m, Array.ConvertAll(zones, z => Shape(m, "Collision damage " + z))));
            damageMarks = Array.ConvertAll(new[] { "DamageFront_Scratch", "DamageSide_Left", "DamageSide_Right", "DamageRear_Scratch" }, Mesh);
            tail = Mesh("Lamp_Tail");
            brake = Mesh("Lamp_Brake");
            reverse = Mesh("Lamp_Reverse");
            signalLeft = Mesh("Lamp_Signal_Left");
            signalRight = Mesh("Lamp_Signal_Right");
            tellLeft = Mesh("Tell_Signal_Left");
            tellRight = Mesh("Tell_Signal_Right");
            for (int i = 0; i < seats.Length; i++) seats[i] = Models.Within(frame, Models.Find<Node3D>(frame, "PassengerSeat_" + (i + 1).ToString("00")));

            AddChild(driver = models.New("Driver"));
            driver.Position = Spot("DriverSeat");
            driver.Visible = false;
            AddChild(headLeft = Head(-0.6f));
            AddChild(headRight = Head(0.6f));
            AddChild(cabin = new OmniLight3D { Position = Space.At(0f, 1.62f, -0.55f), LightColor = new Color(1f, 0.84f, 0.62f), OmniRange = 2.6f, OmniAttenuation = 2f, LightSpecular = 0.2f });
            models.Quad(this, "Contact shadow", "Contact shadow", new Vector3(0f, 0.022f, 0f), 2.4f, 5f);

            // one small rear camera feeds all mirrors
            mirror = new SubViewport { Size = new Vector2I(384, 128), RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, PositionalShadowAtlasSize = 0 };
            mirror.AddChild(rear = new Camera3D { Fov = 26f, Near = 0.1f, Far = 90f });
            AddChild(mirror);
            foreach (string name in new[] { "ANGKOT_Mirror_Inside", "ANGKOT_Mirror_L", "ANGKOT_Mirror_R" })
                Mesh(name).MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = mirror.GetTexture(), AlbedoColor = new Color(0.92f, 0.94f, 0.96f) };
        }

        static SpotLight3D Head(float x)
        {
            return new SpotLight3D { Position = Space.At(x, 0.74f, 2.15f), Basis = Space.Turn(6f, 0f), LightColor = HeadLight, SpotRange = 26f, SpotAngle = 29f, SpotAngleAttenuation = 1.1f, SpotAttenuation = 2f, LightSpecular = 0.25f };
        }

        static Vector3 Flip(Vector3 v) { return new Vector3(v.X, v.Y, -v.Z); }
        Vector3 Spot(string name) { return Models.Within(frame, Models.Find<Node3D>(frame, name)).Origin; }
        MeshInstance3D Mesh(string name) { return Models.Find<MeshInstance3D>(frame, name); }

        /// <summary>Index of a shape, or -1. Some files put the mesh name in front.</summary>
        public static int Shape(MeshInstance3D m, string name)
        {
            var mesh = (ArrayMesh)m.Mesh;
            for (int i = 0; i < mesh.GetBlendShapeCount(); i++)
                if (mesh.GetBlendShapeName(i).ToString().EndsWith(name, StringComparison.Ordinal)) return i;
            return -1;
        }

        public void Follow(Shift s)
        {
            shift = s;
            Jump();
        }

        /// <summary>Stands exactly where the rules say, without gliding there.</summary>
        public void Jump() { Transform = from = to = Pose(); }
        /// <summary>After every step of the rules.</summary>
        public void Step() { from = to; to = Pose(); }
        Transform3D Pose() { return Space.Pose(shift.Car.X, 0f, shift.Car.Z, shift.Car.Heading); }

        public void Refresh(float dt, float share, bool inside)
        {
            Transform = Place ?? from.InterpolateWith(to, share);
            VehicleModel car = shift.Car;

            float steer = SteerShown ?? Mathf.Clamp(Mathf.RadToDeg(car.WheelAngle) / WheelLock, -1f, 1f) * WheelTurn;
            steering.Turn(Space.Around(steer, steeringAxis));
            arms.Visible = !shift.DriverOut && !(Place.HasValue && ArmsAway);
            float a = Mathf.Abs(steer);
            for (int side = 0; side < 2; side++)
            {
                bool on = side == 1 == steer > 0f;
                arms.SetBlendShapeValue(armShapes[side * 2], on ? Mathf.Max(0f, 1f - Mathf.Abs(a - 30f) / 30f) : 0f);
                arms.SetBlendShapeValue(armShapes[side * 2 + 1], on ? Mathf.Max(0f, (a - 30f) / 30f) : 0f);
            }

            needleSpeed = Mathf.Lerp(needleSpeed, car.Kmh, Space.Ease(9f, dt));
            speedNeedle.Turn(Space.Around(-120f + 240f * Mathf.Clamp(needleSpeed / 100f, 0f, 1f), dialAxis));
            fuelNeedle.Turn(Space.Around(-50f + 100f * Mathf.Clamp(shift.Fuel.Liters / shift.Rules.tankCapacityL, 0f, 1f), dialAxis));

            spin = Mathf.PosMod(spin + Mathf.RadToDeg(car.Speed * dt / VehicleModel.WheelRadius), 360f);
            for (int i = 0; i < wheels.Length; i++) wheels[i].Turn(Space.Turn(spin, i < 2 ? Mathf.RadToDeg(car.WheelAngle) : 0f));

            float open = DoorShown ?? shift.DoorPosition;
            door.Turn(Basis.Identity, Space.At(-0.07f * Mathf.Min(1f, open * 5f), 0f, -0.74f * open));

            // the charm swings against the acceleration of the car
            float pull = Mathf.Clamp(-car.LastAcceleration * 3f, -14f, 14f), step = Mathf.Min(dt, 0.05f);
            charmSpeed += ((pull - charmAngle) * 60f - charmSpeed * 3f) * step;
            charmAngle += charmSpeed * step;
            charm.Turn(Space.Turn(-charmAngle, 0f, Mathf.Clamp(car.YawRate * car.Speed * 2f, -14f, 14f)));

            foreach (KeyValuePair<MeshInstance3D, int[]> item in dents)
                for (int z = 0; z < item.Value.Length; z++)
                    if (item.Value[z] >= 0) item.Key.SetBlendShapeValue(item.Value[z], shift.Damage.Zone((ImpactZone)z));
            for (int z = 0; z < damageMarks.Length; z++) damageMarks[z].Visible = shift.Damage.Zone((ImpactZone)z) > 0.05f;

            bool lit = shift.Signals.Lit, left = shift.Signals.State == TurnSignal.Left;
            signalLeft.Visible = tellLeft.Visible = lit && left;
            signalRight.Visible = tellRight.Visible = lit && !left;
            brake.Visible = car.Braking;
            tail.Visible = !car.Braking;
            reverse.Visible = car.Reverse && shift.EngineOn;

            rear.GlobalTransform = GlobalTransform * new Transform3D(Space.Turn(3f, 180f), Space.At(0.15f, 1.45f, -2.2f));
            if (inside && Mirrors && frames++ % 3 == 0) mirror.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }

        /// <summary>Head lamps and cabin lamp grow with the dark.</summary>
        public void SetNight(float night)
        {
            headLeft.LightEnergy = headRight.LightEnergy = Mathf.Lerp(4f, 26f, night);
            cabin.LightEnergy = Mathf.Lerp(0.25f, 1.1f, night);
        }
    }
}
