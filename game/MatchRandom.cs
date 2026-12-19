using System.Numerics;

namespace Prismfront;

/// <summary>Replay-compatible xoroshiro64**. All operations wrap at 32 bits.</summary>
internal sealed class MatchRandom
{
    private uint _s0;
    private uint _s1;

    public MatchRandom(long seed)
    {
        unchecked
        {
            _s0 = (uint)(seed >> 32);
            _s1 = (uint)seed;
            foreach (uint key in new uint[] { 0x9e3779b9, 0x85ebca6b, 0xc2b2ae35, 0x27d4eb2f })
            {
                uint z = _s1 + key;
                z = (z ^ (z >> 16)) * 0x21f0aaad;
                z = (z ^ (z >> 15)) * 0x735a2d97;
                (_s0, _s1) = (_s1, _s0 ^ z ^ (z >> 15));
            }
            _s1 |= 1;
        }
    }

    internal uint NextWord()
    {
        uint result = unchecked(BitOperations.RotateLeft(_s0 * 0x9e3779bb, 5) * 5);
        _s1 ^= _s0;
        _s0 = BitOperations.RotateLeft(_s0, 26) ^ _s1 ^ (_s1 << 9);
        _s1 = BitOperations.RotateLeft(_s1, 13);
        return result;
    }

    public int Next(int bound)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bound);
        const long width = 1L << 32;
        long limit = width - width % bound;
        uint value;
        do value = NextWord(); while (value >= limit);
        return (int)(value % bound);
    }

    public void Shuffle<T>(List<T> ids)
    {
        for (int i = ids.Count - 1; i > 0; i--)
        {
            int j = Next(i + 1);
            (ids[i], ids[j]) = (ids[j], ids[i]);
        }
    }
}
