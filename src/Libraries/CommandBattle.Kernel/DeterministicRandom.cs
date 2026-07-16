namespace CommandBattle.Kernel;

public interface IRandomSource
{
    ulong DrawCount { get; }
    int NextInt(int minInclusive, int maxExclusive);
}

public sealed class DeterministicRandomSource : IRandomSource
{
    private ulong _state;

    public DeterministicRandomSource(ulong seed)
    {
        _state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
    }

    public ulong DrawCount { get; private set; }

    public int NextInt(int minInclusive, int maxExclusive)
    {
        if (minInclusive >= maxExclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(maxExclusive), "maxExclusive must be greater than minInclusive.");
        }

        var range = (uint)(maxExclusive - minInclusive);
        var value = NextUInt();
        return minInclusive + (int)(value % range);
    }

    private uint NextUInt()
    {
        var x = _state;
        x ^= x << 7;
        x ^= x >> 9;
        _state = x;
        DrawCount++;
        return (uint)(x & 0xFFFF_FFFF);
    }
}
