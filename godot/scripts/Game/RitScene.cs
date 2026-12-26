using System;
using System.Collections.Generic;
using Godot;

namespace Angkot3D
{
    /// <summary>
    /// The short scenes round a trip. Before it the driver walks to the angkot in the first terminal, in slow motion,
    /// gets in and is on the road. After it the angkot stands in the last terminal and the driver walks away from it.
    /// The rules stand still meanwhile; only the street outside goes on. A tap ends a scene.
    /// </summary>
    public sealed partial class RitScene : Node3D
    {
        /// <summary>One camera position: from second Start on, moving from Eye to EyeEnd and looking from At to AtEnd.</summary>
        readonly struct Cut
        {
            public readonly float Start, Fov, Slow;
            public readonly Vector3 Eye, EyeEnd, At, AtEnd;
            public Cut(float start, float fov, float slow, Vector3 eye, Vector3 eyeEnd, Vector3 at, Vector3 atEnd)
            {
                Start = start;
                Fov = fov;
                Slow = slow;
                Eye = eye;
                EyeEnd = eyeEnd;
                At = at;
                AtEnd = atEnd;
            }
        }

        const float PrologueTime = 9.2f, EpilogueTime = 7.6f, Fade = 0.35f;
        /// <summary>Where route 03 starts and ends. The terminals of the other route are built the same way at their own place.</summary>
        const float FirstZ = 100f, LastZ = 8847f;
        /// <summary>How far the pictures of this scene are moved along the road.</summary>
        float Along { get { return leaving ? shift.Map.startZ - FirstZ : shift.Map.endZ - LastZ; } }
        /// <summary>Between the two platforms of each terminal, on the side of the road where it really lies.</summary>
        static readonly Pt Start = new Pt(22.3f, 127f), Finish = new Pt(-19.3f, 8845f);

        static readonly Cut[] Leaving =
        {
            // towards the camera, past the row of angkots
            new Cut(0f, 40f, 0.5f, Space.At(23.9f, 1.05f, 134.6f), Space.At(23.7f, 1.2f, 133.9f), Space.At(22.9f, 1.25f, 120f), Space.At(22.9f, 1.3f, 120f)),
            // the shoes on the concrete
            new Cut(3.6f, 34f, 0.42f, Space.At(24.5f, 0.30f, 128.4f), Space.At(24.4f, 0.27f, 128.9f), Space.At(23.6f, 0.44f, 123.8f), Space.At(23.5f, 0.42f, 124.8f)),
            // at the door
            new Cut(6.0f, 42f, 0.7f, Space.At(25.3f, 1.7f, 124.2f), Space.At(24.9f, 1.65f, 124.6f), Space.At(22.7f, 1.2f, 128.6f), Space.At(22.7f, 1.25f, 128.6f)),
        };
        static readonly Cut[] Arriving =
        {
            new Cut(0f, 44f, 0.7f, Space.At(-17.5f, 1.15f, 8852.6f), Space.At(-17.6f, 1.25f, 8852.2f), Space.At(-18.9f, 1.1f, 8846f), Space.At(-18.7f, 1.2f, 8846f)),
            new Cut(3.6f, 40f, 0.5f, Space.At(-17.75f, 1.35f, 8846.7f), Space.At(-17.75f, 1.6f, 8846.0f), Space.At(-17.8f, 1.15f, 8853f), Space.At(-17.7f, 1.2f, 8855f)),
        };

        readonly AngkotView angkot;
        readonly PersonView driver;
        readonly List<PersonView> people = new List<PersonView>();
        readonly List<KeyValuePair<Vector3, float>> places = new List<KeyValuePair<Vector3, float>>();
        readonly OmniLight3D lampA, lampB;
        Action done = delegate { };
        Shift shift;
        bool leaving, still;
        float time, walked;

        public bool Active { get; private set; }

        public RitScene(Models models, AngkotView angkot)
        {
            Name = "Scene round a trip";
            this.angkot = angkot;
            AddChild(driver = new PersonView(models, "Driver_Foot"));
            for (int i = 0; i < 5; i++)
            {
                var p = new PersonView(models, "Person_" + (i + 1));
                people.Add(p);
                AddChild(p);
            }
            AddChild(lampA = Neon());
            AddChild(lampB = Neon());
            Visible = false;
        }

        static OmniLight3D Neon() { return new OmniLight3D { LightColor = new Color(0.93f, 0.97f, 1f), LightEnergy = 1.1f, OmniRange = 9f, OmniAttenuation = 1.1f }; }

        /// <summary>Calm shows one still picture for a moment instead of moving cameras.</summary>
        public void Play(bool prologue, Shift s, bool calm, Action after)
        {
            leaving = prologue;
            shift = s;
            still = calm;
            done = after;
            time = walked = 0f;
            Active = Visible = true;
            Pt at = (leaving ? Start : Finish) + new Pt(0f, Along);
            angkot.Place = Space.Pose(at.x, 0.06f, at.z, 0f);
            angkot.ArmsAway = true;
            driver.Appear(Walker(0f), 0f);
            places.Clear();
            // people who wait on the platforms, some talk to each other
            float side = leaving ? 1f : -1f, z = (leaving ? 117f : 8856f) + Along;
            foreach (Vector3 p in new[] { new Vector3(17.3f, 0f, 90f), new Vector3(16.9f, 1.3f, 160f), new Vector3(17.4f, 2.3f, 10f), new Vector3(29.2f, 9f, -80f), new Vector3(29.0f, 10.4f, -100f) })
                places.Add(new KeyValuePair<Vector3, float>(Space.At(side * p.X, 0.37f, z + p.Y), Mathf.DegToRad(side * p.Z)));
            for (int i = 0; i < people.Count; i++) people[i].Appear(places[i].Key, places[i].Value);
            lampA.Position = Space.At(at.x + 1.6f, 3.7f, at.z + 3.5f);
            lampB.Position = Space.At(at.x + 1.2f, 3.7f, at.z - 6f);
        }

        public void Skip() { if (Active && time > 0.4f) End(); }

        void End()
        {
            Active = Visible = false;
            angkot.Place = null;
            angkot.ArmsAway = false;
            Action next = done;
            done = delegate { };
            next();
        }

        /// <summary>Where the driver is after so many metres on foot. The door of the driver is on the right.</summary>
        Vector3 Walker(float metres)
        {
            if (leaving) return Space.At(Mathf.Lerp(23.9f, 23.45f, Mathf.Clamp(metres / 6f, 0f, 1f)), 0.06f, 120.6f + Along + metres);
            return Space.At(-18.35f + 0.02f * metres, 0.06f, 8846.4f + Along + metres);
        }

        /// <summary>After the angkot has its place for this picture. False when the scene has just ended.</summary>
        public bool Refresh(Camera3D camera, Vector2 screen, float dt)
        {
            time += dt;
            float length = still ? 2.6f : leaving ? PrologueTime : EpilogueTime;
            if (time > length)
            {
                End();
                return false;
            }
            Cut[] cuts = leaving ? Leaving : Arriving;
            int now = 0;
            while (!still && now + 1 < cuts.Length && time >= cuts[now + 1].Start) now++;
            Cut cut = cuts[now];
            float end = now + 1 < cuts.Length ? cuts[now + 1].Start : length, t = still ? 0.5f : (time - cut.Start) / (end - cut.Start);
            float slow = dt * cut.Slow;
            // slow motion: the walk itself is slower, not only shorter
            bool walks = !still && (leaving ? walked < 6.9f : time > 1.3f);
            if (walks) walked += slow * 1.35f;
            // from the first picture to the shoes a few steps are left out
            if (leaving && now == 1 && walked < 2.9f || leaving && now == 2 && walked < 5.2f)
            {
                walked = now == 1 ? 2.9f : 5.2f;
                driver.Appear(Walker(walked), 0f);
            }
            float faces = leaving ? walked < 6.9f ? 0f : -90f : 0f;
            driver.Stand(Walker(walked), Mathf.DegToRad(faces), slow, false);
            for (int i = 0; i < people.Count; i++) people[i].Stand(places[i].Key, places[i].Value, slow, false);

            Vector3 eye = cut.Eye.Lerp(cut.EyeEnd, t), at = cut.At.Lerp(cut.AtEnd, t), along = Space.At(0f, 0f, Along);
            bool wide = screen.X > screen.Y;
            camera.Fov = cut.Fov * (wide ? 0.72f : 1f);
            camera.Near = 0.08f;
            camera.Transform = new Transform3D(Basis.LookingAt(at - eye), eye + along);
            return true;
        }

        /// <summary>Place and time at the lower left, dark only while one picture follows another.</summary>
        public void Draw(Pen pen, HudLayout layout)
        {
            if (shift == null) return;
            float length = still ? 2.6f : leaving ? PrologueTime : EpilogueTime, dark = Mathf.Max(1f - time / Fade, 1f - (length - time) / Fade);
            pen.EdgeShade(layout.Sideways ? 150f : 260f, false, 0.6f);
            float x = 28f, y = layout.Height - (layout.Sideways ? 96f : 150f);
            if (leaving && time < 6.0f || still && leaving)
            {
                pen.Display(shift.Map.start, x, y, 34f, Pen.Ivory);
                pen.Text(shift.Clock.DayName + " " + shift.Clock.Text + ", rit " + shift.Rit + " menuju " + shift.Map.call, x, y + 42f, 12f, Pen.Amber, true);
            }
            else if (leaving)
            {
                Level level = shift.Level;
                pen.Display("Level " + level.Number + ", " + level.Name.ToLowerInvariant(), x, y, 34f, Pen.Ivory);
                pen.Text(level.Rivals + " sopir lain berebut penumpang yang sama", x, y + 42f, 12f, Pen.Amber, true);
            }
            else
            {
                pen.Display(shift.Map.finish, x, y, 34f, Pen.Ivory);
                pen.Text(shift.Clock.DayName + " " + shift.Clock.Text + ", " + shift.Taken + " penumpang naik di rit ini", x, y + 42f, 12f, Pen.Amber, true);
            }
            pen.Text("Ketuk untuk lewati", x, y + 64f, 9f, Pen.Fade(Pen.Ivory, 0.7f));
            if (dark > 0f) pen.Veil(Mathf.Min(1f, dark));
        }
    }
}
