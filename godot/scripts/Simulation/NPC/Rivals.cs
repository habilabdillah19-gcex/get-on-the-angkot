using System;
using System.Collections.Generic;

namespace Angkot3D
{
    /// <summary>
    /// The other angkot drivers of the same route who look for passengers. A rival pulls in where somebody waits, takes the
    /// people who are quick enough, and drives on. Whoever already walks to the player's door is not taken away.
    /// </summary>
    public sealed class Rivals
    {
        const float Climb = 1.3f, Beside = 9f, ShortStop = 2.5f;
        readonly RouteMap map;
        readonly Rng rng;
        public Level Level = Level.Of(1);
        /// <summary>A passenger got on with another driver.</summary>
        public event Action<TrafficCar, Passenger> Took = delegate { };

        public Rivals(RouteMap map, Rng rng)
        {
            this.map = map;
            this.rng = rng;
        }

        public void Step(float dt, Traffic traffic, Passengers passengers, VehicleModel player)
        {
            foreach (TrafficCar car in traffic.Cars)
            {
                if (!car.Rival) continue;
                car.PassedFor -= dt;
                if (car.PullTo.HasValue) Serve(car, dt, passengers);
                else if (car.PassedFor <= 0f && car.Free > 0) Search(car, passengers, player);
            }
            // whoever walked to a rival that is no longer there waits on
            foreach (Passenger p in passengers.All)
                if (p.state == PassengerState.Taken && traffic.Find(p.rival) == null) Passengers.WaitOn(p);
        }

        void Search(TrafficCar car, Passengers passengers, VehicleModel player)
        {
            float brake = car.Speed * car.Speed / (2f * 1.8f), best = 30f + 25f * Level.Eagerness;
            Passenger first = null;
            foreach (Passenger p in passengers.All)
            {
                if (p.state != PassengerState.Waiting && p.state != PassengerState.Hailing) continue;
                float ahead = p.z - car.Z;
                if (ahead < brake + 3f || ahead > best) continue;
                // the place at the kerb is taken by the player
                if (player.X < -2f && Math.Abs(player.Z - p.z) < 9f) continue;
                best = ahead;
                first = p;
            }
            if (first == null) return;
            float z = first.z;
            foreach (MapSignal s in map.signals) if (z > s.z - 6f && z < s.farZ + 6f) return;
            car.PullTo = z;
            car.ServedFor = 0f;
        }

        void Serve(TrafficCar car, float dt, Passengers passengers)
        {
            car.ServedFor += dt;
            bool there = car.Speed < 0.2f && Math.Abs(car.Z - car.PullTo.Value) < 6f;
            if (!there)
            {
                // stuck in a queue before it got there: forget it, and look again later
                if (car.ServedFor > 25f || car.Z > car.PullTo.Value + 6f) GoOn(car, passengers);
                return;
            }
            car.DwellFor += dt;
            bool walking = false;
            Pt door = Passengers.DoorOf(car.Position, car.Heading, car.Width);
            foreach (Passenger p in passengers.All)
            {
                if (p.state == PassengerState.Taken && p.rival == car.Id)
                {
                    walking = true;
                    if (p.step <= 0f && !Passengers.WalkTo(p, door, dt)) continue;
                    p.step += dt / Climb;
                    if (p.step < 1f) continue;
                    car.Free--;
                    Took(car, p);
                    passengers.TakenAway(p);
                    break;
                }
                bool free = p.state == PassengerState.Waiting || p.state == PassengerState.Hailing;
                if (walking || !free || car.Free <= 0 || (new Pt(p.x, p.z) - door).Length > Beside) continue;
                p.state = PassengerState.Taken;
                p.rival = car.Id;
                p.step = 0f;
                walking = true;
            }
            if (walking || car.DwellFor < ShortStop + (1f - Level.Eagerness) * 2f) return;
            GoOn(car, passengers);
        }

        void GoOn(TrafficCar car, Passengers passengers)
        {
            foreach (Passenger p in passengers.All)
                if (p.state == PassengerState.Taken && p.rival == car.Id) Passengers.WaitOn(p);
            car.PullTo = null;
            car.DwellFor = 0f;
            car.PassedFor = Level.Rest;
            // people get off as well, so a full angkot has room again further on
            car.Free = Math.Min(Level.Seats, car.Free + rng.Below(2));
        }
    }
}
