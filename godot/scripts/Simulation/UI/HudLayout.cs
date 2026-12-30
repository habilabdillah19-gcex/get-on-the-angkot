using System;
using System.Collections.Generic;

namespace Angkot3D
{
    public enum Control { Steer, Gas, Brake, Horn, SignalLeft, SignalRight, Mirror, Camera, Pause, Map, Action1, Action2, Action3 }

    /// <summary>Rectangle in dp from the top left corner of the safe area.</summary>
    public readonly struct DpRect
    {
        public readonly float X, Y, W, H;
        public DpRect(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
        public float CenterX { get { return X + W / 2f; } }
        public float CenterY { get { return Y + H / 2f; } }
        public bool Contains(float x, float y) { return x >= X && x <= X + W && y >= Y && y <= Y + H; }
        public bool Overlaps(DpRect o) { return X < o.X + o.W && o.X < X + W && Y < o.Y + o.H && o.Y < Y + H; }
    }

    /// <summary>
    /// Positions of all controls. Upright the screen is 360 dp wide: the top block sticks to the top edge and the
    /// controls to the bottom edge, so taller phones only get more open view in between. Sideways the screen is 360 dp
    /// high, steering stays with the left thumb and the pedals with the right one, and the middle is open.
    /// </summary>
    public sealed class HudLayout
    {
        public const float Width = 360f, MinHeight = 600f, MinTouch = 48f, SidewaysWidth = 640f, SidewaysHeight = 360f;
        public readonly float Height, Across;
        public readonly bool LeftHanded, Sideways;
        readonly Dictionary<Control, DpRect> rects = new Dictionary<Control, DpRect>();

        public HudLayout(float height, bool leftHanded = false) : this(Width, height, leftHanded) { }

        public HudLayout(float width, float height, bool leftHanded)
        {
            Sideways = width > height;
            LeftHanded = leftHanded;
            Across = Sideways ? Math.Max(width, SidewaysWidth) : Width;
            Height = Math.Max(height, Sideways ? SidewaysHeight : MinHeight);
            float right = Across - 360f;
            Add(Control.Pause, right + 304, 6, 48);
            if (Sideways)
            {
                Add(Control.Camera, right + 304, 66, 48);
                Add(Control.Map, right + 206, 8, 84);
                Bottom(Control.Steer, 14, 18, 116);
                Bottom(Control.SignalLeft, 148, 30, 48);
                Bottom(Control.SignalRight, 212, 30, 48);
                Bottom(Control.Brake, right + 284, 26, 64);
                Bottom(Control.Gas, right + 284, 98, 64);
                Bottom(Control.Horn, right + 218, 30, 48);
                Bottom(Control.Mirror, right + 218, 106, 48);
                Bottom(Control.Action1, right + 148, 30, 52);
                Bottom(Control.Action2, right + 148, 106, 52);
                Bottom(Control.Action3, right + 78, 106, 52);
                return;
            }
            Add(Control.Camera, 304, 136, 48);
            Bottom(Control.Steer, 12, 18, 116);
            Bottom(Control.SignalLeft, 14, 156, 48);
            Bottom(Control.SignalRight, 78, 156, 48);
            Bottom(Control.Map, 14, 230, 84);
            Bottom(Control.Brake, 284, 30, 64);
            Bottom(Control.Gas, 284, 116, 64);
            Bottom(Control.Horn, 222, 38, 48);
            Bottom(Control.Mirror, 222, 116, 48);
            Bottom(Control.Action1, 292, 212, 52);
            Bottom(Control.Action2, 222, 212, 52);
            Bottom(Control.Action3, 152, 212, 52);
        }

        /// <summary>Pixels per dp for a screen of this size in pixels.</summary>
        public static float Scale(float width, float height)
        {
            return Math.Max(0.1f, width > height ? Math.Min(width / SidewaysWidth, height / SidewaysHeight) : Math.Min(width / Width, height / MinHeight));
        }

        /// <summary>Middle of the speed figure. Sideways it stands beside the dashboard, not on top of its dials.</summary>
        public float SpeedX { get { return !Sideways ? Across / 2f : LeftHanded ? 256f : Across - 256f; } }

        public DpRect this[Control c] { get { return rects[c]; } }
        public IEnumerable<KeyValuePair<Control, DpRect>> All { get { return rects; } }

        void Add(Control c, float x, float y, float size) { rects.Add(c, new DpRect(x, y, size, size)); }

        void Bottom(Control c, float x, float fromBottom, float size)
        {
            if (LeftHanded) x = Across - x - size;
            Add(c, x, Height - fromBottom - size, size);
        }
    }
}
