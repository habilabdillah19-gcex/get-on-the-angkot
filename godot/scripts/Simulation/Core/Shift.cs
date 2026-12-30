using System;
using System.Collections.Generic;
using System.Globalization;

namespace Angkot3D
{
    public enum ShiftPhase
    {
        Driving,
        /// <summary>Vehicle stands after a collision until the driver has checked it.</summary>
        MustInspect, Inspecting, Refuelling, WaitingForRescue,
        /// <summary>The driver has got out after a contact: walks, talks, and waits for the decision about money.</summary>
        OnFoot, Settling,
        /// <summary>Segment done, all passengers out.</summary>
        RitDone,
        /// <summary>Taken away: the angkot was not safe to drive.</summary>
        Towed,
        /// <summary>Contact with a pedestrian. The shift ends safely.</summary>
        Incident,
        DayDone
    }

    /// <summary>
    /// The whole game state and its rules, without the engine. The scene only sends input and contacts in and
    /// draws what is in here, so tests and the game run exactly the same logic.
    /// </summary>
    public sealed partial class Shift
    {
        public const float FixedStep = 0.02f;
        public readonly GameRules Rules;
        public readonly RouteMap Map;
        public readonly FuelStationTable Stations;
        public readonly GameClock Clock;
        public readonly Demand Demand;
        public readonly VehicleModel Car = new VehicleModel();
        public readonly TurnSignals Signals = new TurnSignals();
        public readonly SignalController Lights;
        public readonly Traffic Traffic;
        public readonly Pedestrians People;
        /// <summary>People on the pavements. They are scenery with a will of their own and never on the road.</summary>
        public readonly Strollers Strollers;
        public readonly Passengers Passengers;
        public readonly Patrol Patrol;
        public readonly Rivals Rivals;
        public readonly RuleEngine Law = new RuleEngine();
        public readonly Career Career;
        public VehicleDamage Damage { get; private set; }
        public FuelTank Fuel { get; private set; }
        public Ledger Ledger { get; private set; }

        readonly Rng rng;
        readonly Queue<ShiftEvent> events = new Queue<ShiftEvent>();
        bool silent;
        readonly List<float> horns = new List<float>();
        float time, lastHorn = -99f, mirrorUntil = -1f, mirrorAt = -99f, wrongFor, phaseTime, refuelLeft, stoppedInZone, blockingFor, unsafeUntil = -1f;
        float lastAsked = -99f;
        int refuelCost, transaction;
        readonly List<TrafficCar> toPass = new List<TrafficCar>();
        bool passing, passedBadly;
        bool lowAnnounced, reserveAnnounced;
        int lane;
        float lastZ;

        public ShiftPhase Phase { get; private set; }
        public bool EngineOn { get; private set; } = true;
        public bool DoorOpen { get; private set; }
        public bool DoorClosing { get; private set; }
        /// <summary>0 closed to 1 open, for the sliding door.</summary>
        public float DoorPosition { get; private set; }
        public float RoadPressure { get; private set; }
        public int Reputation { get; private set; } = 100;
        public int Rit { get; private set; } = 1;
        public int Day { get; private set; } = 1;
        public int PassengersServed { get; private set; }
        public float LastHornAgo { get { return time - lastHorn; } }
        public ImpactZone LastImpact { get; private set; }
        /// <summary>Strength of the last hit and seconds since, for the camera.</summary>
        public float LastImpactSpeed { get; private set; }
        public float LastImpactAgo { get { return time - impactTime; } }
        float impactTime = -99f;
        public float PhaseProgress { get; private set; }

        public Shift(GameRules rules, RouteMap map, FuelStationTable stations, HolidayTable holidays, DateTime day, uint seed, Weather? weather = Weather.Clear)
            : this(rules, map, stations, holidays, day.Date.AddMinutes(GameClock.Minutes(rules.clockStart)), new Rng(seed), Weather.Clear, new Career())
        {
            Damage = new VehicleDamage(rules);
            Ledger = new Ledger(rules.startingCashRp);
            NewTank(rules.startingFuelL);
            Car.Place(map.startX, map.startZ, 0f);
            Passengers.StartOnBoard(7);
            // a weather that was asked for holds for the first trip
            if (weather.HasValue) Trip = new TripLog { timeLeft = rules.sectionSeconds };
            else PlanTrip();
            if (weather == Weather.Rain) RainAllTheWay();
            FollowRain(false);
        }

        Shift(GameRules rules, RouteMap map, FuelStationTable stations, HolidayTable holidays, DateTime now, Rng rng, Weather weather, Career career)
        {
            rules.Validate();
            Rules = rules;
            Map = map;
            Stations = stations;
            this.rng = rng;
            Career = career;
            Clock = new GameClock(now, rules.duskStart, rules.nightFull);
            Demand = new Demand(rules, Clock, holidays, weather);
            Lights = new SignalController(rng.Range(0f, SignalController.Cycle));
            Traffic = new Traffic(map, new Rng(rng.State ^ 0x5bd1e995));
            People = new Pedestrians(map, new Rng(rng.State ^ 0x2545f491));
            Strollers = new Strollers(map, new Rng(rng.State ^ 0x1b873593));
            Passengers = new Passengers(rules, map, rng);
            Patrol = new Patrol(map);
            Rivals = new Rivals(map, new Rng(rng.State ^ 0x7f4a7c15));
            Compete();
            Patrol.Ordered += again =>
            {
                Law.Watch(Violation.RestrictedStop, true);
                if (again) Say("Satpol PP: ayo, jalan!", Tone.Bad, "Petugas menunggu sampai Anda pergi");
                Passengers.Upset(4f);
            };
            Traffic.Scolded += (car, words) =>
            {
                RoadPressure = Mathx.Clamp(RoadPressure + 8f, 0f, 100f);
                Passengers.Upset(3f);
                Say("\u201c" + words + "\u201d", Tone.Bad, (car.Kind == CarKind.Motor ? "Pengendara motor" : car.Kind == CarKind.Angkot ? "Sopir angkot lain" : car.Kind == CarKind.Truck ? "Sopir truk" : "Pengemudi mobil") + " marah");
            };
            Passengers.Arrived += p =>
            {
                Trip.arrived++;
                Trip.patience += p.patience;
            };
            Passengers.Arrived += Pay;
            Passengers.Boarded += p =>
            {
                Taken++;
                Trip.full |= Passengers.OnBoard >= rules.capacity;
                Say("Penumpang " + Passengers.OnBoard + "/" + rules.capacity, Tone.Info, p.dropZ > 0f ? "Turun di pinggir jalan sebelum " + StopName(p.destinationStopId) : "Tujuan " + StopName(p.destinationStopId));
            };
            Passengers.Refused += p => Say("Angkot penuh", Tone.Warn, "Penumpang menunggu angkot berikutnya");
            Passengers.LeftAngry += p =>
            {
                if (p.askedToLeaveEarly && time - lastAsked > 20f)
                {
                    lastAsked = time;
                    Say("Penumpang minta turun", Tone.Warn, "Menepi begitu ada tempat");
                }
                Trip.angry++;
                Lose(p.askedToLeaveEarly ? 3 : 1);
            };
            Passengers.CallsOut += p => Say("\u201cKiri, Bang!\u201d", Tone.Info, "Penumpang turun di pinggir jalan, " + (int)Math.Max(0f, p.dropZ - Car.Z) + " m lagi");
            Passengers.Missed += p =>
            {
                Lose(1);
                Complain(Cause.Missed, true);
            };
            Law.Raised += r =>
            {
                Trip.offences++;
                Lose(r.Reputation);
                Say(r.Text, r.Authority == Authority.None ? Tone.Warn : Tone.Bad, r.Detail);
            };
        }

        // ---------------------------------------------------------------- queries

        public StopZone Zone { get { return Map.ZoneAt(Car.X, Car.Z); } }
        public bool RoadWorthy { get { return Damage.Drivable && Phase == ShiftPhase.Driving; } }
        public bool CanDrive { get { return RoadWorthy && EngineOn && !DoorOpen && !Fuel.Empty; } }
        public bool CanOpenDoor { get { return Phase == ShiftPhase.Driving && Car.Stopped && (AtStop || AtKerb); } }
        public int RemainingSetoran { get { return Math.Max(0, Rules.setoranTargetRp - Ledger.Revenue); } }
        public float RouteProgress { get { return Map.Progress(Car.Z); } }
        public float RangeKm { get { return Fuel.RangeKm(Demand.Congestion); } }
        public bool MirrorChecked { get { return time < mirrorUntil; } }
        /// <summary>Seconds since the driver turned round, and over which shoulder.</summary>
        public float MirrorAgo { get { return time - mirrorAt; } }
        public TurnSignal MirrorSide { get; private set; }
        public bool HornReady { get { return LastHornAgo >= Rules.hornCooldownSec; } }
        public bool AtEnd { get { StopZone z = Zone; return z != null && z.Kind == StopKind.End; } }

        /// <summary>Simulated kilometres for metres in the scene.</summary>
        public float Km(float metres) { return metres * Rules.distanceCompression / 1000f; }

        /// <summary>The one station of the route that lies on the side of the angkot.</summary>
        FuelStation Pumps { get { return Array.Find(Stations.stations, s => s.Modeled); } }

        public string StopName(string id) { return id == StopZone.Anywhere ? StopZone.Kerb.label : Map.Stop(id).label; }

        /// <summary>Fuel stations with road distance. Only the modeled one can be chosen as a goal.</summary>
        public List<StationOption> FuelOptions()
        {
            var list = new List<StationOption>();
            foreach (FuelStation s in Stations.stations)
            {
                if (!s.Modeled)
                {
                    list.Add(new StationOption(s, s.referenceKm, false));
                    continue;
                }
                float metres = Map.DistanceTo(s.stopId, Car.X, Car.Z), km = metres < 0f ? -1f : Km(metres);
                list.Add(new StationOption(s, km, km >= 0f && km <= Fuel.SafeRangeKm(Demand.Congestion)));
            }
            return list;
        }

        /// <summary>True when the lane next to the angkot is free.</summary>
        public bool SideClear(TurnSignal side)
        {
            float reach = side == TurnSignal.Right ? 2.6f : -2.6f;
            Pt push, beside = Car.Position + Pt.Right(Car.Heading) * reach, forward = Pt.Forward(Car.Heading);
            foreach (TrafficCar c in Traffic.Cars)
            {
                // one metre in front, and more room behind for a faster car; a queue that lets the angkot in is enough
                float behind = 1f + Math.Min(4f, c.Speed * 1.2f);
                var target = new Box(beside + forward * ((1f - behind) / 2f), Car.Heading, VehicleModel.Length + 1f + behind, 1.9f);
                if (target.Overlaps(c.Box, out push)) return false;
            }
            return true;
        }

        public bool TryNextEvent(out ShiftEvent e)
        {
            e = events.Count > 0 ? events.Dequeue() : default(ShiftEvent);
            return e.Text != null;
        }

        // ---------------------------------------------------------------- driver commands

        public void PressSignal(TurnSignal side) { if (!DriverOut) Signals.Press(side, Car); }

        public bool Horn()
        {
            if (!HornReady || DriverOut) return false;
            lastHorn = time;
            horns.RemoveAll(t => time - t > Rules.hornSpamWindowSec);
            horns.Add(time);
            bool spam = horns.Count > Rules.hornSpamCount;
            Law.Watch(Violation.HornSpam, spam);
            if (spam)
            {
                RoadPressure = Mathx.Clamp(RoadPressure + 8f, 0f, 100f);
                Passengers.Upset(4f);
                Complain(Cause.Horn);
            }
            else HornHeard();
            return true;
        }

        /// <summary>The driver turned the head to one side and sees what is there. The road behind needs "Cek spion".</summary>
        public void LookAside(TurnSignal side)
        {
            if (DriverOut || side == TurnSignal.Off || Phase != ShiftPhase.Driving) return;
            mirrorUntil = time + 4f;
        }

        public void CheckMirrors()
        {
            if (DriverOut) return;
            mirrorUntil = time + 4f;
            // a second press while the driver still looks back changes nothing
            if (MirrorAgo >= LookBack.Total)
            {
                mirrorAt = time;
                MirrorSide = Signals.State == TurnSignal.Left ? TurnSignal.Left : TurnSignal.Right;
            }
            TurnSignal side = MirrorSide;
            string name = side == TurnSignal.Left ? "kiri" : "kanan";
            if (SideClear(side)) Say("Sisi " + name + " kosong", Tone.Good, "Tetap beri sein dan periksa lagi");
            else Say("Ada kendaraan di " + name, Tone.Warn, "Tunggu sampai aman");
        }

        public bool ToggleDoor()
        {
            if (DoorOpen)
            {
                // Whoever is on the step may finish, nobody new starts.
                DoorClosing = true;
                if (Passengers.DoorBusy) Say("Pintu segera ditutup", Tone.Info, "Tunggu penumpang di pintu");
                else CloseDoor();
                return true;
            }
            StopZone zone = Zone;
            if (!Car.Stopped) return Refuse("Pintu terkunci saat jalan", "Berhenti dulu");
            if (Phase != ShiftPhase.Driving) return Refuse("Periksa kendaraan dulu", "");
            if (zone != null && zone.Kind == StopKind.Fuel || !AtStop && !AtKerb) return Refuse("Belum di tepi kiri", "Menepi dulu, baru buka pintu");
            DoorOpen = true;
            if (!AtStop) StoppedAnywhere();
            stoppedInZone = 0f;
            return true;
        }

        void CloseDoor()
        {
            DoorOpen = false;
            DoorClosing = false;
        }

        public bool ToggleEngine()
        {
            if (EngineOn)
            {
                if (!Car.Stopped) return Refuse("Berhenti dulu", "Mesin tidak bisa dimatikan saat jalan");
                EngineOn = false;
                return true;
            }
            if (Phase != ShiftPhase.Driving || !Damage.Drivable) return Refuse("Periksa kendaraan dulu", "");
            if (Fuel.Empty) return Refuse("Bensin habis", "Panggil bantuan");
            EngineOn = true;
            return true;
        }

        public bool ToggleReverse()
        {
            return Car.SelectReverse(!Car.Reverse) || Refuse("Berhenti dulu", "Ganti gigi saat berhenti");
        }

        public bool Inspect()
        {
            if (CanStepOut) return StepOut();
            if (Phase != ShiftPhase.MustInspect || Encounter != null || !Car.Stopped) return false;
            Enter(ShiftPhase.Inspecting);
            return true;
        }

        public bool Refuel(int liters)
        {
            StopZone zone = Zone;
            if (Phase != ShiftPhase.Driving) return false;
            if (zone == null || zone.Kind != StopKind.Fuel) return Refuse("Bukan SPBU", "Masuk ke jalur pompa " + Pumps.name);
            if (!Car.Stopped) return Refuse("Berhenti dulu", "");
            if (EngineOn) return Refuse("Matikan mesin dulu", "Mesin harus mati saat mengisi");
            if (liters <= 0 || liters > Fuel.Room + 0.001f) return Refuse("Tangki tidak muat", "");
            int cost = liters * Rules.fuelPriceRpPerLiter;
            if (cost > Ledger.Cash) return Refuse("Uang tidak cukup", "Perlu " + Money(cost));
            refuelLeft = liters;
            refuelCost = cost;
            Enter(ShiftPhase.Refuelling);
            return true;
        }

        public bool RepairAtWorkshop()
        {
            StopZone zone = Zone;
            bool here = Phase == ShiftPhase.Towed || Phase == ShiftPhase.Driving && zone != null && zone.Kind == StopKind.Workshop && Car.Stopped;
            if (!here) return Refuse("Bukan bengkel", "");
            if (Damage.RepairEstimate == 0) return Refuse("Angkot tidak perlu diperbaiki", "");
            if (!Post(EntryType.Repair, -Damage.RepairEstimate, "Bengkel")) return Refuse("Uang tidak cukup", "Biaya " + Money(Damage.RepairEstimate));
            Say("Angkot selesai diperbaiki", Tone.Good, Money(Ledger.Entries[Ledger.Entries.Count - 1].amountRp));
            Damage.Repair();
            Clock.Advance(15f);
            return true;
        }

        /// <summary>Roadside help when the tank is empty. The angkot stays where it is.</summary>
        public bool CallRescue()
        {
            if (Phase != ShiftPhase.Driving || !Fuel.Empty || !Car.Stopped) return false;
            Enter(ShiftPhase.WaitingForRescue);
            return true;
        }

        public bool Buy(Upgrade item)
        {
            if (!Career.Buy(item, Rules, Ledger, Clock.Text)) return Refuse("Belum bisa dibeli", "Harga " + Money(Career.Price(item, Rules)));
            Fuel.ConsumptionFactor = Career.engine ? 0.85f : 1f;
            Say("Pembelian berhasil", Tone.Good, Career.Title);
            return true;
        }

        /// <summary>Ends the trip after all passengers have left at the end of the segment.</summary>
        public bool FinishRit()
        {
            if (Phase != ShiftPhase.Driving || !AtEnd || !Car.Stopped || DoorOpen || Passengers.SeatsTaken > 0) return false;
            EngineOn = false;
            Judge();
            GiveAward();
            Enter(ShiftPhase.RitDone);
            return true;
        }

        public bool NextRit()
        {
            if (Phase == ShiftPhase.Towed)
            {
                if (!Damage.Drivable) return Refuse("Angkot belum layak jalan", "Perbaiki dulu di bengkel");
            }
            else if (Phase != ShiftPhase.RitDone) return false;
            Clock.Advance(Rules.returnMinutes);
            if (Clock.MinuteOfDay >= GameClock.Minutes(Rules.shiftEnd) || Clock.MinuteOfDay < GameClock.Minutes("05:00"))
            {
                Phase = ShiftPhase.RitDone;
                EndDay();
                return false;
            }
            Rit++;
            Begin(3 + rng.Below(4) + (Demand.CommuterPeak ? 3 : 0));
            return true;
        }

        /// <summary>Pays the owner. The rent is limited by the cash that is there.</summary>
        public bool EndDay()
        {
            if (Phase != ShiftPhase.RitDone && Phase != ShiftPhase.Towed && Phase != ShiftPhase.Incident) return false;
            int rent = Math.Min(Career.DailyRent(Rules), Ledger.Cash);
            if (rent > 0) Post(EntryType.Setoran, -rent, "Pemilik angkot");
            if (Career.fleet > 0) Post(EntryType.FleetIncome, Career.fleet * Rules.setoranTargetRp, "Setoran armada");
            Enter(ShiftPhase.DayDone);
            return true;
        }

        public bool NextDay()
        {
            if (Phase != ShiftPhase.DayDone) return false;
            Day++;
            Rit = 1;
            Clock.NextDay(Rules.clockStart);
            // Keep going even when broke: the owner lends enough for a safe start.
            int carried = Math.Max(Ledger.Cash, Rules.fuelPriceRpPerLiter * 3);
            Ledger = new Ledger(carried);
            transaction = 0;
            if (!Damage.Drivable) Damage.Repair();
            if (Fuel.Low) NewTank(Rules.startingFuelL);
            Begin(9);
            return true;
        }

        void Begin(int onBoard)
        {
            Passengers.Restore(new Passenger[0], Passengers.NextId);
            Passengers.StartOnBoard(onBoard);
            Traffic.Clear();
            People.Clear();
            Strollers.Clear();
            Patrol.Reset();
            Signals.Off();
            Car.Place(Map.startX, Map.startZ, 0f);
            lastZ = Car.Z;
            lane = 0;
            CloseDoor();
            EngineOn = !Fuel.Empty;
            RoadPressure = 0f;
            Encounter = null;
            Traffic.OnFoot = null;
            Compete();
            PlanTrip();
            FollowRain(false);
            Enter(ShiftPhase.Driving);
        }

        // ---------------------------------------------------------------- simulation

        /// <summary>One fixed step. The caller integrates or measures the pose of <see cref="Car"/> afterwards.</summary>
        public void Step(float dt, DriverInput input)
        {
            if (Phase == ShiftPhase.RitDone || Phase == ShiftPhase.Towed || Phase == ShiftPhase.Incident || Phase == ShiftPhase.DayDone) return;
            time += dt;
            Clock.Advance(dt * Rules.minutesPerRealSecond);
            Lights.Step(dt);
            Law.Step(dt);
            Damage.Step(dt);
            Work(dt);
            CountDown(dt);
            FollowRain(true);

            input = input.Clean();
            if (!CanDrive) input.Gas = 0f;
            if (DoorOpen || Phase != ShiftPhase.Driving) input.Brake = 1f;
            float grip = Demand.Weather == Weather.Rain ? 0.72f : 1f;
            float handling = Damage.Handling + (Career.brakes ? 0.15f : 0f);
            Car.Drive(dt, input, Rules.maxSpeedKmh / 3.6f, grip, handling);
            if (Signals.State == TurnSignal.Left) lastLeft = time;
            Signals.Step(dt, Car);
            DoorPosition = Mathx.Toward(DoorPosition, DoorOpen ? 1f : 0f, dt / 0.7f);
            BurnFuel(dt);

            StopZone zone = Zone;
            StopZone open = DoorOpen && !DoorClosing && DoorPosition > 0.98f ? AtStop ? zone : StopZone.Kerb : null;
            Passengers.Appeal = 0.5f + 0.5f * Reputation / 100f;
            Passengers.Step(dt, Demand, Car, open, Mood(zone));
            if (NgetemStage > 0) Complain(NgetemStage > 1 ? Cause.Fed : Cause.Slow);
            StandBy(dt);
            Comfort(dt);
            if (DoorClosing && !Passengers.DoorBusy) CloseDoor();
            Traffic.PlayerServes = DoorOpen && !DoorClosing;
            Traffic.Step(dt, Lights, Car, Signals, People, Demand.Congestion * Level.Density);
            Rivals.Step(dt, Traffic, Passengers, Car);
            People.Step(dt, Lights, Car, Traffic.Cars);
            Strollers.Step(dt, Car, Clock.Night);
            StepEncounter(dt);
            Watch(dt, zone);
            lastZ = Car.Z;
        }

        /// <summary>Only the street moves, for a picture of it while the shift itself waits: no clock, no passengers, no events.</summary>
        public void StreetGoesOn(float dt)
        {
            silent = true;
            Lights.Step(dt);
            Traffic.Step(dt, Lights, Car, Signals, People, Demand.Congestion * Level.Density);
            People.Step(dt, Lights, Car, Traffic.Cars);
            Strollers.Step(dt, Car, Clock.Night);
            silent = false;
        }

        /// <summary>Progress of things that take time: checking, refuelling, waiting for help.</summary>
        void Work(float dt)
        {
            phaseTime += dt;
            switch (Phase)
            {
                case ShiftPhase.Inspecting:
                    PhaseProgress = Mathx.Clamp01(phaseTime / Rules.inspectionSec);
                    if (phaseTime < Rules.inspectionSec) return;
                    if (!Damage.Drivable)
                    {
                        Tow();
                        return;
                    }
                    Say("Angkot masih layak jalan", Tone.Good, "Kondisi " + Damage.Condition + "%, perkiraan bengkel " + Money(Damage.RepairEstimate));
                    Enter(ShiftPhase.Driving);
                    EngineOn = !Fuel.Empty;
                    break;
                case ShiftPhase.Refuelling:
                    float queue = Pumps.queueSeconds, total = queue + refuelLeft * Rules.refuelSecondsPerLiter;
                    PhaseProgress = Mathx.Clamp01(phaseTime / total);
                    if (phaseTime < total) return;
                    if (Post(EntryType.Fuel, -refuelCost, Pumps.name + ", " + refuelLeft + " L"))
                    {
                        Fuel.Add(refuelLeft);
                        Say("Bensin +" + refuelLeft + " L", Tone.Good, "Dibayar " + Money(refuelCost));
                        lowAnnounced = reserveAnnounced = false;
                    }
                    Enter(ShiftPhase.Driving);
                    break;
                case ShiftPhase.WaitingForRescue:
                    float wait = Rules.rescueMinutes / Rules.minutesPerRealSecond / 4f;
                    PhaseProgress = Mathx.Clamp01(phaseTime / wait);
                    Clock.Advance(dt * Rules.minutesPerRealSecond * 3f);
                    if (phaseTime < wait) return;
                    int cost = Math.Min(Ledger.Cash, Rules.rescueCostRp);
                    if (cost > 0) Post(EntryType.Rescue, -cost, "Bensin darurat");
                    Fuel.Add(Rules.rescueLiters);
                    Say("Bensin darurat +" + Rules.rescueLiters + " L", Tone.Info, "Nyalakan mesin dan menuju SPBU");
                    Enter(ShiftPhase.Driving);
                    break;
            }
        }

        void BurnFuel(float dt)
        {
            if (!EngineOn) return;
            float metres = Math.Abs(Car.Speed) * dt;
            Fuel.Burn(Km(metres), Car.Stopped ? dt * Rules.minutesPerRealSecond : 0f, Demand.Congestion);
            if (Fuel.Empty)
            {
                EngineOn = false;
                Say("Bensin habis", Tone.Bad, "Mesin mati. Menepi dan panggil bantuan");
            }
            else if (Fuel.Liters <= Rules.reserveLiters && !reserveAnnounced)
            {
                reserveAnnounced = true;
                Say("Tinggal bensin cadangan", Tone.Bad, "Isi di " + Pumps.name);
            }
            else if (Fuel.Low && !lowAnnounced)
            {
                lowAnnounced = true;
                Say("Bensin tinggal " + Liters(Fuel.Liters), Tone.Warn, Pumps.name + " ada di kiri jalan, km " + ((Map.First(StopKind.Fuel).z - Map.startZ) / 1000f).ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ','));
            }
        }

        float Mood(StopZone zone)
        {
            float mood = Car.Stopped ? -0.16f * Demand.Congestion : 0.12f;
            if (Phase == ShiftPhase.Refuelling) mood = -0.4f;
            if (DoorOpen) mood = WaitingMood();
            if (!OnTime) mood -= 0.08f;
            if (Demand.Weather == Weather.Rain && DoorOpen) mood -= 0.2f;
            return mood < 0f && Career.seats ? mood * 0.7f : mood;
        }

        void Watch(float dt, StopZone zone)
        {
            Section street = Map.Section(Car.Z);
            bool onMain = Math.Abs(Car.X) < Map.roadHalfWidth;
            float front = Car.Z + VehicleModel.Length / 2f * (float)Math.Cos(Car.Heading), before = lastZ + VehicleModel.Length / 2f * (float)Math.Cos(Car.Heading);
            foreach (MapSignal line in Map.signals)
                if (onMain && Car.Speed > 0.2f && before <= line.z && front > line.z) Law.Watch(Violation.RedLight, Lights.Main(line) == Light.Red);

            bool standing = Car.Stopped && Phase == ShiftPhase.Driving;
            bool waits = standing && zone != null && zone.Kind == StopKind.Restricted && !QueueAhead();
            Patrol.Step(dt, Car, waits);
            // the episode lasts as long as the angkot stays, so it counts once
            if (waits && Patrol.State == PatrolState.Ordering) Law.Watch(Violation.RestrictedStop, true);

            bool ngetem = standing && DoorOpen && !Passengers.DoorBusy;
            stoppedInZone = DoorOpen ? stoppedInZone + (ngetem ? dt : 0f) : 0f;
            Law.Watch(Violation.Ngetem, stoppedInZone > NgetemLimit);

            bool blocks = standing && Traffic.PlayerBlocks;
            blockingFor = blocks ? blockingFor + dt : 0f;
            RoadPressure = Mathx.Clamp(RoadPressure + (blocks ? AtStop ? 1.6f : 5f : stoppedInZone > 6f ? 0f : -4f) * dt, 0f, 100f);
            // away from a stop nobody understands why the angkot stands here
            Law.Watch(Violation.Blocking, blockingFor > Rules.blockingGraceSec + (DoorOpen && !AtStop ? 4f : 8f) && (zone == null || !zone.Boarding));

            WatchOtherSide(dt, onMain && street.Kind != StreetKind.OneWay && Car.X > 1f && Math.Cos(Car.Heading) > 0.5 && Car.Speed > 1f);
            Law.Watch(Violation.OffRoute, Car.Z > Map.endZ + 90f);

            if (onMain && Math.Cos(Car.Heading) > 0.8) WatchLane(street);
        }

        bool QueueAhead()
        {
            foreach (TrafficCar c in Traffic.Cars)
                if (Math.Abs(c.X - Car.X) < 1.3f && c.Z > Car.Z && c.Z - Car.Z < 9f && c.Speed < 2f) return true;
            return false;
        }

        /// <summary>Passing over the broken middle line is allowed while nobody comes. Staying there, or meeting somebody, is not.</summary>
        void WatchOtherSide(float dt, bool over)
        {
            if (over && !passing)
            {
                passing = true;
                passedBadly = false;
                wrongFor = 0f;
                toPass.Clear();
                foreach (TrafficCar c in Traffic.Cars)
                    if (!c.Parked && c.X < 0f && c.X > -Map.roadHalfWidth && c.Z > Car.Z - 2f && c.Z < Car.Z + 30f) toPass.Add(c);
            }
            if (passing)
            {
                wrongFor += dt;
                bool wrong = over && (!Map.MayOvertake(Car.X, Car.Z) || wrongFor > 9f || Traffic.OncomingDistance(Car) < 24f);
                passedBadly |= wrong;
                Law.Watch(Violation.WrongSide, wrong);
            }
            if (!passing || Car.X > 0f) return;
            passing = false;
            int passed = toPass.FindAll(c => c.Z < Car.Z).Count;
            if (passed > 0 && !passedBadly) Say("Berhasil menyalip", Tone.Good, passed + " kendaraan dilewati, jalur lawan kosong");
        }

        void WatchLane(Section street)
        {
            // where the number of lanes changes nobody has to signal to follow the road
            if (Car.Z < street.minZ + 30f || Car.Z > street.maxZ - 30f)
            {
                lane = street.Lane(Car.X);
                return;
            }
            int now = street.Lane(Car.X);
            if (now == lane || lane < street.own.Length && Math.Abs(Car.X - street.own[now]) > Math.Abs(Car.X - street.own[lane]) - 0.5f) return;
            TurnSignal needed = now > lane ? TurnSignal.Right : TurnSignal.Left;
            lane = now;
            bool signalled = Signals.State == needed && Signals.OnFor > 0.7f;
            if (!signalled || !SideClear(needed)) unsafeUntil = time + 3f;
            // Pulling in to a stop or the pumps is a lane change like any other.
            Law.Watch(Violation.LaneChangeWithoutSignal, !signalled);
        }

        /// <summary>Whether the driver just changed lanes without signalling or without room.</summary>
        public bool UnsafeManoeuvre { get { return time < unsafeUntil; } }

        /// <summary>Physical contact, reported by HeadlessPhysics.</summary>
        public void Touch(Contact contact)
        {
            if (Phase == ShiftPhase.Incident || Phase == ShiftPhase.Towed) return;
            if (contact.Other.StartsWith("W", StringComparison.Ordinal))
            {
                if (contact.DeltaSpeed < 0.3f || !contact.PlayerMovedIn || contact.Other == settledWith || Phase == ShiftPhase.OnFoot || Phase == ShiftPhase.MustInspect) return;
                Car.Halt();
                EngineOn = false;
                Passengers.Upset(15f);
                Passengers.Scare(60f);
                Pedestrian person = People.Find(contact.Other);
                if (person != null)
                {
                    Knocked(person, contact.DeltaSpeed);
                    return;
                }
                Lose(25);
                IncidentText = "Ada pejalan kaki tersenggol";
                Say("Insiden dengan pejalan kaki", Tone.Bad, "Shift dihentikan dan bantuan dipanggil");
                Enter(ShiftPhase.Incident);
                return;
            }
            TrafficCar other = Traffic.Find(contact.Other);
            if (Scraped(other, contact)) return;
            // Kerbs and posts forgive a gentle touch.
            if (other == null && contact.DeltaSpeed < 2f * Rules.collisionThresholdMps) return;
            int before = Damage.RepairEstimate;
            if (!Damage.Register(contact)) return;
            LastImpact = contact.Zone;
            LastImpactSpeed = contact.DeltaSpeed;
            impactTime = time;
            Trip.hits++;
            if (other != null)
            {
                other.HeldFor = 6f;
                other.Speed = 0f;
            }
            bool fault = contact.PlayerMovedIn || UnsafeManoeuvre;
            Passengers.Upset(15f);
            Passengers.Scare(25f + contact.DeltaSpeed * 8f);
            RoadPressure = Mathx.Clamp(RoadPressure + 20f, 0f, 100f);
            if (fault) Lose(5);
            Car.Halt();
            Signals.Off();
            EngineOn = false;
            if (other != null && other.Kind == CarKind.Motor && fault && contact.DeltaSpeed >= BadlyHurt)
            {
                Lose(20);
                IncidentText = "Ada pengendara motor tertabrak keras";
                Say("Insiden dengan pengendara motor", Tone.Bad, "Shift dihentikan dan bantuan dipanggil");
                Enter(ShiftPhase.Incident);
                return;
            }
            if (other != null) Met(other, contact, fault, before);
            Say(other == null || contact.PlayerMovedIn ? "Angkot menabrak" : "Angkot ditabrak", Tone.Bad, ZoneText(contact.Zone) + (other == null ? ", berhenti dan periksa" : ", turun dan selesaikan"));
            Enter(ShiftPhase.MustInspect);
        }

        void Tow()
        {
            Passengers.TransferAll();
            int cost = Math.Min(Ledger.Cash, Rules.towCostRp);
            if (cost > 0) Post(EntryType.Tow, -cost, "Derek ke bengkel");
            Clock.Advance(45f);
            Say("Angkot tidak layak jalan", Tone.Bad, "Diderek ke bengkel, penumpang pindah angkot");
            Enter(ShiftPhase.Towed);
        }

        void Pay(Passenger p)
        {
            if (p.paid) return;
            if (p.gaveUp)
            {
                Say("Penumpang turun tanpa bayar", Tone.Bad, "Tidak tahan lagi, lanjut dengan angkot lain");
                return;
            }
            if (!Ledger.Post("FARE:" + p.id, EntryType.Fare, p.fareRp, Clock.Text, p.id)) return;
            p.paid = true;
            PassengersServed++;
            if (p.patience > 60f) Reputation = Math.Min(100, Reputation + 1);
            Say("+" + Money(p.fareRp), Tone.Good, p.patience > 60f ? "Penumpang puas" : p.patience > 25f ? "Penumpang turun" : "Penumpang mengeluh perjalanan lama");
        }

        bool Post(EntryType type, int amount, string reference)
        {
            if (!Ledger.Post(type + ":" + Day + ":" + (transaction + 1), type, amount, Clock.Text, reference)) return false;
            transaction++;
            return true;
        }

        void Lose(int reputation) { Reputation = Math.Max(0, Reputation - reputation); }
        void Say(string text, Tone tone, string detail) { if (!silent) events.Enqueue(new ShiftEvent(text, tone, detail)); }
        bool Refuse(string text, string detail) { Say(text, Tone.Warn, detail); return false; }

        void Enter(ShiftPhase phase)
        {
            Phase = phase;
            phaseTime = 0f;
            PhaseProgress = 0f;
        }

        void NewTank(float liters)
        {
            Fuel = new FuelTank(Rules, liters) { ConsumptionFactor = Career.engine ? 0.85f : 1f };
            lowAnnounced = reserveAnnounced = false;
        }

        public static string Money(int rupiah)
        {
            return (rupiah < 0 ? "-" : "") + "Rp" + Math.Abs(rupiah).ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.');
        }

        public static string Liters(float liters) { return liters.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " L"; }

        static string ZoneText(ImpactZone zone)
        {
            switch (zone)
            {
                case ImpactZone.Front: return "Bagian depan penyok";
                case ImpactZone.Left: return "Sisi kiri penyok";
                case ImpactZone.Right: return "Sisi kanan penyok";
                default: return "Bagian belakang penyok";
            }
        }

        // ---------------------------------------------------------------- saving

        public SaveData Save()
        {
            var entries = new List<LedgerEntry>(Ledger.Entries);
            var people = new List<Passenger>(Passengers.All);
            return new SaveData
            {
                route = Map.routeId,
                time = Clock.Now.ToString("s", CultureInfo.InvariantCulture), rit = Rit, day = Day, reputation = Reputation, openingCash = Ledger.OpeningCash,
                condition = Damage.Condition, repairEstimate = Damage.RepairEstimate, collisions = Damage.Collisions, damageZones = Damage.Zones,
                nextPassenger = Passengers.NextId, passengersServed = PassengersServed, taken = Taken, rivalTaken = RivalTaken, random = rng.State, x = Car.X, z = Car.Z, heading = Car.Heading,
                fuel = Fuel.Liters, roadPressure = RoadPressure, signalTime = Lights.Time, violations = Law.Counts, rain = Demand.Weather == Weather.Rain,
                doorOpen = DoorOpen, engineOn = EngineOn, mustInspect = Phase == ShiftPhase.MustInspect || Phase == ShiftPhase.OnFoot || Phase == ShiftPhase.Settling || Phase == ShiftPhase.Inspecting,
                phase = Phase.ToString(), ledger = entries.ToArray(), passengers = people.ToArray(), career = Career, trip = Trip, ngetem = stoppedInZone
            };
        }

        /// <summary>Continues a saved shift. Throws when the save comes from another format version.</summary>
        public static Shift Load(SaveData s, GameRules rules, RouteMap map, FuelStationTable stations, HolidayTable holidays)
        {
            if (s.schemaVersion != SaveData.CurrentVersion) throw new InvalidOperationException("Save format " + s.schemaVersion + " is not supported");
            if (s.route != map.routeId) throw new InvalidOperationException("The save is on route " + s.route + ", not " + map.routeId);
            DateTime now = DateTime.ParseExact(s.time, "s", CultureInfo.InvariantCulture);
            var shift = new Shift(rules, map, stations, holidays, now, new Rng(s.random), s.rain ? Weather.Rain : Weather.Clear, s.career)
            {
                Rit = s.rit, Day = s.day, Reputation = s.reputation, PassengersServed = s.passengersServed, Taken = s.taken, RivalTaken = s.rivalTaken, RoadPressure = s.roadPressure, Trip = s.trip,
                DoorOpen = s.doorOpen, DoorPosition = s.doorOpen ? 1f : 0f, EngineOn = s.engineOn,
                Damage = new VehicleDamage(rules, s.condition, s.repairEstimate, s.collisions, s.damageZones), Ledger = new Ledger(s.openingCash, s.ledger)
            };
            foreach (LedgerEntry e in s.ledger) if (e.type != EntryType.Fare && e.type != EntryType.Purchase) shift.transaction++;
            shift.NewTank(s.fuel);
            shift.lowAnnounced = shift.Fuel.Low;
            shift.Lights.Step(s.signalTime - shift.Lights.Time + SignalController.Cycle);
            shift.Law.Restore(s.violations);
            shift.Passengers.Restore(s.passengers, s.nextPassenger);
            shift.Car.Place(s.x, s.z, s.heading);
            shift.lastZ = s.z;
            shift.stoppedInZone = s.ngetem;
            // a save from before the countdown gets a full section
            if (shift.Trip.tripsLeft == 0 && shift.Trip.timeLeft == 0f) shift.Trip.timeLeft = rules.sectionSeconds;
            shift.FollowRain(false);
            shift.lane = map.Section(s.z).Lane(s.x);
            var phase = (ShiftPhase)Enum.Parse(typeof(ShiftPhase), s.phase);
            // Work in progress starts over, nothing has been paid for it yet.
            if (phase == ShiftPhase.Refuelling || phase == ShiftPhase.WaitingForRescue) phase = ShiftPhase.Driving;
            if (s.mustInspect) phase = ShiftPhase.MustInspect;
            shift.Phase = phase;
            if (phase == ShiftPhase.RitDone) shift.Award = new Award(shift);
            return shift;
        }
    }
}
