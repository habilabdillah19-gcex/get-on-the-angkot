using System;
using System.Collections.Generic;

namespace Angkot3D.Tests
{
    /// <summary>
    /// Careful driver that only uses what a player has: steering, pedals and buttons. Finishes whole trips
    /// in the tests, so a trip that cannot be completed fails the build.
    /// </summary>
    public sealed class BotDriver
    {
        readonly Shift s;
        readonly List<string> served = new List<string>();
        /// <summary>Also stops between the stops, for people who wave or call out.</summary>
        public bool WantsFuel, Everywhere;
        StopZone roadside;
        float wait, atStop, stuck, back;
        string last;

        public BotDriver(Shift shift) { s = shift; }

        /// <summary>Drives until the trip ends or the time is up.</summary>
        public void Drive(float maxSeconds, Action afterStep = null)
        {
            for (float t = 0f; t < maxSeconds; t += Shift.FixedStep)
            {
                HeadlessPhysics.Step(s, Decide());
                if (afterStep != null) afterStep();
                if (s.Phase == ShiftPhase.RitDone || s.Phase == ShiftPhase.Towed || s.Phase == ShiftPhase.Incident) return;
            }
        }

        public DriverInput Decide()
        {
            wait -= Shift.FixedStep;
            // takes a breath first, like anybody after a shock
            if ((s.Phase == ShiftPhase.MustInspect || s.CanStepOut) && s.LastImpactAgo > 2f) s.Inspect();
            if (s.Phase == ShiftPhase.Settling && s.Encounter.Seconds > 2f) s.PayDamage();
            if (s.Phase != ShiftPhase.Driving) return new DriverInput(0f, 0f, 1f);

            // nose against a parked car: a little back, then out again
            stuck = s.Car.Stopped && !s.DoorOpen && !s.Traffic.KerbFree(s.Car.Z) ? stuck + Shift.FixedStep : 0f;
            if (stuck > 12f && back <= 0f && s.ToggleReverse()) back = 4.5f;
            if (back > 0f)
            {
                back -= Shift.FixedStep;
                if (back > 0.8f) return new DriverInput(-0.6f, 0.5f, 0f);
                if (s.Car.Stopped && s.Car.Reverse) s.ToggleReverse();
                return new DriverInput(0f, 0f, 1f);
            }

            string goal = Goal();
            StopZone stop = roadside ?? s.Map.Stop(goal);
            VehicleModel car = s.Car;
            bool fuelStop = stop.Kind == StopKind.Fuel, end = stop.Kind == StopKind.End;
            float toStop = stop.z - car.Z, front = car.Z + VehicleModel.Length / 2f;
            if (Math.Abs(toStop) < 1.2f && car.Stopped && stop.Contains(car.X, car.Z)) return Serve(goal, fuelStop, end);

            float target = Math.Min(s.Rules.maxSpeedKmh / 3.6f * 0.8f, 11f);
            target = Math.Min(target, Math.Min(s.Map.LimitAt(car.Z), s.Map.LimitAt(car.Z + 25f)) / 3.6f * 0.95f);
            if (s.Encounter != null) target = 0f;
            if (toStop > -1f) target = Math.Min(target, Allowed(toStop));
            foreach (MapSignal light in s.Map.signals)
            {
                float line = light.z - 1.2f - front;
                if (line > -1f && line < 60f && s.Lights.Main(light) != Light.Green) target = Math.Min(target, Allowed(line));
            }
            float person = s.People.OccupiedAhead(car.Z) - VehicleModel.Length / 2f;
            if (person < 60f) target = Math.Min(target, Allowed(person - 4f));
            target = Math.Min(target, Allowed(GapAhead() - 3f));
            Pumps = s.Map.First(StopKind.Fuel).z;
            if (fuelStop && toStop < 40f) target = Math.Min(target, 4f);
            float lane = LaneX(car.Z);
            bool atPumps = car.X < -5.8f, atKerb = !atPumps && car.X < lane - 0.8f && (toStop > 26f || toStop < -1f);
            if (atPumps && car.Z > Pumps + 3f)
            {
                // out of the station: signal, wait at the edge of the lane until somebody leaves room
                if (s.Signals.State != TurnSignal.Right) s.PressSignal(TurnSignal.Right);
                if (car.Z > Pumps + 4f && !LaneOpen(lane)) target = Math.Min(target, Allowed(-7.6f - car.X));
            }
            else if (atKerb && s.Signals.State != TurnSignal.Right) s.PressSignal(TurnSignal.Right);
            // in the lane again: the next move gets its own signal
            else if (!atKerb && !atPumps && s.Signals.State == TurnSignal.Right) s.PressSignal(TurnSignal.Right);

            // waits where there is still room to steer round a parked car
            if (atKerb && !LaneOpen(lane) && !s.Traffic.KerbFree(car.Z)) target = 0f;
            Pt aim = Aim(stop, fuelStop, toStop, lane);
            float turn = Mathx.Angle((float)Math.Atan2(aim.x - car.X, aim.z - car.Z) - car.Heading);
            float steer = Mathx.Clamp(turn * 2.2f, -1f, 1f);
            bool faster = car.Speed < target - 0.3f, slower = car.Speed > target + 0.2f;
            return new DriverInput(steer, faster ? 1f : 0f, slower || target < 0.1f ? Mathx.Clamp((car.Speed - target) * 0.5f + 0.15f, 0.15f, 1f) : 0f);
        }

        float Pumps;

        static float Allowed(float distance) { return distance <= 0.15f ? 0f : (float)Math.Sqrt(2f * 1.8f * distance); }

        string Goal()
        {
            if (s.DoorOpen) return roadside != null ? roadside.id : s.Zone.id;
            // a place once chosen stays chosen until the angkot has stood there or gone past
            if (Everywhere && roadside != null && !served.Contains(roadside.id) && roadside.z > s.Car.Z - 1.2f) return roadside.id;
            roadside = null;
            string next = NextStop();
            if (!Everywhere) return next;
            float at = 0f;
            string who = "";
            foreach (Passenger p in s.Passengers.All)
            {
                float z = p.Inside && p.dropZ > 0f && !p.missed ? p.dropZ : p.Roadside && p.AtStop && s.Passengers.SeatsTaken < s.Rules.capacity ? p.z : 0f;
                float brake = s.Car.Speed * s.Car.Speed / 3.4f;
                if (z < s.Car.Z + brake - 1f || z > s.Car.Z + 60f || at > 0f && z > at || served.Contains("R" + p.id + p.Inside)) continue;
                at = z;
                who = "R" + p.id + p.Inside;
            }
            // stops short of a parked car, so there is room to pull out again
            foreach (TrafficCar c in s.Traffic.Cars) if (c.Parked && c.Z > at - 9f && c.Z < at + 18f) at = c.Z - 18f;
            if (at <= s.Car.Z + 2f || s.Map.Stop(next).z < at) return next;
            roadside = new StopZone { id = who, kind = "Halte", x = -4.25f, z = at, halfX = 1.15f, halfZ = 5.5f };
            return who;
        }

        string NextStop()
        {
            foreach (StopZone z in s.Map.stops)
            {
                if (served.Contains(z.id) || z.z < s.Car.Z - 1f) continue;
                if (z.Kind == StopKind.End || z.Kind == StopKind.Fuel && WantsFuel) return z.id;
                if (z.Kind == StopKind.Halte && z.z - s.Car.Z > 0f && (s.Passengers.LeavingAt(z.id) > 0 || s.Passengers.WaitingAt(z.id) > 0 && s.Passengers.SeatsTaken < s.Rules.capacity)) return z.id;
            }
            return s.Map.First(StopKind.End).id;
        }

        DriverInput Serve(string goal, bool fuelStop, bool end)
        {
            var hold = new DriverInput(0f, 0f, 1f);
            if (wait > 0f) return hold;
            wait = 0.4f;
            if (fuelStop)
            {
                if (s.Fuel.Liters > 2.9f)
                {
                    if (!s.EngineOn) s.ToggleEngine();
                    else served.Add(goal);
                }
                else if (s.EngineOn) s.ToggleEngine();
                else s.Refuel(3);
                return hold;
            }
            if (!served.Contains(goal) && last != goal)
            {
                last = goal;
                atStop = 0f;
            }
            if (s.DoorOpen) atStop += 0.4f;
            bool boarding = atStop < 20f && s.Passengers.SeatsTaken < s.Rules.capacity && !end && (roadside != null ? s.Passengers.InReach(s.Car) : s.Passengers.WaitingAt(goal)) > 0;
            bool walking = s.Passengers.SeatsTaken > s.Passengers.OnBoard;
            if (atStop > 24f && !s.DoorClosing && s.DoorOpen) s.ToggleDoor();
            bool busy = s.DoorClosing || s.Passengers.DoorBusy || walking || boarding || (end ? s.Passengers.SeatsTaken > 0 : roadside != null ? s.Passengers.Caller != null && Math.Abs(s.Passengers.Caller.dropZ - s.Car.Z) < 30f : s.Passengers.LeavingAt(goal) > 0);
            if (!s.DoorOpen && busy && atStop <= 24f) s.ToggleDoor();
            else if (s.DoorOpen && !busy)
            {
                s.ToggleDoor();
                served.Add(goal);
            }
            else if (!s.DoorOpen && !busy || atStop > 24f && !s.DoorOpen)
            {
                if (end) s.FinishRit();
                served.Add(goal);
                atStop = 0f;
            }
            return hold;
        }

        /// <summary>Next point to steer at: the lane, the kerb at a stop, or the pumps.</summary>
        Pt Aim(StopZone stop, bool fuelStop, float toStop, float lane)
        {
            VehicleModel car = s.Car;
            float look = 5f + car.Speed * 0.5f, z = car.Z + look;
            float x = LaneX(z);
            if (fuelStop && toStop < 30f && toStop > -1f)
            {
                if (toStop > 16f && s.Signals.State != TurnSignal.Left) s.PressSignal(TurnSignal.Left);
                // first to the kerb, then through the entrance
                return toStop > 15f ? new Pt(Math.Max(-4.3f, x - 1.6f), z) : new Pt(-10.4f, car.Z + 4.2f);
            }
            if (car.X < -5.6f) return car.Z < Pumps + 5f ? new Pt(-10.4f, car.Z + 4f) : new Pt(lane, car.Z + 4f);
            // first past a car that is parked before the place, then to the kerb
            foreach (TrafficCar c in s.Traffic.Cars) if (!fuelStop && c.Parked && c.Z > car.Z - 4f && c.Z < stop.z) toStop = 99f;
            if (toStop > -1f && toStop < 26f && !fuelStop && roadside != null && toStop > 12f && s.Signals.State != TurnSignal.Left) s.PressSignal(TurnSignal.Left);
            if (toStop > -1f && toStop < 26f && !fuelStop) return new Pt(stop.x + 0.1f, z);
            // away from the kerb only when the lane beside is free
            if (car.X < lane - 0.8f && (s.Signals.State != TurnSignal.Right || s.Signals.OnFor < 0.8f || !LaneOpen(lane))) return new Pt(car.X, z);
            return new Pt(x, z);
        }

        /// <summary>The left lane. Where the next street has other lanes it moves over gently, as the traffic does.</summary>
        float LaneX(float z)
        {
            Section here = s.Map.Section(z), next = s.Map.Section(here.maxZ + 1f), before = s.Map.Section(here.minZ - 1f);
            if (here.maxZ - z < 25f) return here.own[0] + (next.own[0] - here.own[0]) * (25f - (here.maxZ - z)) / 50f;
            if (z - here.minZ < 25f) return before.own[0] + (here.own[0] - before.own[0]) * (25f + z - here.minZ) / 50f;
            return here.own[0];
        }

        bool LaneOpen(float lane)
        {
            foreach (TrafficCar c in s.Traffic.Cars)
                if (!(c.Speed < 0.2f && c.Z < s.Car.Z - 1f) && c.Path.way > 0 && Math.Abs(c.X - lane) < 1.6f && c.Z > s.Car.Z - 3.5f - c.Speed * 1.5f && c.Z < s.Car.Z + 7f) return false;
            return true;
        }

        float GapAhead()
        {
            float best = 999f;
            Pt f = Pt.Forward(s.Car.Heading), r = Pt.Right(s.Car.Heading);
            foreach (TrafficCar c in s.Traffic.Cars)
            {
                Pt d = c.Position - s.Car.Position;
                float along = d.Dot(f), side = Math.Abs(d.Dot(r));
                if (along > 0f && along < 40f && side < (c.Width + VehicleModel.Width) / 2f + (c.Kind == CarKind.Motor || c.Parked ? 0.08f : 0.3f)) best = Math.Min(best, along - (c.Length + VehicleModel.Length) / 2f + (c.Parked ? 2.4f : 0f));
            }
            return best;
        }
    }
}
