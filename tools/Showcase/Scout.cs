using System;
using System.IO;
using System.Linq;
using Angkot3D;
using Angkot3D.Tests;

/// <summary>Plays the trip without pictures and lists what happens when: dotnet run -- seed level out.txt route [roadside]</summary>
static class Scout
{
    static void Main(string[] a)
    {
        uint seed = uint.Parse(a[0]);
        int level = int.Parse(a[1]);
        string route = a[3];
        Shift s = Director.Begin(Fixture.Rules(), Fixture.Map(route), Fixture.Stations(route), Fixture.Holidays(), seed, level);
        var layout = new HudLayout(750f);
        var d = new Director(s, layout, new TouchRouter(layout), roadside: a.Length > 4);
        string rain = s.Trip.rainFrom == null ? "dry" : string.Join(" ", s.Trip.rainFrom.Select((f, i) => f.ToString("0") + "-" + s.Trip.rainTo[i].ToString("0")));
        using (var log = new StreamWriter(a[2]))
        {
            string act = "", said = "";
            float next = 0f;
            for (int i = 0; i < 180000 && s.Phase != ShiftPhase.RitDone && s.Phase != ShiftPhase.Towed && s.Phase != ShiftPhase.Incident; i++)
            {
                HeadlessPhysics.Step(s, d.Step());
                ShiftEvent e;
                while (s.TryNextEvent(out e)) log.WriteLine(d.Time.ToString("0.0") + " z" + s.Car.Z.ToString("0") + "  SAY " + e.Text + " | " + e.Detail);
                if (d.Act != act) log.WriteLine(d.Time.ToString("0.0") + " z" + s.Car.Z.ToString("0") + "  ACT " + (act = d.Act));
                if (d.Time < next) continue;
                next += 1f;
                float person = s.People.OccupiedAhead(s.Car.Z);
                said = string.Join(" ", s.Traffic.Cars.Where(c => c.Path.way > 0 && Math.Abs(c.Z - s.Car.Z) < 14f).OrderBy(c => -c.Z).Select(c => c.Kind.ToString().Substring(0, 3) + (c.Rival ? "*" : "") + (c.Z - s.Car.Z).ToString("+0;-0")));
                log.WriteLine(d.Time.ToString("0") + " z" + s.Car.Z.ToString("0") + " x" + s.Car.X.ToString("0.0") + " " + s.Car.Kmh.ToString("0") + "km/h " + s.Clock.Text + " night" + s.Clock.Night.ToString("0.00") + " left" + s.TimeLeft.ToString("0") + (s.DoorOpen ? " DOOR" : "") + (s.Zone == null ? "" : " " + s.Zone.id) + (person < 25f ? " PERSON" + person.ToString("0") : "") + " on" + s.Passengers.OnBoard + " mine" + s.Taken + "/" + s.RivalTaken + (s.Demand.Weather == Weather.Rain ? " RAIN" : "") + " | " + said);
            }
        }
        Console.WriteLine("seed " + seed + " " + s.Phase + " z" + s.Car.Z.ToString("0") + " min" + (d.Time / 60f).ToString("0.0") + " left" + (s.TimeLeft / 60f).ToString("0.0") + " rain " + rain + " mine" + s.Taken + "/" + s.RivalTaken + " hits" + s.Damage.Collisions + " award " + (s.Award == null ? "-" : s.Award.Points + " " + s.Award.Title));
    }
}
