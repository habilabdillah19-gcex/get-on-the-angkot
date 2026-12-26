using System.Collections.Generic;
using Godot;

namespace Angkot3D
{
    /// <summary>The round minimap with the street around the angkot, and the whole route as it really winds through Bogor.</summary>
    public sealed class MapPicture
    {
        const int Corners = 48;
        /// <summary>Metres across the window.</summary>
        const float Metres = 92f, Margin = 13f;
        static readonly Color Land = new Color("242627C8"), Road = new Color("9A9C98"), Walk = new Color("4A4D4DEB"), House = new Color("5E5B55F0"), Park = new Color("3C623EF0"), Fuel = new Color("86723C"), River = new Color("2F5B6E");

        readonly RouteMap map;
        readonly List<Vector2> shape = new List<Vector2>(), next = new List<Vector2>();
        readonly Vector2[] rim = new Vector2[Corners];
        readonly Vector2 low, high;

        public MapPicture(RouteMap map)
        {
            this.map = map;
            low = new Vector2(float.MaxValue, float.MaxValue);
            high = -low;
            foreach (ShapePoint p in map.shape)
            {
                low = low.Min(new Vector2(p.x, p.z));
                high = high.Max(new Vector2(p.x, p.z));
            }
        }

        public static Color StopColor(StopKind kind) { return kind == StopKind.Restricted ? Pen.Red : kind == StopKind.Fuel ? Pen.Amber : kind == StopKind.Workshop ? Pen.Ivory : Pen.Citrus; }

        // ------------------------------------------------------------ round window

        public void Window(Pen pen, Shift shift, DpRect r)
        {
            float radius = r.W / 2f, scale = r.W / Metres;
            Pt middle = shift.Car.Position;
            for (int i = 0; i < Corners; i++) rim[i] = Vector2.FromAngle(Mathf.Tau * i / Corners) * radius;
            var center = new Vector2(r.CenterX, r.CenterY);
            void Fill(MapRect m, Color color) { Clipped(pen, center, new Rect2((m.minX - middle.x) * scale, (middle.z - m.maxZ) * scale, (m.maxX - m.minX) * scale, (m.maxZ - m.minZ) * scale), radius, color); }
            void All(MapRect[] rects, Color color) { foreach (MapRect m in rects) if (m.maxZ > middle.z - Metres && m.minZ < middle.z + Metres) Fill(m, color); }

            pen.Disc(center.X, center.Y, radius, Land);
            All(map.parks, Park);
            All(map.sidewalks, Walk);
            All(map.buildings, House);
            foreach (MapRect b in map.bridges) if (b.maxZ > middle.z - Metres && b.minZ < middle.z + Metres) Fill(new MapRect { minX = -80f, maxX = 80f, minZ = b.minZ + 2f, maxZ = b.maxZ - 2f }, River);
            All(map.roads, Road);
            All(map.forecourts, Fuel);
            foreach (StopZone s in map.stops)
                if (Mathf.Abs(s.z - middle.z) < Metres) Fill(new MapRect { minX = s.x - s.halfX - 0.8f, maxX = s.x + s.halfX + 0.8f, minZ = s.z - s.halfZ, maxZ = s.z + s.halfZ }, StopColor(s.Kind));
            foreach (StopZone s in map.stops)
            {
                Vector2 at = center + new Vector2(s.x - middle.x, middle.z - s.z) * scale;
                if (at.DistanceTo(center) > radius - 4f) continue;
                pen.Disc(at.X, at.Y, 3.5f, StopColor(s.Kind));
                int waiting = s.Kind == StopKind.Halte ? shift.Passengers.WaitingAt(s.id) : 0;
                if (waiting > 0) pen.Text(waiting.ToString(), at.X + 5f, at.Y - 6f, 8f, Pen.Citrus, true);
            }
            pen.Picture(Icon.Left, center.X, center.Y, 18f, Pen.Ivory, 90f + Mathf.RadToDeg(shift.Car.Heading));
            pen.Ring(center.X, center.Y, radius, Pen.Fade(Pen.Ivory, 0.6f), 1f);
        }

        /// <summary>The part of a rectangle inside the round window.</summary>
        void Clipped(Pen pen, Vector2 center, Rect2 box, float radius, Color color)
        {
            shape.Clear();
            shape.AddRange(rim);
            Cut(0, box.Position.X, 1f);
            Cut(0, box.End.X, -1f);
            Cut(1, box.Position.Y, 1f);
            Cut(1, box.End.Y, -1f);
            if (shape.Count < 3) return;
            float area = 0f;
            for (int i = 0; i < shape.Count; i++) area += shape[i].Cross(shape[(i + 1) % shape.Count]);
            if (Mathf.Abs(area) < 0.4f) return;
            Vector2[] points = shape.ToArray();
            for (int i = 0; i < points.Length; i++) points[i] += center;
            pen.Polygon(points, color);
        }

        void Cut(int axis, float limit, float side)
        {
            next.Clear();
            for (int i = 0; i < shape.Count; i++)
            {
                Vector2 a = shape[i], b = shape[(i + 1) % shape.Count];
                float da = (a[axis] - limit) * side, db = (b[axis] - limit) * side;
                if (da >= 0f) next.Add(a);
                if (da > 0f != db > 0f && da != db) next.Add(a.Lerp(b, da / (da - db)));
            }
            shape.Clear();
            // corners on the same spot would confuse the triangles
            foreach (Vector2 p in next) if (shape.Count == 0 || shape[shape.Count - 1].DistanceSquaredTo(p) > 0.0004f) shape.Add(p);
            if (shape.Count > 1 && shape[0].DistanceSquaredTo(shape[shape.Count - 1]) < 0.0004f) shape.RemoveAt(shape.Count - 1);
        }

        // ------------------------------------------------------------ whole route

        /// <summary>Height in dp for a given width, so that the map keeps its true proportions.</summary>
        public float RouteHeight(float wide) { return (wide - 2f * Margin) * (high.Y - low.Y) / (high.X - low.X) + 2f * Margin; }

        /// <summary>North is up. The street in the game is straight; `shape` in route_map.json keeps the true bends.</summary>
        public void Route(Pen pen, Shift shift, DpRect r)
        {
            float scale = (r.W - 2f * Margin) / (high.X - low.X), heading;
            Vector2 At(float s)
            {
                Pt p = map.TruePlace(s, out heading);
                return new Vector2(r.X + (p.x - low.X) * scale + Margin, r.Y + r.H - (p.z - low.Y) * scale - Margin);
            }
            Vector2[] Way(float a, float b)
            {
                var points = new List<Vector2>();
                for (float s = a; s < b; s += 12f) points.Add(At(s));
                points.Add(At(b));
                return points.ToArray();
            }
            float here = Mathf.Clamp(shift.Car.Z, map.startZ, map.endZ);
            if (here < map.endZ - 1f) pen.Line(Way(here, map.endZ), Pen.Fade(Pen.Ivory, 0.55f), 2.3f);
            if (here > map.startZ + 1f) pen.Line(Way(map.startZ, here), Pen.Citrus, 3.1f);
            int number = 0;
            foreach (StopZone stop in map.stops)
            {
                if (!stop.Boarding) continue;
                number++;
                Vector2 p = At(stop.z);
                pen.Disc(p.X, p.Y, 6f, stop.z < shift.Car.Z ? Pen.Citrus : Pen.Ivory);
                pen.Text(number.ToString(), p.X - 6f, p.Y - 5.2f, 7.5f, Pen.Graphite, true, Align.Center, 12f);
            }
            Vector2 me = At(here);
            pen.Picture(Icon.Left, me.X, me.Y, 22f, Pen.Amber, 90f + Mathf.RadToDeg(heading));
        }
    }
}
