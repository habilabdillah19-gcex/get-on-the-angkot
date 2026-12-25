using UnityEngine;

namespace Angkot3D
{
    /// <summary>
    /// Draws the part of route_map.json around the angkot. The route is 9 km long, so the picture holds only
    /// a stretch of it and is drawn again when the angkot comes near its end.
    /// </summary>
    public sealed class MapPicture
    {
        const float HalfWide = 62f, HalfLong = 150f, Reach = 90f;
        const int PixelsPerMetre = 3, Width = (int)(HalfWide * 2f) * PixelsPerMetre, Height = (int)(HalfLong * 2f) * PixelsPerMetre;
        public readonly Texture2D Texture;
        readonly RouteMap map;
        readonly Color32[] pixels = new Color32[Width * Height];
        float middle = float.NaN;

        static readonly Color32 Land = new Color32(0x24, 0x26, 0x27, 200), Road = new Color32(0x9A, 0x9C, 0x98, 255), Walk = new Color32(0x4A, 0x4D, 0x4D, 235), House = new Color32(0x5E, 0x5B, 0x55, 240),
            Park = new Color32(0x3C, 0x62, 0x3E, 240), Fuel = new Color32(0x86, 0x72, 0x3C, 255), River = new Color32(0x2F, 0x5B, 0x6E, 255);

        public MapPicture(RouteMap map)
        {
            this.map = map;
            Texture = new Texture2D(Width, Height, TextureFormat.RGBA32, true) { name = "Map", wrapMode = TextureWrapMode.Clamp };
        }

        void Draw(float z)
        {
            middle = z;
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Land;
            foreach (MapRect r in map.parks) Fill(r, Park);
            foreach (MapRect r in map.sidewalks) Fill(r, Walk);
            foreach (MapRect r in map.buildings) Fill(r, House);
            foreach (MapRect r in map.bridges) Fill(new MapRect { minX = -HalfWide, maxX = HalfWide, minZ = r.minZ + 2f, maxZ = r.maxZ - 2f }, River);
            foreach (MapRect r in map.roads) Fill(r, Road);
            foreach (MapRect r in map.forecourts) Fill(r, Fuel);
            foreach (StopZone s in map.stops)
                Fill(new MapRect { minX = s.x - s.halfX - 0.8f, maxX = s.x + s.halfX + 0.8f, minZ = s.z - s.halfZ, maxZ = s.z + s.halfZ }, StopColor(s.Kind));
            Texture.SetPixels32(pixels);
            Texture.Apply(true);
        }

        public static Color StopColor(StopKind kind)
        {
            return kind == StopKind.Restricted ? UiKit.Red : kind == StopKind.Fuel ? UiKit.Amber : kind == StopKind.Workshop ? UiKit.Ivory : UiKit.Citrus;
        }

        static int Pixel(float metres, int size) { return Mathf.Clamp(Mathf.RoundToInt(metres * PixelsPerMetre), 0, size); }

        void Fill(MapRect r, Color32 color)
        {
            if (r.maxZ < middle - HalfLong || r.minZ > middle + HalfLong) return;
            int x0 = Pixel(r.minX + HalfWide, Width), x1 = Pixel(r.maxX + HalfWide, Width), y0 = Pixel(r.minZ - middle + HalfLong, Height), y1 = Pixel(r.maxZ - middle + HalfLong, Height);
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++) pixels[y * Width + x] = color;
        }

        /// <summary>Part of the texture that shows the given metres around a point.</summary>
        public Rect Window(Pt center, float metresWide, float metresHigh)
        {
            if (!(Mathf.Abs(center.z - middle) < Reach)) Draw(center.z);
            const float w = HalfWide * 2f, h = HalfLong * 2f;
            return new Rect((center.x + HalfWide - metresWide / 2f) / w, (center.z - middle + HalfLong - metresHigh / 2f) / h, metresWide / w, metresHigh / h);
        }
    }
}
