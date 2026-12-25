using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Angkot3D
{
    /// <summary>A map window with markers. The round minimap and the full map are two instances of this.</summary>
    public sealed class MapView
    {
        readonly RawImage picture;
        readonly MapPicture source;
        readonly float width, height, metres;
        readonly bool follow, names;
        readonly RectTransform player;
        readonly List<KeyValuePair<StopZone, RectTransform>> stops = new List<KeyValuePair<StopZone, RectTransform>>();
        readonly List<KeyValuePair<Landmark, RectTransform>> marks = new List<KeyValuePair<Landmark, RectTransform>>();
        readonly Dictionary<string, Text> counts = new Dictionary<string, Text>();
        readonly Pt center;

        /// <param name="metres">Metres across the width of the window.</param>
        public MapView(Transform parent, MapPicture source, RouteMap map, DpRect r, float metres, bool round, bool follow, Pt center)
        {
            this.source = source;
            this.metres = metres;
            this.follow = follow;
            this.center = center;
            width = r.W;
            height = r.H;
            names = !round;
            RectTransform frame = UiKit.Node("Map", parent);
            UiKit.Place(frame, r);
            if (round)
            {
                Image mask = frame.gameObject.AddComponent<Image>();
                mask.sprite = UiKit.Disc;
                mask.raycastTarget = false;
                frame.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            }
            else frame.gameObject.AddComponent<RectMask2D>();
            picture = UiKit.Fill("Picture", frame).gameObject.AddComponent<RawImage>();
            picture.texture = source.Texture;
            picture.raycastTarget = false;
            foreach (StopZone s in map.stops)
            {
                Image dot = UiKit.Picture(s.id, frame, UiKit.Disc, MapPicture.StopColor(s.Kind));
                Corner(dot.rectTransform, round ? 7f : 8f);
                stops.Add(new KeyValuePair<StopZone, RectTransform>(s, dot.rectTransform));
                if (s.Kind == StopKind.Halte)
                    counts.Add(s.id, UiKit.Label("Waiting", dot.transform, new DpRect(round ? 8f : 13f, round ? -2f : -2f, 20f, 12f), 8f, UiKit.Citrus, true));
                if (names) UiKit.Label("Name", dot.transform, new DpRect(s.x > 20f ? -60f : 16f, s.x > 20f ? 14f : -2f, 170f, 11f), 8f, MapPicture.StopColor(s.Kind)).text = s.label;
            }
            if (names)
                foreach (Landmark mark in map.landmarks)
                {
                    bool left = mark.x < 0f;
                    Text label = UiKit.Label("Landmark", frame, new DpRect(0f, 0f, 120f, 12f), 8f, UiKit.Ivory, !mark.label.StartsWith("Jl."), left ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
                    label.text = mark.label;
                    label.rectTransform.anchorMin = label.rectTransform.anchorMax = Vector2.zero;
                    label.rectTransform.pivot = new Vector2(left ? 1f : 0f, 0.5f);
                    marks.Add(new KeyValuePair<Landmark, RectTransform>(mark, label.rectTransform));
                }
            Image arrow = UiKit.Picture("Player", frame, UiKit.IconSprite(Icon.Left), UiKit.Ivory);
            player = arrow.rectTransform;
            Corner(player, 18f);
        }

        static void Corner(RectTransform r, float size)
        {
            r.anchorMin = r.anchorMax = Vector2.zero;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(size, size);
        }

        public void Refresh(Shift shift)
        {
            Pt middle = follow ? shift.Car.Position : center;
            picture.uvRect = source.Window(middle, metres, metres * height / width);
            var projection = new MapProjection(middle, width / metres, width, height);
            Pt at = projection.ToMap(shift.Car.X, shift.Car.Z);
            player.anchoredPosition = new Vector2(at.x, at.z);
            player.localEulerAngles = new Vector3(0f, 0f, -90f - shift.Car.Heading * Mathf.Rad2Deg);
            foreach (KeyValuePair<Landmark, RectTransform> mark in marks)
            {
                Pt p = projection.ToMap(mark.Key.x, mark.Key.z);
                mark.Value.anchoredPosition = new Vector2(p.x, p.z);
            }
            foreach (KeyValuePair<StopZone, RectTransform> item in stops)
            {
                Pt p = projection.ToMap(item.Key.x, item.Key.z);
                item.Value.anchoredPosition = new Vector2(p.x, p.z);
                Text count;
                if (!counts.TryGetValue(item.Key.id, out count)) continue;
                int waiting = shift.Passengers.WaitingAt(item.Key.id);
                count.text = names ? waiting + " menunggu" : waiting > 0 ? waiting.ToString() : "";
                if (names) count.rectTransform.anchoredPosition = new Vector2(16f, -8f);
            }
        }
    }
}
