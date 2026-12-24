using System;
using System.Collections.Generic;
using UnityEngine;

namespace Angkot3D
{
    /// <summary>Shows the traffic of the shift with pooled prefabs.</summary>
    public sealed class TrafficView : MonoBehaviour
    {
        [Serializable]
        public sealed class Model
        {
            public CarKind kind;
            public TrafficBody[] prefabs = new TrafficBody[0];
        }

        public Model[] models = new Model[0];
        readonly Dictionary<string, TrafficBody> shown = new Dictionary<string, TrafficBody>();
        readonly Dictionary<string, TrafficBody> source = new Dictionary<string, TrafficBody>();
        readonly Dictionary<TrafficBody, Stack<TrafficBody>> free = new Dictionary<TrafficBody, Stack<TrafficBody>>();
        readonly HashSet<string> alive = new HashSet<string>();
        readonly List<string> gone = new List<string>();

        public int Shown { get { return shown.Count; } }

        /// <summary>Call from FixedUpdate, after the rules step.</summary>
        public void Sync(Traffic traffic)
        {
            alive.Clear();
            foreach (TrafficCar car in traffic.Cars)
            {
                alive.Add(car.Id);
                TrafficBody body;
                if (shown.TryGetValue(car.Id, out body)) body.Move(car);
                else Add(car);
            }
            gone.Clear();
            foreach (string id in shown.Keys)
                if (!alive.Contains(id)) gone.Add(id);
            foreach (string id in gone)
            {
                shown[id].gameObject.SetActive(false);
                free[source[id]].Push(shown[id]);
                shown.Remove(id);
                source.Remove(id);
            }
        }

        void Add(TrafficCar car)
        {
            TrafficBody prefab = Pick(car);
            Stack<TrafficBody> pool;
            if (!free.TryGetValue(prefab, out pool)) free.Add(prefab, pool = new Stack<TrafficBody>());
            TrafficBody body = pool.Count > 0 ? pool.Pop() : Instantiate(prefab, transform);
            body.Appear(car);
            shown.Add(car.Id, body);
            source.Add(car.Id, prefab);
        }

        TrafficBody Pick(TrafficCar car)
        {
            foreach (Model m in models)
                if (m.kind == car.Kind) return m.prefabs[(car.Id.GetHashCode() & 0x7fffffff) % m.prefabs.Length];
            throw new InvalidOperationException("No model for " + car.Kind);
        }
    }
}
