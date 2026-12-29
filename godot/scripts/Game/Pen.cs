using System;
using Godot;

namespace Angkot3D
{
    /// <summary>Order of the cells in Icons.png.</summary>
    public enum Icon { Steer, Gas, Brake, Horn, Left, Right, Mirror, Camera, Pause, Door, Engine, Reverse, Inspect, Fuel, Wrench, Flag, Walk, Sorry, Pay, Refuse, Happy, Calm, Scared, Angry, Go, Home, Garage, Map, Fleet, Career, Gear, Back, Call, Clock, Seat, Check, Rain, Crown, Turn }

    public enum Align { Left, Center, Right }

    /// <summary>
    /// Draws the display and the pages. Sizes are dp from the top left corner of the safe area; everything is drawn in
    /// real pixels, so small text stays sharp. Text floats without a panel or an outline.
    /// </summary>
    public sealed class Pen
    {
        public static readonly Color Graphite = new Color("111315"), Charcoal = new Color("242627"), Ivory = new Color("FBF7E5"), Citrus = new Color("C2EB5D"), Amber = new Color("FFD064"), Red = new Color("FF6B5D");

        readonly CanvasItem on;
        readonly Font display = GD.Load<Font>("res://art/fonts/BarlowCondensed-ExtraBoldItalic.ttf"), light = GD.Load<Font>("res://art/fonts/BarlowCondensed-SemiBoldItalic.ttf"), normal = GD.Load<Font>("res://art/fonts/Manrope-SemiBold.ttf"), heavy = GD.Load<Font>("res://art/fonts/Manrope-ExtraBold.ttf");
        readonly Texture2D icons = GD.Load<Texture2D>("res://art/ui/Icons.png");
        readonly ImageTexture shade, side;
        readonly StyleBoxFlat metal = Rounded(true), rim = Rounded(false);
        readonly StyleBoxFlat capsule = new StyleBoxFlat { CornerDetail = 12 };

        /// <summary>Pixels per dp, and the corner of the safe area in pixels.</summary>
        public float Scale = 1f;
        public Vector2 Corner;

        public Pen(CanvasItem on)
        {
            this.on = on;
            var image = Image.CreateEmpty(1, 64, false, Image.Format.Rgba8);
            for (int y = 0; y < 64; y++) image.SetPixel(0, y, new Color(1f, 1f, 1f, Space.Smooth(1f - y / 63f)));
            shade = ImageTexture.CreateFromImage(image);
            image.Rotate90(ClockDirection.Counterclockwise);
            side = ImageTexture.CreateFromImage(image);
        }

        static StyleBoxFlat Rounded(bool filled)
        {
            var box = new StyleBoxFlat { DrawCenter = filled, BorderColor = new Color(Graphite, 0.8f) };
            box.SetCornerRadiusAll(filled ? 14 : 9);
            return box;
        }

        public static Color Of(Tone tone) { return tone == Tone.Good ? Citrus : tone == Tone.Warn ? Amber : tone == Tone.Bad ? Red : Ivory; }
        public static Color Fade(Color c, float a) { return new Color(c.R, c.G, c.B, a); }

        public Vector2 At(float x, float y) { return Corner + new Vector2(x, y) * Scale; }
        Rect2 Box(DpRect r) { return new Rect2(At(r.X, r.Y), new Vector2(r.W, r.H) * Scale); }

        /// <summary>Large leaning letters of the garage, like the stickers on an angkot. Tells how wide they are.</summary>
        public float Display(string text, float x, float top, float size, Color color, bool bold = true, Align align = Align.Left, float width = 0f)
        {
            Font font = bold ? display : light;
            int pixels = Mathf.Max(1, Mathf.RoundToInt(size * Scale));
            float wide = font.GetStringSize(text, HorizontalAlignment.Left, -1f, pixels).X;
            Vector2 at = At(x, top);
            if (align != Align.Left) at.X += (width * Scale - wide) * (align == Align.Center ? 0.5f : 1f);
            on.DrawString(font, (at + new Vector2(0f, font.GetAscent(pixels))).Round(), text, HorizontalAlignment.Left, -1f, pixels, color);
            return wide / Scale;
        }

        public float Measure(string text, float size) { return display.GetStringSize(text, HorizontalAlignment.Left, -1f, Mathf.Max(1, Mathf.RoundToInt(size * Scale))).X / Scale; }
        /// <summary>Time since the last picture, for things that slide.</summary>
        public float Seconds { get { return Mathf.Min(0.1f, (float)on.GetProcessDeltaTime()); } }

        /// <summary>A bar that leans like the letters.</summary>
        public void Slant(float x, float y, float w, float h, Color color)
        {
            float lean = h * 0.22f;
            on.DrawColoredPolygon(new[] { At(x + lean, y), At(x + w + lean, y), At(x + w, y + h), At(x, y + h) }, color);
        }

        /// <summary>The yellow number plate of an angkot: pressed metal with two screws.</summary>
        public void Plate(DpRect r, bool held)
        {
            Rect2 box = Box(r);
            metal.BgColor = held ? Amber.Darkened(0.12f) : Amber;
            on.DrawStyleBox(metal, box);
            rim.SetBorderWidthAll(Mathf.Max(1, Mathf.RoundToInt(1.4f * Scale)));
            on.DrawStyleBox(rim, box.Grow(-3.5f * Scale));
            foreach (float x in new[] { r.X + 12f, r.X + r.W - 12f }) Disc(x, r.CenterY, 2.4f, Fade(Graphite, 0.75f));
        }

        /// <summary>A soft dark edge around text and bars that lie over the bright sky, 0 on the dark pages.</summary>
        public float Shade;

        public void Text(string text, float x, float top, float size, Color color, bool bold = false, Align align = Align.Left, float width = 0f)
        {
            if (string.IsNullOrEmpty(text)) return;
            Font font = bold ? heavy : normal;
            int pixels = Mathf.Max(1, Mathf.RoundToInt(size * Scale));
            Vector2 at = At(x, top);
            if (align != Align.Left) at.X += (width * Scale - font.GetStringSize(text, HorizontalAlignment.Left, -1f, pixels).X) * (align == Align.Center ? 0.5f : 1f);
            Vector2 line = (at + new Vector2(0f, font.GetAscent(pixels))).Round();
            // wide and faint, then narrow: together they fade out like a shadow
            if (Shade > 0f) foreach (float wide in new[] { 3.4f, 2.2f, 1.1f }) on.DrawStringOutline(font, line + new Vector2(0f, 0.4f * Scale), text, HorizontalAlignment.Left, -1f, pixels, Mathf.Max(1, Mathf.RoundToInt(wide * Scale)), Fade(Graphite, Shade * color.A));
            on.DrawString(font, line, text, HorizontalAlignment.Left, -1f, pixels, color);
        }

        /// <summary>The empty part of a bar.</summary>
        public void Track(DpRect r)
        {
            if (Shade > 0f) Bar(new DpRect(r.X - 0.8f, r.Y - 0.8f, r.W + 1.6f, r.H + 1.6f), Fade(Graphite, 0.42f));
            Bar(r, Fade(Ivory, 0.28f));
        }

        /// <summary>Text that goes on below when it is too wide. Tells how high it became.</summary>
        public float Paragraph(string text, float x, float top, float size, Color color, float width)
        {
            int pixels = Mathf.RoundToInt(size * Scale);
            on.DrawMultilineString(normal, (At(x, top) + new Vector2(0f, normal.GetAscent(pixels))).Round(), text, HorizontalAlignment.Left, width * Scale, pixels, -1, color);
            return normal.GetMultilineStringSize(text, HorizontalAlignment.Left, width * Scale, pixels).Y / Scale;
        }

        public void Bar(DpRect r, Color color)
        {
            Rect2 box = Box(r);
            capsule.BgColor = color;
            capsule.SetCornerRadiusAll(Mathf.CeilToInt(Mathf.Min(box.Size.X, box.Size.Y) / 2f));
            on.DrawStyleBox(capsule, box);
        }

        public void Disc(float x, float y, float radius, Color color) { on.DrawCircle(At(x, y), radius * Scale, color, true, -1f, true); }
        public void Ring(float x, float y, float radius, Color color, float width) { on.DrawArc(At(x, y), (radius - width / 2f) * Scale, 0f, Mathf.Tau, 72, color, width * Scale, true); }

        public void Picture(Icon icon, float x, float y, float size, Color color, float degrees = 0f)
        {
            float cell = icons.GetWidth() / 4f, s = size * Scale;
            on.DrawSetTransform(At(x, y), Mathf.DegToRad(degrees));
            on.DrawTextureRectRegion(icons, new Rect2(-s / 2f, -s / 2f, s, s), new Rect2((int)icon % 4 * cell, (int)icon / 4 * cell, cell, cell), color);
            on.DrawSetTransform(Vector2.Zero);
        }

        /// <summary>A line of lettering cut from coloured foil, like the ones on the back window of an angkot: white rim, leaning, a little crooked.</summary>
        public void Sticker(string text, float x, float y, float size, Color color, float degrees)
        {
            int pixels = Mathf.Max(1, Mathf.RoundToInt(size * Scale)), rim = Mathf.RoundToInt(size * Scale * 0.16f);
            var at = new Vector2(-display.GetStringSize(text, HorizontalAlignment.Left, -1f, pixels).X / 2f, display.GetAscent(pixels) * 0.36f);
            on.DrawSetTransform(At(x, y), Mathf.DegToRad(degrees));
            on.DrawStringOutline(display, at + new Vector2(0f, size * Scale * 0.07f), text, HorizontalAlignment.Left, -1f, pixels, rim, Fade(Graphite, 0.75f));
            on.DrawStringOutline(display, at, text, HorizontalAlignment.Left, -1f, pixels, rim, Ivory);
            on.DrawString(display, at, text, HorizontalAlignment.Left, -1f, pixels, color);
            on.DrawSetTransform(Vector2.Zero);
        }

        /// <summary>A small piece of paper in the air.</summary>
        public void Slip(float x, float y, float w, float h, float degrees, Color color)
        {
            on.DrawSetTransform(At(x, y), Mathf.DegToRad(degrees));
            on.DrawRect(new Rect2(-w * Scale / 2f, -h * Scale / 2f, w * Scale, h * Scale), color);
            on.DrawSetTransform(Vector2.Zero);
        }

        public void Polygon(Vector2[] dp, Color color)
        {
            var points = Array.ConvertAll(dp, p => At(p.X, p.Y));
            on.DrawColoredPolygon(points, color);
        }

        public void Line(Vector2[] dp, Color color, float width)
        {
            if (dp.Length > 1) on.DrawPolyline(Array.ConvertAll(dp, p => At(p.X, p.Y)), color, width * Scale, true);
        }

        /// <summary>Soft darkening toward one edge of the whole screen. Keeps text readable without a card.</summary>
        public void EdgeShade(float height, bool top, float alpha)
        {
            Vector2 screen = on.GetViewportRect().Size;
            float h = height * Scale + (top ? Corner.Y : 0f);
            // a negative height turns the picture upside down
            on.DrawTextureRect(shade, top ? new Rect2(0f, 0f, screen.X, h) : new Rect2(0f, screen.Y - h, screen.X, -h), false, new Color(Graphite.R * 0.6f, Graphite.G * 0.6f, Graphite.B * 0.8f, alpha));
        }

        /// <summary>The same from the left edge, behind the list of the menu.</summary>
        public void SideShade(float width, float alpha) { on.DrawTextureRect(side, new Rect2(0f, 0f, Corner.X + width * Scale, on.GetViewportRect().Size.Y), false, Fade(Graphite, alpha)); }

        public void Veil(Color color) { on.DrawRect(on.GetViewportRect(), color); }
        public void Veil(float alpha) { on.DrawRect(on.GetViewportRect(), Fade(Graphite, alpha)); }
    }
}
