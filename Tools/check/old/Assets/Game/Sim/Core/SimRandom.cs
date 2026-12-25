namespace AgeOfVillages.Sim
{
    /// <summary>Deterministic xorshift32 generator. The only source of randomness in the simulation.</summary>
    public sealed class SimRandom
    {
        /// <summary>Current generator state; never 0.</summary>
        public uint State;

        public SimRandom(uint seed)
        {
            State = seed == 0 ? 1u : seed;
        }

        /// <summary>Returns an int in [0, maxExclusive). Returns 0 when maxExclusive is 1 or less.</summary>
        public int Next(int maxExclusive)
        {
            uint x = State;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            State = x;
            if (maxExclusive <= 1) return 0;
            return (int)(x % (uint)maxExclusive);
        }
    }
}
