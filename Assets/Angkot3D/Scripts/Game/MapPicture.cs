using UnityEngine;

namespace Angkot3D
{
    /// <summary>Draws route_map.json into a texture once. Minimap and full map are windows into this picture.</summary>
    public sealed class MapPicture
    {
        const float Margin = 40f;
        const int PixelsPerMetre = 4;
        public readonly Texture2D Texture;
        readonly Pt origin;
        readonly int width, height;

        static readonly Color32 Land = new Color32(0x24, 0x26, 0x27, 200), Road = new Color32(0x9A, 0x9C, 0x98, 255), Walk = new Color32(0x4A, 0x4D, 0x4D, 235), House = new Color32(0x5E, 0x5B, 0x55, 240),
            Park = new Color32(0x3C, 0x62, 0x3E, 240), Fuel = new Color32(0x86, 0x72, 0x3C, 255);

        public MapPicture(RouteMap map)
        {
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            foreach (MapRect r in map.roads)
            {
                x0 = Mathf.Min(x0, r.minX);
                z0 = Mathf.Min(z0, r.minZ);
                x1 = Mathf.Max(x1, r.maxX);
                z1 = Mathf.Max(z1, r.maxZ);
            }
            origin = new Pt(x0 - Margin, z0 - Margin);
            width = Mathf.RoundToInt((x1 - x0 + 2f * Margin) * PixelsPerMetre);
            height = Mathf.RoundToInt((z1 - z0 + 2f * Margin) * PixelsPerMetre);
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Land;
            foreach (MapRect r in map.parks) Fill(pixels, r, Park);
            foreach (MapRect r in map.sidewalks) Fill(pixels, r, Walk);
            foreach (MapRect r in map.buildings) Fill(pixels, r, House);
            foreach (MapRect r in map.roads) Fill(pixels, r, Road);
            foreach (MapRect r in map.forecourts) Fill(pixels, r, Fuel);
            foreach (StopZone s in map.stops)
                Fill(pixels, new MapRect { minX = s.x - s.halfX - 0.8f, maxX = s.x + s.halfX + 0.8f, minZ = s.z - s.halfZ, maxZ = s.z + s.halfZ }, StopColor(s.Kind));
            Texture = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = "Map", wrapMode = TextureWrapMode.Clamp };
            Texture.SetPixels32(pixels);
            Texture.Apply(true, true);
        }

        public static Color StopColor(StopKind kind)
        {
            return kind == StopKind.Restricted ? UiKit.Red : kind == StopKind.Fuel ? UiKit.Amber : kind == StopKind.Workshop ? UiKit.Ivory : UiKit.Citrus;
        }

        void Fill(Color32[] pixels, MapRect r, Color32 color)
        {
            int x0 = Mathf.Clamp(Mathf.RoundToInt((r.minX - origin.x) * PixelsPerMetre), 0, width), x1 = Mathf.Clamp(Mathf.RoundToInt((r.maxX - origin.x) * PixelsPerMetre), 0, width);
            int y0 = Mathf.Clamp(Mathf.RoundToInt((r.minZ - origin.z) * PixelsPerMetre), 0, height), y1 = Mathf.Clamp(Mathf.RoundToInt((r.maxZ - origin.z) * PixelsPerMetre), 0, height);
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++) pixels[y * width + x] = color;
        }

        /// <summary>Part of the texture that shows the given metres around a point.</summary>
        public Rect Window(Pt center, float metresWide, float metresHigh)
        {
            float w = width / (float)PixelsPerMetre, h = height / (float)PixelsPerMetre;
            return new Rect((center.x - origin.x - metresWide / 2f) / w, (center.z - origin.z - metresHigh / 2f) / h, metresWide / w, metresHigh / h);
        }
    }
}
