using System.Collections.Generic;
using UnityEngine;

namespace Angkot3D
{
    /// <summary>Passengers and pedestrians of the shift, pooled per look.</summary>
    public sealed class PeopleView : MonoBehaviour
    {
        const float Pavement = 0.16f;
        public PersonView[] looks = new PersonView[0];
        public PersonView officer, driver;
        public AngkotView angkot;
        readonly Dictionary<string, PersonView> shown = new Dictionary<string, PersonView>();
        readonly Dictionary<string, int> look = new Dictionary<string, int>();
        Stack<PersonView>[] free;
        readonly HashSet<string> alive = new HashSet<string>();
        readonly List<string> gone = new List<string>();
        PersonView guard, walker;
        RouteMap map;

        public int Shown { get { return shown.Count; } }

        public void Use(RouteMap m)
        {
            map = m;
            free = new Stack<PersonView>[looks.Length];
            for (int i = 0; i < free.Length; i++) free[i] = new Stack<PersonView>();
        }

        public void Sync(Shift shift)
        {
            alive.Clear();
            foreach (Pedestrian p in shift.People.People)
                Get(p.Id, p.Look, true, p.X, p.Z, p.Heading).Stand(Ground(p.X, p.Z), p.Heading, false, p.Hand);
            foreach (Pedestrian p in shift.People.Left)
                Get(p.Id, p.Look, false, p.X, p.Z, p.Heading).Stand(Ground(p.X, p.Z), p.Heading, false);
            foreach (Pedestrian p in shift.Strollers.People)
                Get(p.Id, p.Look, false, p.X, p.Z, p.Heading).Stand(Ground(p.X, p.Z), p.Heading, false);
            foreach (Passenger p in shift.Passengers.All)
            {
                if (p.state == PassengerState.Completed || p.state == PassengerState.Abandoned) continue;
                PersonView person = Get(p.id, p.look, false, p.x, p.z, p.heading);
                if (p.Inside) person.Seat(angkot.Seat(p.seatIndex).position, angkot.model.rotation * Facing(p.seatIndex), p.Feeling);
                else person.Stand(Ground(p.x, p.z), p.heading, p.state == PassengerState.Hailing);
            }
            Driver(shift);
            Patrol patrol = shift.Patrol;
            if (guard == null)
            {
                guard = Instantiate(officer, transform);
                guard.transform.SetPositionAndRotation(Ground(patrol.X, patrol.Z), Quaternion.Euler(0f, patrol.Heading * Mathf.Rad2Deg, 0f));
                guard.Appear("Satpol PP", false);
            }
            guard.Stand(Ground(patrol.X, patrol.Z), patrol.Heading, patrol.State == PatrolState.Ordering);
            gone.Clear();
            foreach (string id in shown.Keys)
                if (!alive.Contains(id)) gone.Add(id);
            foreach (string id in gone)
            {
                shown[id].gameObject.SetActive(false);
                free[look[id]].Push(shown[id]);
                shown.Remove(id);
                look.Remove(id);
            }
        }

        /// <summary>The driver out on the street, on the way to somebody or with them.</summary>
        void Driver(Shift shift)
        {
            bool there = walker != null && walker.gameObject.activeSelf;
            if (!shift.DriverOut)
            {
                if (there) walker.gameObject.SetActive(false);
                return;
            }
            Encounter e = shift.Encounter;
            if (walker == null) walker = Instantiate(driver, transform);
            if (!there)
            {
                walker.transform.SetPositionAndRotation(Ground(e.X, e.Z), Quaternion.Euler(0f, e.Heading * Mathf.Rad2Deg, 0f));
                walker.Appear("Sopir", false);
            }
            walker.Stand(Ground(e.X, e.Z), e.Heading, false, false, e.Fault && !e.Moving);
        }

        /// <summary>Seat 1 looks forward, the two benches face the aisle.</summary>
        static Quaternion Facing(int seat) { return Quaternion.Euler(0f, seat == 0 ? 0f : seat <= 5 ? -90f : 90f, 0f); }

        PersonView Get(string id, int wanted, bool collides, float x, float z, float heading)
        {
            alive.Add(id);
            PersonView person;
            if (shown.TryGetValue(id, out person)) return person;
            int k = (wanted & 0x7fffffff) % looks.Length;
            person = free[k].Count > 0 ? free[k].Pop() : Instantiate(looks[k], transform);
            person.transform.SetPositionAndRotation(Ground(x, z), Quaternion.Euler(0f, heading * Mathf.Rad2Deg, 0f));
            person.Appear(id, collides);
            shown.Add(id, person);
            look.Add(id, k);
            return person;
        }

        Vector3 Ground(float x, float z)
        {
            bool road = Mathf.Abs(x) < map.roadHalfWidth;
            if (!road) foreach (MapRect r in map.roads) road |= r.Contains(x, z);
            foreach (MapRect r in map.forecourts) road |= r.Contains(x, z);
            return new Vector3(x, road ? 0f : Pavement, z);
        }
    }
}
