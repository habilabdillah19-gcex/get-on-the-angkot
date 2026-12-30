using System;

namespace Angkot3D
{
    /// <summary>
    /// Moves the angkot and finds contacts with plain geometry. The game, the tests and the balance runs all use it,
    /// so a drive on the phone follows the same rules as a drive in a test.
    /// </summary>
    public static class HeadlessPhysics
    {
        public static void Step(Shift shift, DriverInput input, float dt = Shift.FixedStep)
        {
            shift.Step(dt, input);
            VehicleModel car = shift.Car;
            car.Integrate(dt);
            Pt velocity = Pt.Forward(car.Heading) * car.Speed, push;
            foreach (TrafficCar other in shift.Traffic.Cars)
            {
                if ((other.Position - car.Position).Length > 7f || !car.Box.Overlaps(other.Box, out push)) continue;
                Report(shift, other.Id, velocity, other.Velocity, Closest(car, other.Box));
                Push(car, push);
            }
            foreach (MapRect wall in shift.Map.walls)
            {
                if (!car.Box.Overlaps(wall.Box, out push)) continue;
                Report(shift, wall.id, velocity, default(Pt), Closest(car, wall.Box));
                Push(car, push);
                Pt outward = push * (1f / Math.Max(0.0001f, push.Length));
                if (velocity.Dot(outward) < 0f) car.Speed *= Math.Abs(Pt.Forward(car.Heading).Dot(new Pt(outward.z, -outward.x)));
            }
            foreach (Pedestrian p in shift.People.People)
                if (car.Box.Overlaps(new Box(new Pt(p.X, p.Z), 0f, Pedestrians.Radius * 2f, Pedestrians.Radius * 2f), out push))
                    Report(shift, p.Id, velocity, default(Pt), new Pt(p.X, p.Z));
        }

        static void Report(Shift shift, string id, Pt mine, Pt theirs, Pt point) { shift.Touch(Contact.Between(id, shift.Car, mine, theirs, point)); }

        static void Push(VehicleModel car, Pt push)
        {
            car.X += push.x;
            car.Z += push.z;
        }

        /// <summary>Point of the other box nearest to the middle of the angkot.</summary>
        static Pt Closest(VehicleModel car, Box other)
        {
            Pt d = car.Position - other.Center;
            return other.Center + other.Forward * Mathx.Clamp(d.Dot(other.Forward), -other.HalfLength, other.HalfLength)
                + other.Right * Mathx.Clamp(d.Dot(other.Right), -other.HalfWidth, other.HalfWidth);
        }
    }
}
