using System;
using System.Collections.Generic;

namespace Angkot3D
{
    public enum EncounterStep { Pending, Walking, Talking, Asking, Returning }

    /// <summary>
    /// What follows a contact with another road user: the driver gets out, walks over, apologises, and both settle it.
    /// Holds the facts of the contact and the walk of the driver. The choices are made in Shift.
    /// </summary>
    public sealed class Encounter
    {
        const float Pace = 1.7f, LongestWalk = 14f, Beside = 0.6f, Kerb = 5.6f;
        /// <summary>The other vehicle, or null when the angkot touched somebody on foot.</summary>
        public readonly TrafficCar Other;
        public readonly Pedestrian Person;
        public readonly float Severity;
        /// <summary>The angkot caused it. Otherwise the other one apologises.</summary>
        public readonly bool Fault;
        /// <summary>Met on the lane of the other one.</summary>
        public readonly bool WrongWay;
        /// <summary>A light touch of a motorcycle: the angkot can still drive on without checking anything.</summary>
        public readonly bool Scrape;
        /// <summary>What the angkot itself lost in this contact.</summary>
        public readonly int OwnDamageRp;
        public EncounterStep Step { get; private set; }
        /// <summary>Money the other one asks for, or gives when it is their fault.</summary>
        public int AmountRp;
        public float Seconds { get; private set; }

        /// <summary>The driver on foot.</summary>
        public float X { get; private set; }
        public float Z { get; private set; }
        public float Heading { get; private set; }
        public bool Moving { get; private set; }
        public bool OnFoot { get { return Step != EncounterStep.Pending; } }
        readonly List<Pt> way = new List<Pt>();
        int next;
        Pt spot, camera;
        float hiddenFor;

        public string With { get { return Other != null ? Other.Id : Person.Id; } }
        public Pt Position { get { return Other != null ? Other.Position : new Pt(Person.X, Person.Z); } }
        float OtherLength { get { return Other != null ? Other.Length : 0.5f; } }
        float OtherWidth { get { return Other != null ? Other.Width : 0.5f; } }
        float OtherHeading { get { return Other != null ? Other.Heading : 0f; } }

        public Encounter(Pedestrian person, float severity)
        {
            Person = person;
            Severity = severity;
            Fault = true;
        }

        public Encounter(TrafficCar other, float severity, bool fault, bool wrongWay, bool scrape, int ownDamageRp)
        {
            Other = other;
            Severity = severity;
            Fault = fault;
            WrongWay = wrongWay;
            Scrape = scrape;
            OwnDamageRp = ownDamageRp;
        }

        public void Enter(EncounterStep step)
        {
            Step = step;
            Seconds = 0f;
        }

        /// <summary>Plans the walk round the angkot to the side of the other vehicle and opens the door.</summary>
        public void GetOut(VehicleModel car, IReadOnlyList<TrafficCar> cars)
        {
            Pt forward = Pt.Forward(car.Heading), right = Pt.Right(car.Heading), to = Position - car.Position;
            float along = to.Dot(forward), across = to.Dot(right);
            bool alongside = Math.Abs(along) < (VehicleModel.Length + OtherLength) / 2f - 0.3f;
            // the driver sits on the right; a vehicle standing there leaves only the other door
            float side = alongside ? (across < 0f ? -1f : 1f) : Taken(car, right, forward, 1f, cars) && !Taken(car, right, forward, -1f, cars) ? -1f : 1f;
            float out_ = VehicleModel.Width / 2f + 0.5f;
            way.Clear();
            next = 1;
            way.Add(car.Position + right * (side * out_) + forward * 0.7f);
            if (alongside)
            {
                // no room between the two: round the front of the angkot to the nose of the other one
                way[0] = car.Position + right * (-side * out_) + forward * 0.7f;
                way.Add(car.Position + right * (-side * out_) + forward * (VehicleModel.Length / 2f + 0.7f));
                way.Add(car.Position + right * (side * Math.Max(out_, Math.Abs(across) - OtherWidth / 2f - Beside)) + forward * Math.Max(VehicleModel.Length / 2f + 0.7f, along));
            }
            else
            {
                way.Add(car.Position + right * (side * out_) + forward * (Math.Sign(along) * (VehicleModel.Length / 2f + 0.3f)));
                Pt otherRight = Pt.Right(OtherHeading), a = Position + otherRight * (OtherWidth / 2f + Beside), b = Position - otherRight * (OtherWidth / 2f + Beside);
                way.Add((a - way[1]).Length < (b - way[1]).Length ? a : b);
            }
            X = way[0].x;
            Z = way[0].z;
            spot = way[way.Count - 1];
            Frame(car, cars);
            Enter(EncounterStep.Walking);
        }

        static bool Taken(VehicleModel car, Pt right, Pt forward, float side, IReadOnlyList<TrafficCar> cars)
        {
            var strip = new Box(car.Position + right * (side * (VehicleModel.Width / 2f + 0.5f)) + forward * 1.2f, car.Heading, 3f, 0.6f);
            Pt push;
            foreach (TrafficCar c in cars) if (strip.Overlaps(c.Box, out push)) return true;
            return false;
        }

        /// <summary>Where a camera sees both of them, and the point it looks at.</summary>
        public void Seen(out Pt eye, out Pt look)
        {
            eye = camera;
            look = Moving ? new Pt(X, Z) : Between(new Pt(X, Z));
        }

        Pt Between(Pt me)
        {
            Pt to = Position - me;
            return me + to * Math.Min(0.45f, 0.9f / Math.Max(0.1f, to.Length));
        }

        /// <summary>
        /// Keeps a place for the camera from where no vehicle hides the talk. It stays there while the driver walks,
        /// and moves on only when something has stood in the way for a moment.
        /// </summary>
        public void KeepInView(VehicleModel car, IReadOnlyList<TrafficCar> cars, float dt)
        {
            hiddenFor = Hidden(camera, car, cars) == 0 ? 0f : hiddenFor + dt;
            if (hiddenFor > 0.6f) Frame(car, cars);
        }

        void Frame(VehicleModel car, IReadOnlyList<TrafficCar> cars)
        {
            hiddenFor = 0f;
            Pt away = spot - Position, ahead = Pt.Forward(car.Heading), look = Between(spot);
            away = away.Length < 0.1f ? Pt.Right(car.Heading) : away * (1f / away.Length);
            var across = new Pt(away.z, -away.x);
            // from the front, so the face is in the picture and the angkot behind it
            if (across.Dot(ahead) < 0f) across = across * -1f;
            // a phone held upright sees little to the sides: step back until both fit
            float far = Math.Min(4.6f, 1.9f + 1.2f * (spot - Position).Length), best = float.MaxValue;
            for (int turn = -8; turn <= 8; turn++)
                for (float near = 1f; near > 0.5f; near -= 0.15f)
                {
                    float angle = 0.76f + turn * 0.35f;
                    Pt eye = look + (away * (float)Math.Cos(angle) + across * (float)Math.Sin(angle)) * (far * near);
                    float cost = Hidden(eye, car, cars) * 10f + Math.Abs(turn) * 0.35f + (1f - near) * 3f + (Math.Abs(eye.x) > Kerb ? 1f : 0f);
                    if (cost >= best) continue;
                    best = cost;
                    camera = eye;
                }
        }

        /// <summary>How many vehicles stand between the camera and one of the two.</summary>
        int Hidden(Pt eye, VehicleModel car, IReadOnlyList<TrafficCar> cars)
        {
            Box me = Sight(eye, spot), other = Sight(eye, Position), own = new Box(car.Position, car.Heading, VehicleModel.Length, VehicleModel.Width);
            Pt push;
            int n = me.Overlaps(own, out push) || other.Overlaps(own, out push) ? 1 : 0;
            foreach (TrafficCar c in cars)
                if (me.Overlaps(c.Box, out push) || c != Other && other.Overlaps(c.Box, out push)) n++;
            return n;
        }

        /// <summary>The line of sight, a little behind the camera and ending just before the person.</summary>
        static Box Sight(Pt eye, Pt to)
        {
            Pt d = to - eye;
            float length = Math.Max(0.1f, d.Length);
            return new Box(eye + d * ((length - 0.7f) / 2f / length), (float)Math.Atan2(d.x, d.z), Math.Max(0.3f, length - 0.1f), 0.3f);
        }

        public void GoBack()
        {
            way.Reverse();
            next = 1;
            Enter(EncounterStep.Returning);
        }

        /// <summary>Moves the driver. True on arrival.</summary>
        public bool Advance(float dt)
        {
            Seconds += dt;
            Moving = Step == EncounterStep.Walking || Step == EncounterStep.Returning;
            if (!Moving)
            {
                Heading = (float)Math.Atan2(Position.x - X, Position.z - Z);
                return false;
            }
            for (float left = Pace * dt; left > 0f && next < way.Count;)
            {
                Pt d = way[next] - new Pt(X, Z);
                float length = d.Length, go = Math.Min(left, length);
                if (length > 0.01f)
                {
                    X += d.x / length * go;
                    Z += d.z / length * go;
                    Heading = (float)Math.Atan2(d.x, d.z);
                }
                left -= go;
                if (length - go < 0.02f) next++;
            }
            return next >= way.Count || Seconds > LongestWalk;
        }
    }
}
