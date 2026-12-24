namespace Angkot3D
{
    public enum Light { Red, Yellow, Green }

    /// <summary>Two phase traffic light at the junction: Kapten Muslihat, then the cross street.</summary>
    public sealed class SignalController
    {
        public const float MainGreen = 15f, Yellow = 3f, AllRed = 2f, CrossGreen = 12f;
        public const float Cycle = MainGreen + CrossGreen + 2f * (Yellow + AllRed);

        /// <summary>Seconds into the cycle. 0 is the start of green for the main road.</summary>
        public float Time { get; private set; }
        public Light Main { get { return Phase(Time, MainGreen); } }
        public Light Cross { get { return Phase(Time - MainGreen - Yellow - AllRed, CrossGreen); } }
        /// <summary>Seconds since the main road last turned red, or -1 while it is not red.</summary>
        public float MainRedFor { get { return Main == Light.Red ? Time - MainGreen - Yellow : -1f; } }
        public float MainRedLeft { get { return Main == Light.Red ? Cycle - Time : 0f; } }

        public SignalController(float start = 0f) { Time = start % Cycle; }
        public void Step(float dt) { Time = (Time + dt) % Cycle; }
        public Light Of(string group) { return group == "main" ? Main : Cross; }

        static Light Phase(float t, float green)
        {
            if (t < 0f || t >= green + Yellow) return Light.Red;
            return t < green ? Light.Green : Light.Yellow;
        }
    }
}
