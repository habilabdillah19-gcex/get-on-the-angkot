using System;
using System.Collections.Generic;
using UnityEngine;

namespace Angkot3D
{
    /// <summary>Everything that moves or lights up on the player's angkot. Only reads the shift.</summary>
    public sealed class AngkotView : MonoBehaviour
    {
        const float WheelTurn = 60f, WheelLock = 12f, DialLean = 66f;
        public Transform model, driver;
        public UnityEngine.Light headLeft, headRight, cabin;
        public Renderer[] mirrors = new Renderer[0];

        Shift shift;
        Part steering, speedNeedle, fuelNeedle, door, charm;
        Part[] wheels;
        Vector3 steeringAxis, dialAxis;
        SkinnedMeshRenderer arms;
        int[] armShapes;
        readonly List<KeyValuePair<SkinnedMeshRenderer, int[]>> dents = new List<KeyValuePair<SkinnedMeshRenderer, int[]>>();
        Renderer[] damageMarks;
        Renderer tail, brake, reverse, signalLeft, signalRight, tellLeft, tellRight;
        Transform[] seats;
        Vector3 eye;
        float spin, needleSpeed, charmAngle, charmSpeed;
        Material cabinGlow;

        public Vector3 Eye { get { return model.TransformPoint(eye); } }
        public Transform Seat(int index) { return seats[index]; }
        /// <summary>Seen from outside. The driver sits there unless they are out on the street.</summary>
        public bool Exterior { set { driver.gameObject.SetActive(value && !shift.DriverOut); } }

        void Awake()
        {
            steering = new Part(model, "ANGKOT_SteeringWheel");
            speedNeedle = new Part(model, "Analog speed needle");
            fuelNeedle = new Part(model, "Analog fuel needle");
            door = new Part(model, "ANGKOT_SlidingDoor");
            charm = new Part(model, "ANGKOT_Charm");
            wheels = new[] { new Part(model, "ANGKOT_Wheel_FL"), new Part(model, "ANGKOT_Wheel_FR"), new Part(model, "ANGKOT_Wheel_RL"), new Part(model, "ANGKOT_Wheel_RR") };
            steeringAxis = (model.InverseTransformPoint(Part.Find(model, "SteeringAxis").position) - steering.RestPosition).normalized;
            float lean = DialLean * Mathf.Deg2Rad;
            dialAxis = new Vector3(0f, Mathf.Cos(lean), -Mathf.Sin(lean));
            eye = model.InverseTransformPoint(Part.Find(model, "EyePoint").position);

            arms = Part.Find(model, "ANGKOT_DriverArms").GetComponent<SkinnedMeshRenderer>();
            armShapes = Array.ConvertAll(new[] { "SteerLeft30", "SteerLeft60", "SteerRight30", "SteerRight60" }, n => Part.Shape(arms, n));
            string[] zones = Enum.GetNames(typeof(ImpactZone));
            foreach (SkinnedMeshRenderer skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (skin != arms) dents.Add(new KeyValuePair<SkinnedMeshRenderer, int[]>(skin, Array.ConvertAll(zones, z => ShapeOrNone(skin, "Collision damage " + z))));
            damageMarks = Array.ConvertAll(new[] { "DamageFront_Scratch", "DamageSide_Left", "DamageSide_Right", "DamageRear_Scratch" }, Lamp);
            tail = Lamp("Lamp_Tail");
            brake = Lamp("Lamp_Brake");
            reverse = Lamp("Lamp_Reverse");
            signalLeft = Lamp("Lamp_Signal_Left");
            signalRight = Lamp("Lamp_Signal_Right");
            tellLeft = Lamp("Tell_Signal_Left");
            tellRight = Lamp("Tell_Signal_Right");
            seats = new Transform[10];
            for (int i = 0; i < seats.Length; i++) seats[i] = Part.Find(model, "PassengerSeat_" + (i + 1).ToString("00"));
        }

        Renderer Lamp(string name) { return Part.Find(model, name).GetComponent<Renderer>(); }

        static int ShapeOrNone(SkinnedMeshRenderer skin, string name)
        {
            for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++)
                if (skin.sharedMesh.GetBlendShapeName(i).EndsWith(name, StringComparison.Ordinal)) return i;
            return -1;
        }

        public void Show(Shift s) { shift = s; }

        void LateUpdate()
        {
            if (shift == null) return;
            VehicleModel car = shift.Car;
            float dt = Time.deltaTime;

            float steer = Mathf.Clamp(car.WheelAngle * Mathf.Rad2Deg / WheelLock, -1f, 1f) * WheelTurn;
            steering.Turn(Quaternion.AngleAxis(steer, steeringAxis));
            arms.enabled = !shift.DriverOut;
            float a = Mathf.Abs(steer);
            for (int side = 0; side < 2; side++)
            {
                bool on = side == 1 == steer > 0f;
                arms.SetBlendShapeWeight(armShapes[side * 2], on ? 100f * Mathf.Max(0f, 1f - Mathf.Abs(a - 30f) / 30f) : 0f);
                arms.SetBlendShapeWeight(armShapes[side * 2 + 1], on ? 100f * Mathf.Max(0f, (a - 30f) / 30f) : 0f);
            }

            needleSpeed = Mathf.Lerp(needleSpeed, car.Kmh, 1f - Mathf.Exp(-9f * dt));
            speedNeedle.Turn(Quaternion.AngleAxis(-120f + 240f * Mathf.Clamp01(needleSpeed / 100f), dialAxis));
            fuelNeedle.Turn(Quaternion.AngleAxis(-50f + 100f * Mathf.Clamp01(shift.Fuel.Liters / shift.Rules.tankCapacityL), dialAxis));

            spin = Mathf.Repeat(spin + car.Speed * dt / VehicleModel.WheelRadius * Mathf.Rad2Deg, 360f);
            for (int i = 0; i < wheels.Length; i++)
                wheels[i].Turn((i < 2 ? Quaternion.Euler(0f, car.WheelAngle * Mathf.Rad2Deg, 0f) : Quaternion.identity) * Quaternion.Euler(spin, 0f, 0f));

            float open = shift.DoorPosition;
            door.Turn(Quaternion.identity, new Vector3(-0.07f * Mathf.Min(1f, open * 5f), 0f, -0.74f * open));

            // the charm swings against the acceleration of the car
            float pull = Mathf.Clamp(-car.LastAcceleration * 3f, -14f, 14f);
            charmSpeed += ((pull - charmAngle) * 60f - charmSpeed * 3f) * dt;
            charmAngle += charmSpeed * dt;
            charm.Turn(Quaternion.Euler(-charmAngle, 0f, Mathf.Clamp(car.YawRate * car.Speed * 2f, -14f, 14f)));

            foreach (KeyValuePair<SkinnedMeshRenderer, int[]> item in dents)
                for (int z = 0; z < item.Value.Length; z++)
                    if (item.Value[z] >= 0) item.Key.SetBlendShapeWeight(item.Value[z], 100f * shift.Damage.Zone((ImpactZone)z));
            for (int z = 0; z < damageMarks.Length; z++) damageMarks[z].enabled = shift.Damage.Zone((ImpactZone)z) > 0.05f;

            bool lit = shift.Signals.Lit, left = shift.Signals.State == TurnSignal.Left;
            signalLeft.enabled = tellLeft.enabled = lit && left;
            signalRight.enabled = tellRight.enabled = lit && !left;
            brake.enabled = car.Braking;
            tail.enabled = !car.Braking;
            reverse.enabled = car.Reverse && shift.EngineOn;
        }

        /// <summary>Head lamps and cabin lamp grow with the dark.</summary>
        public void SetNight(float night)
        {
            headLeft.intensity = headRight.intensity = Mathf.Lerp(4f, 26f, night);
            cabin.intensity = Mathf.Lerp(0.25f, 1.1f, night);
        }
    }
}
