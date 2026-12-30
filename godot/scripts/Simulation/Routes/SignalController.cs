namespace Angkot3D
{
    public enum Light { Red, Yellow, Green }

    /// <summary>Clock of all two phase traffic lights. Each junction runs the same cycle with its own offset.</summary>
    public sealed class SignalController
    {
        public const float MainGreen = 18f, Yellow = 3f, AllRed = 2f, CrossGreen = 11f;
        public const float Cycle = MainGreen + CrossGreen + 2f * (Yellow + AllRed);

        /// <summary>Seconds into the cycle. 0 is the start of green for the route at a light without offset.</summary>
        public float Time { get; private set; }

        public SignalController(float start = 0f) { Time = start % Cycle; }
        public void Step(float dt) { Time = (Time + dt) % Cycle; }

        float At(MapSignal s) { return (Time + s.offset) % Cycle; }
        /// <summary>The light for the route and the traffic against it.</summary>
        public Light Main(MapSignal s) { return Phase(At(s), MainGreen); }
        public Light Cross(MapSignal s) { return Phase(At(s) - MainGreen - Yellow - AllRed, CrossGreen); }
        public Light Of(MapSignal s, bool cross) { return cross ? Cross(s) : Main(s); }
        /// <summary>Seconds since the route last turned red, or -1 while it is not red.</summary>
        public float RedFor(MapSignal s) { return Main(s) == Light.Red ? At(s) - MainGreen - Yellow : -1f; }
        public float RedLeft(MapSignal s) { return Main(s) == Light.Red ? Cycle - At(s) : 0f; }

        static Light Phase(float t, float green)
        {
            if (t < 0f || t >= green + Yellow) return Light.Red;
            return t < green ? Light.Green : Light.Yellow;
        }
    }
}
