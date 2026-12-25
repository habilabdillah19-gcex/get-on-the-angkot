using System;
using Godot;

namespace Angkot3D
{
    /// <summary>
    /// The party at the end of a trip. The title slams down like foil lettering on the back window of an angkot, rays turn
    /// behind it, the points count up and the stickers for what went well are pressed on one by one. A tap shows all of it at once.
    /// </summary>
    public sealed partial class Pages
    {
        const float Slam = 0.35f, Count = 0.8f, FirstMedal = 1.9f, MedalEvery = 0.2f;
        static readonly Icon[] MedalIcons = { Icon.Clock, Icon.Crown, Icon.Happy, Icon.Garage, Icon.Check, Icon.Seat, Icon.Rain };
        // green and blue are the two halves of the angkot
        static readonly Color Leaf = new Color("6FBF3A"), Sea = new Color("4FA3E0");
        static readonly Color[] Paper = { Pen.Citrus, Pen.Amber, Pen.Red, Pen.Ivory, Leaf, Sea };

        /// <summary>The title hits the glass.</summary>
        public Action Stamped = delegate { };
        string cheered = "";
        float party;
        string TripKey { get { Shift s = source(); return s.Day + "/" + s.Rit; } }
        /// <summary>Another shift: its first award has not been seen.</summary>
        public void Forget() { cheered = ""; }
        Action Cheer { get { party = 0f; return DrawAward; } }

#if TOOLS
        /// <summary>For checks of the picture: the award after so many seconds, or the page behind it.</summary>
        public void Skip(float seconds, bool result)
        {
            party = seconds;
            if (result) Finish();
        }
#endif

        static float Reach(float t, float start, float length) { return Mathf.Clamp((t - start) / length, 0f, 1f); }

        /// <summary>Starts large and lands at its own size, a little too small for a moment.</summary>
        static float Landing(float k) { return k >= 1f ? 1f : k < 0.7f ? Mathf.Lerp(2.4f, 0.93f, k / 0.7f * (k / 0.7f)) : Mathf.Lerp(0.93f, 1f, (k - 0.7f) / 0.3f); }

        void DrawAward()
        {
            Shift s = source();
            Award a = s.Award;
            if (a == null) { Finish(); return; }
            float end = FirstMedal + MedalEvery * a.Medals.Length + 0.5f, before = party;
            party += pen.Seconds;
            bool calm = Settings.reducedMotion;
            if (calm) party = Mathf.Max(party, end);
            if (before < Slam + 0.18f && party >= Slam + 0.18f && !calm) Stamped();
            float glory = a.Points / 100f, across = layout.Across, half = sideways ? across * 0.52f : across;
            float cx = half / 2f, cy = sideways ? height * 0.27f : height * 0.2f;

            pen.Veil(0.9f);
            Rays(cx, cy, calm ? 8f : party * 7f, Reach(party, 0f, 0.5f), glory);
            if (glory >= 0.4f) Confetti(calm ? 3.2f : party - Slam, glory, across);

            pen.Text("Rit " + s.Rit + ", Baranangsiang ke Bubulak", 0f, sideways ? 14f : height * 0.055f, 11f, Pen.Ivory, true, Align.Center, half);
            float hit = Reach(party, Slam, 0.3f);
            if (hit > 0f)
            {
                float size = Mathf.Min(74f, 74f * (half - 56f) / pen.Measure(a.Title, 74f));
                pen.Sticker(a.Title, cx, cy, size * Landing(hit), glory >= 0.9f ? Pen.Red : glory >= 0.75f ? new Color("2F7A1F") : glory >= 0.4f ? new Color("1F6FB2") : Pen.Charcoal, -5f);
                float flash = 1f - Reach(party, Slam + 0.21f, 0.35f);
                if (hit >= 0.7f && flash > 0f && !calm) pen.Veil(Pen.Fade(Pen.Ivory, 0.5f * flash));
            }
            float line = cy + (sideways ? 50f : 60f);
            if (party > Slam + 0.4f) pen.Text(a.Praise, 0f, line, sideways ? 9f : 10f, Pen.Ivory, false, Align.Center, half);

            // the points run up, the record stands beside them
            float shown = Space.Smooth(Reach(party, Count, 1f));
            int points = Mathf.RoundToInt(a.Points * shown);
            line += 20f;
            if (party > Count)
            {
                float wide = pen.Measure(points.ToString(), 62f), x = cx - (wide + 52f) / 2f;
                pen.Display(points.ToString(), x, line, 62f, Pen.Amber);
                pen.Display("poin", x + wide + 8f, line + 34f, 21f, Pen.Ivory);
                if (party > Count + 1f) pen.Display(a.Record ? "Rekor baru!" : "Rekor " + s.Career.best, x + wide + 8f, line + 14f, 17f, a.Record ? Pen.Citrus : Pen.Fade(Pen.Ivory, 0.7f));
            }
            float bonusAt = FirstMedal + MedalEvery * a.Medals.Length;
            if (a.BonusRp > 0 && party > bonusAt)
            {
                float w = pen.Measure("Bonus " + Shift.Money(a.BonusRp), 22f) + 26f, by = line + 76f, k = Landing(Reach(party, bonusAt, 0.25f));
                pen.Slant(cx - w * k / 2f, by, w * k, 28f, Pen.Citrus);
                pen.Display("Bonus " + Shift.Money(a.BonusRp), cx - w / 2f + 3f, by + 0.5f, 22f, Pen.Graphite, true, Align.Center, w);
            }

            // stickers, four and three
            float left = sideways ? half + 4f : 14f, room = (sideways ? across - half - 20f : across - 28f) / 4f, top = sideways ? 34f : line + 122f, low = height - (sideways ? 84f : 100f);
            // a tall screen leaves air above the stickers too
            top += Mathf.Max(0f, low - top - 236f) * 0.4f;
            float step = Mathf.Min(sideways ? 112f : 118f, (low - top) / 2f);
            for (int i = 0; i < a.Medals.Length; i++)
            {
                float k = Reach(party, FirstMedal + MedalEvery * i, 0.24f);
                if (k <= 0f) continue;
                int row = i / 4, col = i % 4;
                Medallion(a.Medals[i], MedalIcons[i], left + room * (col + 0.5f + (row == 1 ? 0.5f : 0f)), top + step * row + 28f, Landing(k), room, i);
            }

            pressable.Add(new Button(new DpRect(0f, 0f, across, height), () => party = Mathf.Max(party, end)));
            if (party < end - 0.3f) return;
            // the last one wins: the button lies on top of the rest of the page
            pressable.Clear();
            Pill("Lihat hasil rit", new DpRect(sideways ? half + (across - half - 280f) / 2f : 28f, height - (sideways ? 66f : 84f), sideways ? 270f : Wide, 50f), Finish, true);
        }

        void Finish()
        {
            cheered = TripKey;
            Close();
            Show(DrawPhase);
        }

        void Rays(float cx, float cy, float turn, float open, float glory)
        {
            const int Count = 14;
            float far = (layout.Across + height) * open;
            Color a = glory >= 0.4f ? Pen.Fade(Leaf, 0.20f + 0.22f * glory) : Pen.Fade(Pen.Ivory, 0.05f), b = glory >= 0.4f ? Pen.Fade(Sea, 0.16f + 0.2f * glory) : Pen.Fade(Pen.Ivory, 0.03f);
            if (far < 1f) return;
            for (int i = 0; i < Count; i++)
            {
                float from = Mathf.DegToRad(turn + i * 360f / Count), to = from + Mathf.Pi / Count;
                pen.Polygon(new[] { new Vector2(cx, cy), new Vector2(cx + far * Mathf.Cos(from), cy + far * Mathf.Sin(from)), new Vector2(cx + far * Mathf.Cos(to), cy + far * Mathf.Sin(to)) }, i % 2 == 0 ? a : b);
            }
        }

        /// <summary>A round sticker when it was earned, only its empty ring when not.</summary>
        void Medallion(Medal m, Icon icon, float x, float y, float size, float room, int i)
        {
            float r = 25f * size;
            if (m.Won)
            {
                pen.Disc(x, y + 1.5f, r + 2.5f, Pen.Fade(Pen.Graphite, 0.6f));
                pen.Disc(x, y, r + 2f, Pen.Ivory);
                pen.Disc(x, y, r - 1f, i % 3 == 0 ? Pen.Amber : i % 3 == 1 ? Pen.Citrus : Pen.Red);
            }
            else pen.Ring(x, y, r, Pen.Fade(Pen.Ivory, 0.4f), 1.2f);
            pen.Picture(icon, x, y, r * 1.12f, m.Won ? Pen.Graphite : Pen.Fade(Pen.Ivory, 0.4f), m.Won ? -5f : 0f);
            Color c = m.Won ? Pen.Ivory : Pen.Fade(Pen.Ivory, 0.55f);
            pen.Display(m.Name, x - room / 2f, y + 29f, 15f, c, true, Align.Center, room);
            pen.Text(m.Detail, x - room / 2f, y + 46f, 8f, c, false, Align.Center, room);
        }

        /// <summary>Two throws of paper from the lower corners that come down slowly. The better the trip, the more.</summary>
        void Confetti(float t, float glory, float across)
        {
            if (t <= 0f) return;
            int count = (int)(170f * glory * glory);
            for (int i = 0; i < count; i++)
            {
                float a = Dice(i, 1), b = Dice(i, 2), c = Dice(i, 3), start = i % 2 * 0.5f + c * 0.35f, age = t - start;
                if (age < 0f) continue;
                bool left = i % 4 < 2;
                float push = 1f - Mathf.Exp(-age * 2.4f);
                float x = (left ? -10f : across + 10f) + (left ? 1f : -1f) * push * across * (0.15f + 0.85f * a) + Mathf.Sin(age * (1.5f + b * 2f) + a * 6f) * 9f;
                float y = height * 0.75f - push * height * (0.45f + 0.55f * b) + Mathf.Max(0f, age - 0.5f) * (38f + 46f * c);
                if (y > height + 10f) continue;
                // a slip that turns in the air looks narrower and wider
                float flat = Mathf.Abs(Mathf.Cos(age * (3f + 4f * a) + b * 6f));
                pen.Slip(x, y, 7f, 1.2f + 8f * flat, age * (90f + 160f * c) + a * 360f, Pen.Fade(Paper[i % Paper.Length], Mathf.Clamp(7f - age, 0f, 1f)));
            }
        }

        static float Dice(int i, int k) { return Mathf.PosMod(Mathf.Sin(i * 12.9898f + k * 78.233f) * 43758.547f, 1f); }
    }
}
