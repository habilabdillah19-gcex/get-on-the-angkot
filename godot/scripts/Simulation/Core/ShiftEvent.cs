namespace Angkot3D
{
    public enum Tone { Info, Good, Warn, Bad }

    /// <summary>Something the player should see for a moment. The HUD fades it out.</summary>
    public readonly struct ShiftEvent
    {
        public readonly string Text, Detail;
        public readonly Tone Tone;
        public ShiftEvent(string text, Tone tone, string detail = "") { Text = text; Tone = tone; Detail = detail; }
    }
}
