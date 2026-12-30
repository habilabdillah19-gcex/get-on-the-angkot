namespace Angkot3D
{
    /// <summary>
    /// "Cek spion": the driver turns the head all the way round, sees the road behind through the rear window, and
    /// turns back to the road ahead. The angkot keeps rolling meanwhile, as in real life.
    /// </summary>
    public static class LookBack
    {
        /// <summary>Degrees from straight ahead. A person looks back over the shoulder, past the seats.</summary>
        public const float Angle = 178f;
        public const float Turn = 0.32f, Hold = 1.2f, Total = 2f * Turn + Hold;

        /// <summary>0 looks ahead, 1 looks back, for the seconds since the button was pressed.</summary>
        public static float Share(float seconds)
        {
            if (seconds < 0f || seconds >= Total) return 0f;
            float t = seconds < Turn ? seconds / Turn : seconds > Turn + Hold ? (Total - seconds) / Turn : 1f;
            return t * t * (3f - 2f * t);
        }

        /// <summary>Degrees to the right. With the left indicator on, the driver turns over the left shoulder.</summary>
        public static float Yaw(float seconds, TurnSignal side) { return Share(seconds) * (side == TurnSignal.Left ? -Angle : Angle); }
    }
}
