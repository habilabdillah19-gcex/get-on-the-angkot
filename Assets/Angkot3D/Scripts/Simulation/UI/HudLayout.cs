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
    /// Positions of all controls on a 360 dp wide screen. The top block sticks to the top edge and the
    /// controls to the bottom edge, so taller phones only get more open view in between.
    /// </summary>
    public sealed class HudLayout
    {
        public const float Width = 360f, MinHeight = 600f, MinTouch = 48f;
        public readonly float Height;
        public readonly bool LeftHanded;
        readonly Dictionary<Control, DpRect> rects = new Dictionary<Control, DpRect>();

        public HudLayout(float height, bool leftHanded = false)
        {
            Height = height < MinHeight ? MinHeight : height;
            LeftHanded = leftHanded;
            Add(Control.Pause, 304, 6, 48);
            Add(Control.Camera, 304, 108, 48);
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

        public DpRect this[Control c] { get { return rects[c]; } }
        public IEnumerable<KeyValuePair<Control, DpRect>> All { get { return rects; } }

        void Add(Control c, float x, float y, float size) { rects.Add(c, new DpRect(x, y, size, size)); }

        void Bottom(Control c, float x, float fromBottom, float size)
        {
            if (LeftHanded) x = Width - x - size;
            Add(c, x, Height - fromBottom - size, size);
        }
    }
}
