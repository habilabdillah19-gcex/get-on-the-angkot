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
    /// <summary>A traffic light: stop lines at z for the route and at farZ for the other direction.</summary>
    [Serializable] public sealed class MapSignal
    {
        public string id = "";
        public float x, z, farZ, crossingZ, crossingHalf, offset;
        /// <summary>False when the light only protects people who cross.</summary>
        public bool cross;
        public bool Inside(float px, float pz) { return pz > z + 0.6f && pz < farZ - 0.6f && Math.Abs(px) < 6.4f; }
    }
    /// <summary>A place where people cross the whole road. No signal: cars have to let them pass.</summary>
    [Serializable] public sealed class Crossing { public float z, half, rate; public string signal = ""; }
    /// <summary>A real place, for the map page.</summary>
    [Serializable] public sealed class Landmark { public string id = "", label = ""; public float x, z; }
    [Serializable] public sealed class SideStreet { public string id = "", label = ""; public float z, width; public int side; }
    /// <summary>A stretch with a lower speed limit, near a school.</summary>
    [Serializable] public sealed class SlowZone { public float minZ, maxZ; public int limit; }
    /// <summary>Point of the true, winding route: s metres driven, x east and z north of the origin in metres.</summary>
    [Serializable] public sealed class ShapePoint { public float s, x, z; }

    public enum StreetKind { OneWay, Dual, TwoWay }

    /// <summary>One street of the route with its lanes, from the left kerb to the middle.</summary>
    [Serializable] public sealed class Section
    {
        public string id = "", name = "", kind = "";
        public float minZ, maxZ;
        public float[] own = new float[0], back = new float[0];
        /// <summary>How fast people drive here, 1 is normal.</summary>
        public float flow = 1f;
        StreetKind? known;
        public StreetKind Kind { get { return known ??= (StreetKind)Enum.Parse(typeof(StreetKind), kind); } }

        /// <summary>Lane the driver is in, 0 at the left kerb.</summary>
        public int Lane(float x)
        {
            int best = 0;
            for (int i = 1; i < own.Length; i++) if (Math.Abs(own[i] - x) < Math.Abs(own[best] - x)) best = i;
            return best;
        }
    }

    /// <summary>Stop line on a traffic path, with the light it obeys.</summary>
    [Serializable] public sealed class Halt { public string signal = ""; public bool cross; public float x, z; }
    [Serializable] public sealed class TrafficPath
    {
        public string id = "";
        /// <summary>1 along the route, -1 against it.</summary>
        public int way;
        /// <summary>How many paths run in the same lane where the street has three lanes in one direction.</summary>
        public int share = 1;
        public Halt[] halts = new Halt[0];
        public Pt[] points = new Pt[0];
    }

    public enum StopKind { Halte, Workshop, Restricted, Fuel, End,
        /// <summary>No stop at all: the kerb where the driver opens the door.</summary>
        Roadside }

    [Serializable] public sealed class StopZone
    {
        public string id = "", label = "", kind = "";
        public float x, z, halfX, halfZ, waitX, waitZ, queueX, queueZ;

        /// <summary>Id of a place that is not a stop.</summary>
        public const string Anywhere = "JALAN";
        public static readonly StopZone Kerb = new StopZone { id = Anywhere, label = "Pinggir jalan", kind = "Roadside" };

        StopKind? known;
        public StopKind Kind { get { return known ??= (StopKind)Enum.Parse(typeof(StopKind), kind); } }
        /// <summary>Passengers may get on or off here.</summary>
        public bool Boarding { get { return Kind == StopKind.Halte || Kind == StopKind.End; } }
        public bool Contains(float px, float pz) { return Math.Abs(px - x) <= halfX && Math.Abs(pz - z) <= halfZ; }
        public Pt Waiting(int place) { return new Pt(waitX + queueX * place * 0.95f, waitZ + queueZ * place * 0.95f); }
    }

    /// <summary>
    /// The one map: gameplay, the 3D scene, the minimap and the tests all read route_map.json (03) or route_map_07.json. The whole route is
    /// drawn as a straight road: z is the distance driven in metres, x is metres to the right of the middle. See tools/map.
    /// </summary>
    [Serializable]
    public sealed class RouteMap
    {
        public string version = "", routeId = "", name = "", direction = "", provenance = "";
        /// <summary>Names of the first and the last place, and what the driver calls out of the window.</summary>
        public string start = "", finish = "", call = "";
        /// <summary>Stops where the next section of the countdown begins, stops with more people than others, and the models of the street.</summary>
        public string[] legs = new string[0], busy = new string[0], models = new string[0];
        public Section[] sections = new Section[0];
        public ShapePoint[] shape = new ShapePoint[0];
        public MapRect[] roads = new MapRect[0], sidewalks = new MapRect[0], buildings = new MapRect[0], parks = new MapRect[0], forecourts = new MapRect[0], walls = new MapRect[0], bridges = new MapRect[0];
        /// <summary>Where the middle line is broken and the other side may be used to pass.</summary>
        public MapRect[] overtake = new MapRect[0];
        public SideStreet[] streets = new SideStreet[0];
        public StopZone[] stops = new StopZone[0];
        public Crossing[] crossings = new Crossing[0];
        public MapSignal[] signals = new MapSignal[0];
        /// <summary>Speed limit in km/h, and the stretches where it is lower.</summary>
        public int limit = 50;
        public SlowZone[] slow = new SlowZone[0];
        /// <summary>Food carts and parked motorcycles on the pavement, people walk round them.</summary>
        public Pt[] stalls = new Pt[0];
        public TrafficPath[] traffic = new TrafficPath[0];
        public Landmark[] landmarks = new Landmark[0];
        public MapRect rail = new MapRect();
        public float footbridgeZ, roadHalfWidth, startX, startZ, endZ;

        public StopZone Stop(string id) { return Find(stops, s => s.id == id, id); }
        public int LimitAt(float z)
        {
            foreach (SlowZone s in slow) if (z >= s.minZ && z <= s.maxZ) return s.limit;
            return limit;
        }
        public MapSignal Signal(string id) { return Find(signals, s => s.id == id, id); }
        public StopZone First(StopKind kind) { return Find(stops, s => s.Kind == kind, kind.ToString()); }
        public float RouteLength { get { return endZ - startZ; } }
        /// <summary>Like "8,7 km".</summary>
        public string LengthText { get { return (RouteLength / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " km"; } }

        public Section Section(float z)
        {
            foreach (Section s in sections) if (z < s.maxZ) return s;
            return sections[sections.Length - 1];
        }

        public StopZone ZoneAt(float x, float z)
        {
            foreach (StopZone s in stops) if (s.Contains(x, z)) return s;
            return null;
        }

        public bool MayOvertake(float x, float z)
        {
            foreach (MapRect r in overtake) if (r.Contains(x, z)) return true;
            return false;
        }

        /// <summary>The next traffic light on the route, or null.</summary>
        public MapSignal SignalAhead(float z, float within)
        {
            foreach (MapSignal s in signals) if (s.z > z && s.z - z < within) return s;
            return null;
        }

        /// <summary>0 at the start, 1 at the terminal at the end.</summary>
        public float Progress(float z) { return Mathx.Clamp01((z - startZ) / RouteLength); }

        /// <summary>Metres along the route to a stop, 0 inside it, or -1 when it lies behind on this one way trip.</summary>
        public float DistanceTo(string stop, float x, float z)
        {
            StopZone zone = Stop(stop);
            return zone.Contains(x, z) ? 0f : zone.z < z ? -1f : zone.z - z;
        }

        /// <summary>Where the angkot really is after s metres: metres east (x) and north (z) of the origin of the map data.</summary>
        public Pt TruePlace(float s, out float heading)
        {
            int i = 1;
            while (i < shape.Length - 1 && shape[i].s < s) i++;
            ShapePoint a = shape[i - 1], b = shape[i];
            float t = Mathx.Clamp01((s - a.s) / Math.Max(0.1f, b.s - a.s));
            heading = (float)Math.Atan2(b.x - a.x, b.z - a.z);
            return new Pt(a.x + (b.x - a.x) * t, a.z + (b.z - a.z) * t);
        }

        static T Find<T>(T[] all, Predicate<T> match, string id)
        {
            foreach (T item in all) if (match(item)) return item;
            throw new KeyNotFoundException("route_map.json has no '" + id + "'");
        }
    }
}
