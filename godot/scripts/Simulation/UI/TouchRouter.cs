using System.Collections.Generic;

namespace Angkot3D
{
    public enum TouchPhaseKind { Down, Move, Up, Cancel }

    /// <summary>
    /// Turns any number of fingers into driver input. Every finger belongs to the control it landed on, so
    /// steering keeps working while another thumb changes from gas to brake. A finger that lands beside all controls
    /// turns the head of the driver.
    /// </summary>
    public sealed class TouchRouter
    {
        /// <summary>Sideways finger travel in dp for full lock.</summary>
        public float SteerTravel = 46f;
        readonly Dictionary<int, Control> fingers = new Dictionary<int, Control>();
        readonly Queue<Control> taps = new Queue<Control>();
        readonly HashSet<Control> hidden = new HashSet<Control>();
        HudLayout layout;
        float steer, lookX, lookY, movedX, movedY;
        int lookFinger;

        public TouchRouter(HudLayout layout) { this.layout = layout; }

        public void Use(HudLayout next)
        {
            layout = next;
            Reset();
        }

        /// <summary>Hidden controls do not take touches.</summary>
        public void Show(Control c, bool visible)
        {
            if (visible) hidden.Remove(c);
            else hidden.Add(c);
        }

        public bool Held(Control c) { return fingers.ContainsValue(c); }
        public DriverInput Input { get { return new DriverInput(steer, Held(Control.Gas) && !Held(Control.Brake) ? 1f : 0f, Held(Control.Brake) ? 1f : 0f); } }

        /// <summary>A finger slides over the free part of the screen.</summary>
        public bool Looking { get; private set; }

        /// <summary>How far that finger went since the last call, in dp to the right and down.</summary>
        public void TakeLook(out float right, out float down)
        {
            right = movedX;
            down = movedY;
            movedX = movedY = 0f;
        }

        public bool TryTap(out Control c)
        {
            c = taps.Count > 0 ? taps.Peek() : default(Control);
            if (taps.Count == 0) return false;
            taps.Dequeue();
            return true;
        }

        /// <param name="x">dp from the left of the safe area.</param>
        /// <param name="y">dp from the top of the safe area.</param>
        public void Touch(int finger, TouchPhaseKind phase, float x, float y)
        {
            Control held;
            if (Looking && finger == lookFinger && phase != TouchPhaseKind.Down)
            {
                Look(x, y);
                Looking = phase == TouchPhaseKind.Move;
                return;
            }
            if (phase == TouchPhaseKind.Down)
            {
                fingers.Remove(finger);
                foreach (KeyValuePair<Control, DpRect> item in layout.All)
                {
                    if (hidden.Contains(item.Key) || !item.Value.Contains(x, y)) continue;
                    fingers[finger] = item.Key;
                    if (item.Key != Control.Steer && item.Key != Control.Gas && item.Key != Control.Brake) taps.Enqueue(item.Key);
                    break;
                }
                if (!fingers.ContainsKey(finger) && !Looking)
                {
                    Looking = true;
                    lookFinger = finger;
                    lookX = x;
                    lookY = y;
                }
            }
            if (!fingers.TryGetValue(finger, out held)) return;
            if (held == Control.Steer) steer = Mathx.Clamp((x - layout[Control.Steer].CenterX) / SteerTravel, -1f, 1f);
            if (phase != TouchPhaseKind.Up && phase != TouchPhaseKind.Cancel) return;
            fingers.Remove(finger);
            if (!Held(Control.Steer)) steer = 0f;
        }

        void Look(float x, float y)
        {
            movedX += x - lookX;
            movedY += y - lookY;
            lookX = x;
            lookY = y;
        }

        /// <summary>Lets go of everything. Called on pause, lost focus and screen changes.</summary>
        public void Reset()
        {
            fingers.Clear();
            taps.Clear();
            steer = movedX = movedY = 0f;
            Looking = false;
        }
    }
}
