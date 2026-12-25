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
        public bool WantsFuel;
        float wait, atStop;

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
            if (s.Phase == ShiftPhase.MustInspect) s.Inspect();
            if (s.Phase != ShiftPhase.Driving) return new DriverInput(0f, 0f, 1f);

            string goal = Goal();
            StopZone stop = goal == null ? null : s.Map.Stop(goal);
            VehicleModel car = s.Car;
            bool fuelStop = goal == "C", end = goal == "END";
            float toStop = stop == null ? 999f : end ? stop.x - car.X : stop.z - car.Z;
            if (stop != null && Math.Abs(toStop) < 1.2f && car.Stopped && stop.Contains(car.X, car.Z)) return Serve(goal, fuelStop, end);

            float target = s.Rules.maxSpeedKmh / 3.6f * 0.85f;
            if (stop != null && (end ? car.Z > 158f : true) && toStop > -1f) target = Math.Min(target, Allowed(toStop));
            float line = s.Map.Signal("main").z - 2.4f - VehicleModel.Length / 2f - car.Z;
            bool mustHold = s.Lights.Main != Light.Green && line > -1.5f || s.People.OnRoad && line > -2.5f;
            if (mustHold && line < 40f) target = Math.Min(target, Allowed(line));
            if (car.Z > 128f) target = Math.Min(target, 5.5f);
            if (car.X > 20f && car.Z < 163.6f && !s.SideClear(TurnSignal.Left)) target = Math.Min(target, Allowed(52f - car.X));
            if (fuelStop && car.Z > 80f) target = Math.Min(target, 4f);
            float ahead = GapAhead();
            target = Math.Min(target, Allowed(ahead - 3f));
            // still in the left lane: change before the stop line, not in the junction
            if (car.Z > 119f && car.X < -2.7f && car.Z < 146f && !s.SideClear(TurnSignal.Right)) target = Math.Min(target, Allowed(141f - car.Z));
            // out of the station: signal, wait at the edge of the lane until somebody leaves room
            if (car.Z > 107f && car.X < -5.8f)
            {
                if (s.Signals.State != TurnSignal.Right) s.PressSignal(TurnSignal.Right);
                if (car.Z > 108f && !LaneOpen()) target = Math.Min(target, Allowed(-7.6f - car.X));
            }
            // in the lane again: the next lane change gets its own signal
            else if (car.Z > 107f && car.Z < 119f && s.Signals.State == TurnSignal.Right) s.PressSignal(TurnSignal.Right);

            Pt aim = Aim(fuelStop);
            float turn = Mathx.Angle((float)Math.Atan2(aim.x - car.X, aim.z - car.Z) - car.Heading);
            float steer = Mathx.Clamp(turn * 2.2f, -1f, 1f);
            bool faster = car.Speed < target - 0.3f, slower = car.Speed > target + 0.2f;
            return new DriverInput(steer, faster ? 1f : 0f, slower || target < 0.1f ? Mathx.Clamp((car.Speed - target) * 0.5f + 0.15f, 0.15f, 1f) : 0f);
        }

        static float Allowed(float distance) { return distance <= 0.15f ? 0f : (float)Math.Sqrt(2f * 1.8f * distance); }

        string Goal()
        {
            if (s.DoorOpen) return s.Zone.id;
            foreach (string id in new[] { "A", "B" })
                if (!served.Contains(id) && s.Graph.DistanceTo(id, s.Car.X, s.Car.Z) >= 0f && (s.Passengers.LeavingAt(id) > 0 || s.Passengers.WaitingAt(id) > 0)) return id;
            if (WantsFuel && !served.Contains("C") && s.Car.Z < s.Map.Stop("C").z + 3f) return "C";
            return "END";
        }

        DriverInput Serve(string goal, bool fuelStop, bool end)
        {
            var hold = new DriverInput(0f, 0f, 1f);
            if (wait > 0f) return hold;
            wait = 0.4f;
            if (fuelStop)
            {
                if (s.Fuel.Liters > 3f)
                {
                    if (!s.EngineOn) s.ToggleEngine();
                    else served.Add(goal);
                }
                else if (s.EngineOn) s.ToggleEngine();
                else s.Refuel(3);
                return hold;
            }
            if (s.DoorOpen) atStop += 0.4f;
            bool boarding = atStop < 20f && s.Passengers.SeatsTaken < s.Rules.capacity && !end && s.Passengers.WaitingAt(goal) > 0;
            bool walking = s.Passengers.SeatsTaken > s.Passengers.OnBoard;
            if (atStop > 24f && !s.DoorClosing && s.DoorOpen) s.ToggleDoor();
            bool busy = s.DoorClosing || s.Passengers.DoorBusy || walking || boarding || (end ? s.Passengers.SeatsTaken > 0 : s.Passengers.LeavingAt(goal) > 0);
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

        /// <summary>Next point to steer at. Signals and mirrors come before every lane change.</summary>
        Pt Aim(bool fuelStop)
        {
            VehicleModel car = s.Car;
            float look = 5f + car.Speed * 0.5f, z = car.Z + look;
            float left = -s.Map.laneCentres[0], right = -s.Map.laneCentres[1];
            // on Juanda: the stop is at the left kerb, so signal and wait for a gap in the lane beside
            if (car.Z > 146f && car.X > 7f)
            {
                float at = car.X + 6f;
                if (car.Z > 163.6f) return new Pt(at, 164.75f);
                if (s.Signals.State != TurnSignal.Left) s.PressSignal(TurnSignal.Left);
                return new Pt(at, s.Signals.OnFor > 0.8f && s.SideClear(TurnSignal.Left) ? 164.75f : 162.3f);
            }
            if (car.Z > 146f)
            {
                float side, at = s.Graph.Route.Project(car.Position, out side), h;
                return s.Graph.Route.Point(Math.Min(s.Graph.Route.Length - 0.1f, at + 4.5f), out h);
            }
            if (fuelStop && car.Z > 74f)
            {
                if (car.Z < 88f && s.Signals.State != TurnSignal.Left) s.PressSignal(TurnSignal.Left);
                return new Pt(car.Z < 89f ? left : -10.4f, car.Z + 4.2f);
            }
            if (car.Z > 100f && car.X < -5.6f)
                return car.Z < 109f ? new Pt(-10.4f, car.Z + 4f) : new Pt(left, car.Z + 4f);
            if (car.Z > 119f)
            {
                if (car.X < -2.7f)
                {
                    if (s.Signals.State != TurnSignal.Right) s.PressSignal(TurnSignal.Right);
                    if (!s.MirrorChecked) s.CheckMirrors();
                    if (s.Signals.OnFor < 1.2f || !s.SideClear(TurnSignal.Right)) return new Pt(left, z);
                }
                return new Pt(right, z);
            }
            return new Pt(car.X < -5.4f ? left : -4.1f, z);
        }

        bool LaneOpen()
        {
            foreach (TrafficCar c in s.Traffic.Cars)
                if (Math.Abs(c.X + s.Map.laneCentres[0]) < 1.2f && c.Z > s.Car.Z - 3.5f - c.Speed * 1.5f && c.Z < s.Car.Z + 7f) return false;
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
                if (along > 0f && along < 40f && side < (c.Width + VehicleModel.Width) / 2f + (c.Kind == CarKind.Motor ? 0.08f : 0.3f)) best = Math.Min(best, along - (c.Length + VehicleModel.Length) / 2f);
            }
            return best;
        }
    }
}
