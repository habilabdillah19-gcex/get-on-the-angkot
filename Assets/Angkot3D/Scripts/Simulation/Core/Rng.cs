namespace Angkot3D
{
    /// <summary>Small seeded generator whose state can be saved, so a run can be replayed.</summary>
    public sealed class Rng
    {
        public uint State { get; private set; }

        public Rng(uint seed) { State = seed == 0 ? 2463534242u : seed; }

        public float Value()
        {
            uint x = State;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            State = x;
            return (x >> 8) / 16777216f;
        }

        public float Range(float min, float max) { return min + (max - min) * Value(); }
        public int Below(int count) { return (int)(Value() * count); }
        public bool Chance(float p) { return Value() < p; }
    }
}
