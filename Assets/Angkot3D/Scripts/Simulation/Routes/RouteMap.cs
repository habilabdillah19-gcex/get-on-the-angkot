using System;
using System.Collections.Generic;

namespace Angkot3D
{
    [Serializable] public sealed class MapRect
    {
        public string id = "";
        public float minX, minZ, maxX, maxZ;
        public bool Contains(float x, float z) { return x >= minX && x <= maxX && z >= minZ && z <= maxZ; }
        public Box Box { get { return new Box(new Pt((minX + maxX) / 2f, (minZ + maxZ) / 2f), 0f, maxZ - minZ, maxX - minX); } }
    }
    [Serializable] public sealed class MapNode { public string id = ""; public float x, z; public Pt Point { get { return new Pt(x, z); } } }
    [Serializable] public sealed class MapEdge { public string from = "", to = ""; }
    [Serializable] public sealed class MapSignal { public string id = ""; public float x, z, crossingZ, crossingHalf; }
    [Serializable] public sealed class StretchPoint { public float source, z; }
    [Serializable] public sealed class TrafficPath
    {
        public string id = "", signal = "";
        public float stopX, stopZ;
        public Pt[] points = new Pt[0];
    }

    public enum StopKind { Halte, Workshop, Restricted, Fuel, End }

    [Serializable] public sealed class StopZone
    {
        public string id = "", label = "", kind = "";
        public float x, z, halfX, halfZ, waitX, waitZ, queueX, queueZ;

        public StopKind Kind { get { return (StopKind)Enum.Parse(typeof(StopKind), kind); } }
        /// <summary>Passengers may get on or off here.</summary>
        public bool Boarding { get { return Kind == StopKind.Halte || Kind == StopKind.End; } }
        public bool Contains(float px, float pz) { return Math.Abs(px - x) <= halfX && Math.Abs(pz - z) <= halfZ; }
        public Pt Waiting(int place) { return new Pt(waitX + queueX * place * 0.95f, waitZ + queueZ * place * 0.95f); }
    }

    /// <summary>
    /// The one map: gameplay, the 3D scene, the minimap and the tests all read route_map.json.
    /// Metres in Unity XZ, illustrative geometry, not GPS.
    /// </summary>
    [Serializable]
    public sealed class RouteMap
    {
        public string version = "", routeId = "", name = "", direction = "", provenance = "";
        public StretchPoint[] stretch = new StretchPoint[0];
        public MapRect[] roads = new MapRect[0], sidewalks = new MapRect[0], buildings = new MapRect[0], parks = new MapRect[0], forecourts = new MapRect[0], walls = new MapRect[0];
        public StopZone[] stops = new StopZone[0];
        public MapNode[] nodes = new MapNode[0];
        public MapEdge[] edges = new MapEdge[0];
        public string[] routeOrder = new string[0];
        public MapSignal[] signals = new MapSignal[0];
        public TrafficPath[] traffic = new TrafficPath[0];
        public MapRect junction = new MapRect();
        public float[] laneCentres = new float[0];
        public float roadHalfWidth;
        public MapNode start = new MapNode();

        public StopZone Stop(string id) { return Find(stops, s => s.id == id, id); }
        public MapNode Node(string id) { return Find(nodes, n => n.id == id, id); }
        public MapRect Road(string id) { return Find(roads, r => r.id == id, id); }
        public MapSignal Signal(string id) { return Find(signals, s => s.id == id, id); }

        public StopZone ZoneAt(float x, float z)
        {
            foreach (StopZone s in stops) if (s.Contains(x, z)) return s;
            return null;
        }

        static T Find<T>(T[] all, Predicate<T> match, string id)
        {
            foreach (T item in all) if (match(item)) return item;
            throw new KeyNotFoundException("route_map.json has no '" + id + "'");
        }

        /// <summary>Handover Y to scene Z.</summary>
        public float FromHandoverY(float y)
        {
            for (int i = 1; i < stretch.Length; i++)
                if (y <= stretch[i].source)
                {
                    StretchPoint a = stretch[i - 1], b = stretch[i];
                    return a.z + (y - a.source) * (b.z - a.z) / (b.source - a.source);
                }
            StretchPoint last = stretch[stretch.Length - 1];
            return last.z + y - last.source;
        }
    }

    /// <summary>Road network distances and progress along the player's route.</summary>
    public sealed class RouteGraph
    {
        readonly RouteMap map;
        readonly Dictionary<string, List<KeyValuePair<string, float>>> links = new Dictionary<string, List<KeyValuePair<string, float>>>();
        public Polyline Route { get; }

        public RouteGraph(RouteMap map)
        {
            this.map = map;
            foreach (MapNode n in map.nodes) links.Add(n.id, new List<KeyValuePair<string, float>>());
            foreach (MapEdge e in map.edges)
                links[e.from].Add(new KeyValuePair<string, float>(e.to, (map.Node(e.to).Point - map.Node(e.from).Point).Length));
            Route = new Polyline(Array.ConvertAll(map.routeOrder, id => map.Node(id).Point));
        }

        public float Progress(float x, float z)
        {
            float side;
            return Route.Project(new Pt(x, z), out side);
        }

        /// <summary>0 at the start, 1 at the end of the segment.</summary>
        public float NodeProgress(string id)
        {
            MapNode n = map.Node(id);
            return Progress(n.x, n.z) / Route.Length;
        }

        /// <summary>Metres along one-way roads to a node, or -1 when it can no longer be reached.</summary>
        public float DistanceTo(string target, float x, float z)
        {
            StopZone zone = Array.Find(map.stops, s => s.id == target);
            if (zone != null && zone.Contains(x, z)) return 0f;
            // Snap to the nearest road piece, then follow the network from its far end.
            var here = new Pt(x, z);
            float nearest = float.MaxValue, best = -1f;
            foreach (MapEdge e in map.edges)
            {
                Pt a = map.Node(e.from).Point, d = map.Node(e.to).Point - a;
                float length = d.Length, t = Mathx.Clamp((here - a).Dot(d) / length, 0f, length);
                float off = (here - a - d * (t / length)).Length;
                if (off >= nearest - 0.01f) continue;
                nearest = off;
                float rest = Shortest(e.to, target);
                best = rest < 0f ? -1f : length - t + rest;
            }
            return best;
        }

        float Shortest(string from, string to)
        {
            var cost = new Dictionary<string, float> { { from, 0f } };
            var open = new List<string> { from };
            while (open.Count > 0)
            {
                open.Sort((a, b) => cost[a].CompareTo(cost[b]));
                string id = open[0];
                open.RemoveAt(0);
                if (id == to) return cost[id];
                foreach (KeyValuePair<string, float> link in links[id])
                {
                    float c = cost[id] + link.Value, old;
                    if (cost.TryGetValue(link.Key, out old) && old <= c) continue;
                    cost[link.Key] = c;
                    if (!open.Contains(link.Key)) open.Add(link.Key);
                }
            }
            return -1f;
        }
    }
}
