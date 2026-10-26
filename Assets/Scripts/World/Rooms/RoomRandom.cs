// Small seeded random generator (xorshift32). One is made per block or room from its coordinates,
// so a place never depends on what was generated before it.
public struct RoomRandom
{
    uint state;

    public RoomRandom(uint seed)
    {
        state = seed == 0 ? 1u : seed;   // xorshift gets stuck on zero
        Next();
        Next();
    }

    public uint Next()
    {
        unchecked
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }
    }

    // min inclusive, maxExclusive exclusive
    public int Range(int min, int maxExclusive)
    {
        if (maxExclusive <= min) return min;
        return min + (int)(Next() % (uint)(maxExclusive - min));
    }

    public float Value() => (Next() & 0xFFFFFF) / 16777216f;

    public bool Chance(float probability) => Value() < probability;

    // Same inputs always give the same output, also for negative numbers.
    public static uint Hash(int a, int b, int c)
    {
        unchecked
        {
            uint h = (uint)c * 0x9E3779B1u + 0x7F4A7C15u;
            h = (h ^ (uint)a) * 0x85EBCA6Bu;
            h ^= h >> 15;
            h = (h ^ (uint)b) * 0xC2B2AE35u;
            h ^= h >> 13;
            h *= 0x9E3779B1u;
            return h ^ (h >> 16);
        }
    }

    public static uint Hash(int a, int b, int c, int d) => Hash((int)Hash(a, b, c), d, 0x51ED);
}
