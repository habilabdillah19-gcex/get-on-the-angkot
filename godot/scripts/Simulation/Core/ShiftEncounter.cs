using System;

namespace Angkot3D
{
    /// <summary>The part of the shift about other people: apologies, compensation, driving off, and what the passengers say.</summary>
    public sealed partial class Shift
    {
        const float GoneAfter = 40f, BadlyHurt = 7f, SoftTouch = 3f, TouchesMotor = 0.25f, WordsEvery = 11f, SorryEvery = 8f, HardBrake = 7f;
        float lastWords = -99f, lastSorry = -99f, speedingFor, standoffFor, shed;
        string settledWith = "";

        /// <summary>The contact that has not been settled yet, or null.</summary>
        public Encounter Encounter { get; private set; }
        public string IncidentText { get; private set; } = "Ada orang tersenggol";
        /// <summary>The seat behind the wheel is empty.</summary>
        public bool DriverOut { get { return Encounter != null && Encounter.OnFoot; } }
        public float LastSorryAgo { get { return time - lastSorry; } }
        public int SpeedLimit { get { return Map.LimitAt(Car.Z); } }
        public bool Speeding { get { return Car.Kmh > SpeedLimit + Rules.speedToleranceKmh; } }
        /// <summary>The driver can get out and talk: after a hit always, after a scrape once the angkot stands.</summary>
        public bool CanStepOut
        {
            get { return Encounter != null && Encounter.Step == EncounterStep.Pending && Car.Stopped && (Phase == ShiftPhase.MustInspect || Phase == ShiftPhase.Driving && !DoorOpen); }
        }
        public bool CanSaySorry { get { return Phase == ShiftPhase.Driving && LastSorryAgo > SorryEvery && Traffic.AngryNear(Car) != null; } }

        // ---------------------------------------------------------------- driver commands

        bool StepOut()
        {
            if (!CanStepOut) return false;
            EngineOn = false;
            Encounter.GetOut(Car, Traffic.Cars);
            Enter(ShiftPhase.OnFoot);
            return true;
        }

        /// <summary>Drives on after a hit without talking to anybody. Only counts as running away once the angkot is gone.</summary>
        public bool DriveOn()
        {
            if (Phase != ShiftPhase.MustInspect || Encounter == null) return false;
            if (Encounter.Person != null) return Refuse("Jangan pergi", "Turun dan tolong dulu");
            if (!Damage.Drivable) return Refuse("Angkot tidak bisa jalan", "Turun dan periksa dulu");
            Enter(ShiftPhase.Driving);
            EngineOn = !Fuel.Empty;
            return true;
        }

        public bool PayDamage()
        {
            if (Phase != ShiftPhase.Settling) return false;
            if (!Post(EntryType.Settlement, -Encounter.AmountRp, "Damai di tempat")) return false;
            RoadPressure = Math.Max(0f, RoadPressure - 20f);
            Settle("\u201cOke, kita damai. Hati-hati, Bang\u201d", Tone.Good, "Ganti rugi " + Money(Encounter.AmountRp));
            return true;
        }

        public bool RefusePay()
        {
            if (Phase != ShiftPhase.Settling) return false;
            Lose(10);
            RoadPressure = Mathx.Clamp(RoadPressure + 15f, 0f, 100f);
            Settle("\u201cWah, tidak bertanggung jawab!\u201d", Tone.Bad, "Reputasi turun");
            if (Encounter.Other != null) Encounter.Other.AngryFor = 8f;
            return true;
        }

        /// <summary>A raised hand behind the wheel. It calms everybody who is shouting nearby.</summary>
        public bool SaySorry()
        {
            if (!CanSaySorry) return false;
            lastSorry = time;
            Traffic.Calm(Car);
            RoadPressure = Math.Max(0f, RoadPressure - 12f);
            Say("Anda mengangkat tangan, minta maaf", Tone.Good, "Pengemudi lain mereda");
            return true;
        }

        // ---------------------------------------------------------------- after a contact

        /// <summary>A light touch of a motorcycle does not stop the angkot. Whether to stop is up to the driver.</summary>
        bool Scraped(TrafficCar other, Contact contact)
        {
            if (other == null || other.Kind != CarKind.Motor || Encounter != null || Phase != ShiftPhase.Driving || other.Id == settledWith) return false;
            if (contact.DeltaSpeed < TouchesMotor || contact.DeltaSpeed >= Rules.collisionThresholdMps || !contact.PlayerMovedIn && !UnsafeManoeuvre) return false;
            Encounter = new Encounter(other, contact.DeltaSpeed, true, false, true, 0);
            other.AngryFor = 6f;
            Trip.hits++;
            RoadPressure = Mathx.Clamp(RoadPressure + 10f, 0f, 100f);
            Passengers.Scare(20f);
            Say("Anda menyerempet motor", Tone.Bad, "Pengendara tidak jatuh. Berhenti dan minta maaf");
            return true;
        }

        /// <summary>Somebody on foot was touched. The driver has to get out and help, there is no way to drive on.</summary>
        void Knocked(Pedestrian person, float speed)
        {
            person.Held = true;
            Trip.hits++;
            LastImpactSpeed = speed;
            impactTime = time;
            RoadPressure = Mathx.Clamp(RoadPressure + 30f, 0f, 100f);
            Lose(speed < SoftTouch ? 15 : 25);
            Signals.Off();
            Encounter = new Encounter(person, speed);
            Say(speed < SoftTouch ? "Anda menyenggol penyeberang" : "Anda menabrak penyeberang", Tone.Bad, "Turun dan tolong dulu");
            Enter(ShiftPhase.MustInspect);
        }

        /// <summary>After a soft touch the person walks on. After a harder one help is called and the day ends.</summary>
        void Helped(Encounter e)
        {
            if (e.Severity < SoftTouch)
            {
                e.Person.Held = false;
                Settle("\u201cSaya tidak apa-apa, cuma kaget\u201d", Tone.Good, "Orangnya melanjutkan menyeberang");
                return;
            }
            Traffic.OnFoot = null;
            Encounter = null;
            Passengers.TransferAll();
            IncidentText = "Penyeberang tertabrak, bantuan sudah datang";
            Say("Bantuan dipanggil", Tone.Bad, "Penumpang pindah ke angkot lain");
            Enter(ShiftPhase.Incident);
        }

        void Met(TrafficCar other, Contact contact, bool fault, int before)
        {
            bool wrongWay = other.Path.way < 0 && Car.X > 0f;
            if (wrongWay) Law.Watch(Violation.WrongSide, true);
            other.AngryFor = fault ? 8f : 0f;
            Encounter = new Encounter(other, contact.DeltaSpeed, fault || wrongWay, wrongWay, false, Damage.RepairEstimate - before);
        }

        void StepEncounter(float dt)
        {
            Encounter e = Encounter;
            Traffic.OnFoot = e != null && e.OnFoot ? new Pt(e.X, e.Z) : (Pt?)null;
            if (e == null) return;
            if (e.Other != null && Traffic.Find(e.Other.Id) == null)
            {
                if (e.OnFoot) Back();
                Encounter = null;
                return;
            }
            if (e.Other != null) e.Other.HeldFor = Math.Max(e.Other.HeldFor, 1f);
            if (!e.OnFoot)
            {
                if ((e.Position - Car.Position).Length > GoneAfter) Left(e);
                return;
            }
            bool there = e.Advance(dt);
            e.KeepInView(Car, Traffic.Cars, dt);
            if (e.Other != null) e.Other.Talking = e.Step != EncounterStep.Walking;
            switch (e.Step)
            {
                case EncounterStep.Walking:
                    if (!there) return;
                    e.Enter(EncounterStep.Talking);
                    if (e.Person != null) Say("\u201cMaaf, Bu, Pak! Ada yang sakit?\u201d", Tone.Info, "Anda membantu ke tepi jalan");
                    else Say(e.Fault ? "\u201cMaaf ya, saya kurang hati-hati\u201d" : "\u201cMaaf, Bang, saya meleng\u201d", Tone.Info, e.Fault ? "Anda minta maaf" : "Pengemudi yang menabrak minta maaf");
                    break;
                case EncounterStep.Talking:
                    if (e.Seconds < 2.6f) return;
                    if (e.Person != null)
                    {
                        Helped(e);
                        return;
                    }
                    e.Other.AngryFor = 0f;
                    Answer(e);
                    break;
                case EncounterStep.Returning:
                    if (!there) return;
                    Back();
                    Encounter = null;
                    break;
            }
        }

        /// <summary>The other one forgives, asks for money, or pays when it was their fault.</summary>
        void Answer(Encounter e)
        {
            if (!e.Fault)
            {
                e.AmountRp = e.OwnDamageRp;
                if (e.AmountRp > 0) Post(EntryType.Compensation, e.AmountRp, "Ganti rugi dari penabrak");
                Settle("Penabrak mengganti kerusakan", Tone.Good, "+" + Money(e.AmountRp));
                return;
            }
            int asked = (int)Math.Round(e.Severity * Rules.settlementRpPerMps * (e.WrongWay ? 2f : 1f) / 5000f) * 5000;
            // a driver with a good name is forgiven more easily
            if (e.Scrape || asked == 0 || !e.WrongWay && Reputation > 80 && e.Severity < 1.6f)
            {
                RoadPressure = Math.Max(0f, RoadPressure - 20f);
                if (e.Scrape) Reputation = Math.Min(100, Reputation + 2);
                Settle("\u201cYa sudah, lain kali hati-hati, Bang\u201d", Tone.Good, "Damai tanpa ganti rugi");
                return;
            }
            e.AmountRp = Math.Min(asked, Ledger.Cash / 1000 * 1000);
            if (e.AmountRp <= 0)
            {
                Lose(3);
                Settle("\u201cYa sudah kalau tidak ada uang\u201d", Tone.Warn, "Damai, tetapi kecewa");
                return;
            }
            e.Enter(EncounterStep.Asking);
            Enter(ShiftPhase.Settling);
            Say("\u201cGanti rugi " + Money(e.AmountRp) + ", ya\u201d", Tone.Warn, e.WrongWay ? "Anda berada di jalur lawan" : "Bayar atau tolak");
        }

        void Settle(string text, Tone tone, string detail)
        {
            Say(text, tone, detail);
            settledWith = Encounter.With;
            Enter(ShiftPhase.OnFoot);
            Encounter.GoBack();
        }

        /// <summary>Behind the wheel again. The look at the damage happened on the way.</summary>
        void Back()
        {
            if (Encounter != null && Encounter.Other != null) Encounter.Other.Talking = false;
            Traffic.OnFoot = null;
            if (!Damage.Drivable)
            {
                Tow();
                return;
            }
            Enter(ShiftPhase.Driving);
            EngineOn = !Fuel.Empty;
            if (Damage.RepairEstimate > 0) Say("Angkot masih layak jalan", Tone.Good, "Kondisi " + Damage.Condition + "%, perkiraan bengkel " + Money(Damage.RepairEstimate));
        }

        /// <summary>The angkot has left the place. Whoever was at fault has run away.</summary>
        void Left(Encounter e)
        {
            settledWith = e.With;
            Encounter = null;
            if (!e.Fault) return;
            e.Other.AngryFor = 8f;
            Law.Watch(Violation.HitAndRun, true);
            RoadPressure = Mathx.Clamp(RoadPressure + 25f, 0f, 100f);
            Passengers.Upset(15f);
            Complain(Cause.Ran, true);
        }

        // ---------------------------------------------------------------- how the ride feels

        void Comfort(float dt)
        {
            float over = Car.Kmh - SpeedLimit;
            speedingFor = Speeding ? speedingFor + dt : 0f;
            if (speedingFor > 1.5f)
            {
                Law.Watch(Violation.Speeding, true);
                Passengers.Scare((10f + over * 0.6f) * dt);
                Complain(Cause.Speed);
            }
            if (Math.Abs(Car.Speed * Car.YawRate) > 3f)
            {
                Passengers.Scare(35f * dt);
                Complain(Cause.Swerve);
            }
            // everybody brakes at a stop; thrown forward is who loses a lot of speed in one go
            if (Car.LastAcceleration > -4.5f) shed = 0f;
            else
            {
                float before = shed;
                shed -= Car.LastAcceleration * dt;
                if (before < HardBrake && shed >= HardBrake)
                {
                    Passengers.Scare(38f);
                    Passengers.Upset(3f);
                    Complain(Cause.Brake);
                }
            }

            float oncoming = Car.X > 0.6f && Math.Cos(Car.Heading) > 0.5 ? Traffic.OncomingDistance(Car) : 999f;
            if (oncoming < 35f && Car.Speed > 1f)
            {
                Passengers.Scare(30f * dt);
                Complain(Cause.Oncoming);
            }
            // nose to nose on the lane of the others: nobody can pass until the angkot backs off
            bool standoff = oncoming < 9f && Car.Speed < 0.5f && Phase == ShiftPhase.Driving && !Car.Reverse;
            standoffFor = standoff ? standoffFor + dt : 0f;
            if (!standoff) return;
            RoadPressure = Mathx.Clamp(RoadPressure + 6f * dt, 0f, 100f);
            if (standoffFor < 7f) return;
            standoffFor = -6f;
            Passengers.Upset(5f);
            Say("\u201cMundur, Bang! Jalannya ketutup\u201d", Tone.Bad, "Pakai R, lalu kembali ke kiri");
        }

        /// <summary>One of the passengers says something, not more than one every few seconds.</summary>
        void Complain(Cause cause, bool now = false)
        {
            if (!now && time - lastWords < WordsEvery) return;
            string words = Passengers.Words(cause);
            if (words == null) return;
            lastWords = time;
            Say("\u201c" + words + "\u201d", Tone.Warn, cause == Cause.Slow || cause == Cause.Fed || cause == Cause.Ran || cause == Cause.Missed ? "Penumpang kesal" : "Penumpang takut");
        }

        void HornHeard()
        {
            int calmed = Passengers.Call(Car);
            int people = People.Honk(Car);
            HornEffect effect = Traffic.Honk(Car, Lights);
            if (effect == HornEffect.MadeWay) Say("Motor di depan memberi jalan", Tone.Good, "");
            else if (people > 0) Say("Penyeberang melihat Anda", Tone.Info, "Tetap beri mereka jalan");
            else if (effect == HornEffect.Hurried) Say("Kendaraan di depan mulai jalan", Tone.Good, "");
            else if (calmed > 0) Say("Calon penumpang melambai", Tone.Good, calmed + " orang menunggu di depan");
        }
    }
}
