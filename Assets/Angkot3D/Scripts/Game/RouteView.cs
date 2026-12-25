using System;
using UnityEngine;
using UnityEngine.UI;

namespace Angkot3D
{
    /// <summary>
    /// The whole route as it really winds through Bogor, north up, with numbered stops. The street in the game is
    /// straight; `shape` in route_map.json keeps the true bends.
    /// </summary>
    public sealed class RouteView
    {
        const int PixelsPerDp = 3;
        const float Margin = 13f;
        /// <summary>Height in dp for a given width, so that the map keeps its true proportions.</summary>
        public static float Height(RouteMap map, float wide)
        {
            Vector2 low, high;
            Bounds(map, out low, out high);
            return (wide - 2f * Margin) * (high.y - low.y) / (high.x - low.x) + 2f * Margin;
        }

        static void Bounds(RouteMap map, out Vector2 low, out Vector2 high)
        {
            low = new Vector2(float.MaxValue, float.MaxValue);
            high = new Vector2(float.MinValue, float.MinValue);
            foreach (ShapePoint p in map.shape)
            {
                low = Vector2.Min(low, new Vector2(p.x, p.z));
                high = Vector2.Max(high, new Vector2(p.x, p.z));
            }
        }

        readonly Texture2D texture;
        readonly Vector2 low;
        readonly float scale;

        public RouteView(Transform parent, Shift shift, DpRect r)
        {
            RouteMap map = shift.Map;
            Vector2 high;
            Bounds(map, out low, out high);
            scale = (r.W - 2f * Margin) / (high.x - low.x);
            int w = Mathf.RoundToInt(r.W * PixelsPerDp), h = Mathf.RoundToInt(r.H * PixelsPerDp);
            var pixels = new Color32[w * h];
            Color32 rest = new Color(UiKit.Ivory.r, UiKit.Ivory.g, UiKit.Ivory.b, 0.55f), driven = UiKit.Citrus;
            for (int turn = 0; turn < 2; turn++)
                for (float s = map.startZ; s < map.endZ; s += 6f)
                {
                    bool done = s <= shift.Car.Z;
                    if (done == (turn == 1)) Dot(pixels, w, h, At(map, s) * PixelsPerDp, done ? 4.6f : 3.4f, done ? driven : rest);
                }
            texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Route" };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            RectTransform frame = UiKit.Node("Route", parent);
            UiKit.Place(frame, r);
            var picture = frame.gameObject.AddComponent<RawImage>();
            picture.texture = texture;
            picture.raycastTarget = false;
            frame.gameObject.AddComponent<TextureOwner>().Texture = texture;
            int number = 0;
            foreach (StopZone stop in map.stops)
            {
                if (!stop.Boarding) continue;
                number++;
                Vector2 p = At(map, stop.z);
                Image dot = UiKit.Picture(stop.id, frame, UiKit.Disc, stop.z < shift.Car.Z ? UiKit.Citrus : UiKit.Ivory);
                UiKit.Place(dot.rectTransform, new DpRect(p.x - 6f, r.H - p.y - 6f, 12f, 12f));
                Text label = UiKit.Label("Number", dot.transform, new DpRect(0f, 0f, 12f, 12f), 7.5f, UiKit.Graphite, true, TextAnchor.MiddleCenter);
                label.text = number.ToString();
            }
            float heading;
            map.TruePlace(shift.Car.Z, out heading);
            Vector2 here = At(map, shift.Car.Z);
            Image arrow = UiKit.Picture("Player", frame, UiKit.IconSprite(Icon.Left), UiKit.Amber);
            UiKit.Place(arrow.rectTransform, new DpRect(here.x - 11f, r.H - here.y - 11f, 22f, 22f));
            arrow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            arrow.rectTransform.anchoredPosition = new Vector2(here.x, here.y - r.H);
            arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, -90f - heading * Mathf.Rad2Deg);
        }

        /// <summary>Place in dp from the lower left corner.</summary>
        Vector2 At(RouteMap map, float s)
        {
            float heading;
            Pt p = map.TruePlace(s, out heading);
            return new Vector2((p.x - low.x) * scale + Margin, (p.z - low.y) * scale + Margin);
        }

        static void Dot(Color32[] pixels, int w, int h, Vector2 at, float r, Color32 color)
        {
            for (int y = Math.Max(0, (int)(at.y - r)); y <= Math.Min(h - 1, (int)(at.y + r) + 1); y++)
                for (int x = Math.Max(0, (int)(at.x - r)); x <= Math.Min(w - 1, (int)(at.x + r) + 1); x++)
                    if ((new Vector2(x, y) - at).sqrMagnitude <= r * r) pixels[y * w + x] = color;
        }
    }
}
