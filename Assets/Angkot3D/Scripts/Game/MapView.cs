using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Angkot3D
{
    /// <summary>The round minimap: the street around the angkot with the stops and how many people wait there.</summary>
    public sealed class MapView
    {
        readonly RawImage picture;
        readonly MapPicture source;
        readonly float width, height, metres;
        readonly RectTransform player;
        readonly List<KeyValuePair<StopZone, RectTransform>> stops = new List<KeyValuePair<StopZone, RectTransform>>();
        readonly Dictionary<string, Text> counts = new Dictionary<string, Text>();

        /// <param name="metres">Metres across the width of the window.</param>
        public MapView(Transform parent, MapPicture source, RouteMap map, DpRect r, float metres)
        {
            this.source = source;
            this.metres = metres;
            width = r.W;
            height = r.H;
            RectTransform frame = UiKit.Node("Map", parent);
            UiKit.Place(frame, r);
            Image mask = frame.gameObject.AddComponent<Image>();
            mask.sprite = UiKit.Disc;
            mask.raycastTarget = false;
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            picture = UiKit.Fill("Picture", frame).gameObject.AddComponent<RawImage>();
            picture.texture = source.Texture;
            picture.raycastTarget = false;
            foreach (StopZone s in map.stops)
            {
                Image dot = UiKit.Picture(s.id, frame, UiKit.Disc, MapPicture.StopColor(s.Kind));
                Corner(dot.rectTransform, 7f);
                stops.Add(new KeyValuePair<StopZone, RectTransform>(s, dot.rectTransform));
                if (s.Kind == StopKind.Halte) counts.Add(s.id, UiKit.Label("Waiting", dot.transform, new DpRect(8f, -2f, 20f, 12f), 8f, UiKit.Citrus, true));
            }
            player = UiKit.Picture("Player", frame, UiKit.IconSprite(Icon.Left), UiKit.Ivory).rectTransform;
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
            Pt middle = shift.Car.Position;
            picture.uvRect = source.Window(middle, metres, metres * height / width);
            var projection = new MapProjection(middle, width / metres, width, height);
            Pt at = projection.ToMap(shift.Car.X, shift.Car.Z);
            player.anchoredPosition = new Vector2(at.x, at.z);
            player.localEulerAngles = new Vector3(0f, 0f, -90f - shift.Car.Heading * Mathf.Rad2Deg);
            foreach (KeyValuePair<StopZone, RectTransform> item in stops)
            {
                bool near = Mathf.Abs(item.Key.z - middle.z) < metres;
                item.Value.gameObject.SetActive(near);
                if (!near) continue;
                Pt p = projection.ToMap(item.Key.x, item.Key.z);
                item.Value.anchoredPosition = new Vector2(p.x, p.z);
                Text count;
                if (!counts.TryGetValue(item.Key.id, out count)) continue;
                int waiting = shift.Passengers.WaitingAt(item.Key.id);
                count.text = waiting > 0 ? waiting.ToString() : "";
            }
        }
    }
}
