using System;
using UnityEngine;
using UnityEngine.UI;

namespace Angkot3D
{
    /// <summary>Order of the cells in Icons.png.</summary>
    public enum Icon { Steer, Gas, Brake, Horn, Left, Right, Mirror, Camera, Pause, Door, Engine, Reverse, Inspect, Fuel, Wrench, Flag, Walk, Sorry, Pay, Refuse, Happy, Calm, Scared, Angry, Go }

    /// <summary>Palette of the handover and small builders. Sizes are dp; text floats without panel or outline.</summary>
    public static class UiKit
    {
        public static readonly Color Graphite = new Color32(0x11, 0x13, 0x15, 255), Charcoal = new Color32(0x24, 0x26, 0x27, 255), Ivory = new Color32(0xFB, 0xF7, 0xE5, 255),
            Citrus = new Color32(0xC2, 0xEB, 0x5D, 255), Amber = new Color32(0xFF, 0xD0, 0x64, 255), Red = new Color32(0xFF, 0x6B, 0x5D, 255);

        const int DiscSize = 256;
        static Sprite disc, ring, shade;
        static Sprite[] icons;
        static Font normal, heavy;

        public static Sprite Disc { get { return disc != null ? disc : disc = Circle(false); } }
        public static Sprite Ring { get { return ring != null ? ring : ring = Circle(true); } }
        static Font Normal { get { return normal != null ? normal : normal = Resources.Load<Font>("Angkot3D/Fonts/Manrope-SemiBold"); } }
        static Font Heavy { get { return heavy != null ? heavy : heavy = Resources.Load<Font>("Angkot3D/Fonts/Manrope-ExtraBold"); } }

        public static Color ToneColor(Tone tone) { return tone == Tone.Good ? Citrus : tone == Tone.Warn ? Amber : tone == Tone.Bad ? Red : Ivory; }

        public static Sprite IconSprite(Icon icon)
        {
            if (icons == null || icons[0] == null)
            {
                var sheet = Resources.Load<Texture2D>("Angkot3D/UI/Icons");
                int cell = sheet.width / 4;
                icons = new Sprite[Enum.GetValues(typeof(Icon)).Length];
                for (int i = 0; i < icons.Length; i++)
                    icons[i] = Sprite.Create(sheet, new Rect(i % 4 * cell, sheet.height - (i / 4 + 1) * cell, cell, cell), new Vector2(0.5f, 0.5f));
            }
            return icons[(int)icon];
        }

        static Sprite Circle(bool outline)
        {
            var texture = new Texture2D(DiscSize, DiscSize, TextureFormat.RGBA32, true);
            var pixels = new Color32[DiscSize * DiscSize];
            float r = DiscSize / 2f - 1f;
            for (int i = 0; i < pixels.Length; i++)
            {
                float dx = i % DiscSize + 0.5f - DiscSize / 2f, dy = i / DiscSize + 0.5f - DiscSize / 2f, d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(r - d + 0.5f);
                if (outline) a *= Mathf.Clamp01(d - (r - 5f) + 0.5f);
                pixels[i] = new Color32(255, 255, 255, (byte)(255f * a));
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            float b = outline ? 0f : DiscSize / 2f - 1f;
            return Sprite.Create(texture, new Rect(0, 0, DiscSize, DiscSize), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        /// <summary>Soft darkening toward one edge of the whole screen. Keeps text readable without a card.</summary>
        static Sprite Shade
        {
            get
            {
                if (shade != null) return shade;
                var texture = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++) texture.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, y / 63f)));
                texture.Apply(false, true);
                return shade = Sprite.Create(texture, new Rect(0, 0, 1, 64), new Vector2(0.5f, 0.5f));
            }
        }

        public static RectTransform Node(string name, Transform parent)
        {
            var node = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            node.SetParent(parent, false);
            return node;
        }

        public static RectTransform Fill(string name, Transform parent)
        {
            RectTransform node = Node(name, parent);
            node.anchorMin = Vector2.zero;
            node.anchorMax = Vector2.one;
            node.offsetMin = node.offsetMax = Vector2.zero;
            return node;
        }

        /// <summary>Places a node by its rectangle from the top left corner of the parent.</summary>
        public static void Place(RectTransform node, DpRect r)
        {
            node.anchorMin = node.anchorMax = new Vector2(0f, 1f);
            node.pivot = new Vector2(0f, 1f);
            node.sizeDelta = new Vector2(r.W, r.H);
            node.anchoredPosition = new Vector2(r.X, -r.Y);
        }

        public static Image Picture(string name, Transform parent, Sprite sprite, Color color)
        {
            var image = Node(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Image Veil(string name, Transform parent, float alpha)
        {
            var image = Fill(name, parent).gameObject.AddComponent<Image>();
            image.color = new Color(Graphite.r, Graphite.g, Graphite.b, alpha);
            return image;
        }

        const float Overscan = 60f;

        public static Image EdgeShade(string name, Transform parent, float height, bool top, float alpha)
        {
            Image image = Picture(name, parent, Shade, new Color(Graphite.r * 0.6f, Graphite.g * 0.6f, Graphite.b * 0.8f, alpha));
            RectTransform r = image.rectTransform;
            r.anchorMin = new Vector2(0f, top ? 1f : 0f);
            r.anchorMax = new Vector2(1f, top ? 1f : 0f);
            r.pivot = new Vector2(0.5f, top ? 1f : 0f);
            // reaches past the safe area, under the status bar and the gesture bar
            r.sizeDelta = new Vector2(400f, height + Overscan);
            r.anchoredPosition = new Vector2(0f, top ? Overscan : -Overscan);
            if (!top) r.localScale = new Vector3(1f, -1f, 1f);
            if (!top) r.pivot = new Vector2(0.5f, 1f);
            return image;
        }

        public static Text Label(string name, Transform parent, DpRect r, float size, Color color, bool bold = false, TextAnchor align = TextAnchor.UpperLeft)
        {
            var text = Node(name, parent).gameObject.AddComponent<Text>();
            Place(text.rectTransform, r);
            text.font = bold ? Heavy : Normal;
            text.fontSize = Mathf.RoundToInt(size);
            text.color = color;
            text.alignment = align;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.supportRichText = false;
            return text;
        }

        /// <summary>A thin capsule. The status bars are two of these on top of each other.</summary>
        public static Image Bar(string name, Transform parent, DpRect r, Color color)
        {
            Image image = Picture(name, parent, Disc, color);
            Place(image.rectTransform, r);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = DiscSize / r.H;
            return image;
        }

        /// <summary>A capsule to press on the full-screen pages. No border.</summary>
        public static Button Pill(string label, Transform parent, DpRect r, Action click, bool primary = false)
        {
            var image = Node(label, parent).gameObject.AddComponent<Image>();
            Place(image.rectTransform, r);
            image.sprite = Disc;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = DiscSize / 100f * 100f / r.H;
            image.color = primary ? Citrus : new Color(Ivory.r, Ivory.g, Ivory.b, 0.13f);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => click());
            Label("Label", image.transform, new DpRect(0f, 0f, r.W, r.H), 12f, primary ? Graphite : Ivory, true, TextAnchor.MiddleCenter).text = label;
            return button;
        }
    }

    /// <summary>Round see-through control with a thin ring. Shows its state; touches go through TouchRouter.</summary>
    public sealed class RoundControl
    {
        public readonly RectTransform Root;
        readonly Image fill, ring, icon;
        readonly Text label;
        /// <summary>Steering wheel and pedals: the picture itself is the control, without a circle or a caption.</summary>
        readonly bool bare, wheel;

        public RoundControl(Transform parent, string name, DpRect r, Icon picture, string caption, bool bare = false)
        {
            this.bare = bare;
            wheel = picture == Icon.Steer;
            Root = UiKit.Node(name, parent);
            UiKit.Place(Root, r);
            if (bare)
            {
                // a soft dark copy underneath keeps the picture readable on a bright road
                fill = Part("Shade", UiKit.IconSprite(picture), 1.05f);
                icon = Part("Icon", UiKit.IconSprite(picture), 1f);
                Set(false);
                return;
            }
            fill = Part("Fill", UiKit.Disc, 1f);
            ring = Part("Ring", UiKit.Ring, 1f);
            icon = Part("Icon", UiKit.IconSprite(picture), r.W > 90f ? 0.34f : 0.50f);
            label = UiKit.Label("Label", Root, new DpRect(-20f, r.H + 1f, r.W + 40f, 11f), 8f, UiKit.Ivory, false, TextAnchor.UpperCenter);
            label.text = caption;
            Set(false);
        }

        Image Part(string name, Sprite sprite, float share)
        {
            Image image = UiKit.Picture(name, Root, sprite, UiKit.Ivory);
            RectTransform r = image.rectTransform;
            r.anchorMin = Vector2.one * (0.5f - share / 2f);
            r.anchorMax = Vector2.one * (0.5f + share / 2f);
            r.offsetMin = r.offsetMax = Vector2.zero;
            return image;
        }

        /// <summary>Turns the picture, for the steering wheel.</summary>
        public void Turn(float degrees)
        {
            icon.transform.localEulerAngles = new Vector3(0f, 0f, degrees);
            if (bare) fill.transform.localEulerAngles = icon.transform.localEulerAngles;
        }

        public void Set(bool active) { Set(active, UiKit.Citrus); }

        public void Set(bool active, Color accent)
        {
            Color c = active ? accent : UiKit.Ivory;
            if (bare)
            {
                fill.color = new Color(UiKit.Graphite.r, UiKit.Graphite.g, UiKit.Graphite.b, 0.42f);
                icon.color = new Color(c.r, c.g, c.b, active ? 1f : 0.88f);
                // a pedal goes down under the foot
                Root.localScale = Vector3.one * (active && !wheel ? 0.92f : 1f);
                return;
            }
            fill.color = active ? new Color(c.r, c.g, c.b, 0.66f) : new Color(UiKit.Charcoal.r, UiKit.Charcoal.g, UiKit.Charcoal.b, 0.22f);
            ring.color = new Color(c.r, c.g, c.b, active ? 1f : 0.62f);
            icon.color = active ? UiKit.Graphite : c;
        }

        public void Change(Icon picture, string caption)
        {
            icon.sprite = UiKit.IconSprite(picture);
            label.text = caption;
        }

        public bool Visible { set { if (Root.gameObject.activeSelf != value) Root.gameObject.SetActive(value); } }
    }
}
