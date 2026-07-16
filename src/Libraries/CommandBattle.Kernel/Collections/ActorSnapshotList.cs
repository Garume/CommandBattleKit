using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly record struct ActorSnapshotList : IReadOnlyList<ActorSnapshot>
{
    private readonly ActorSnapshot _first;
    private readonly ActorSnapshot _second;
    private readonly ActorSnapshot _third;
    private readonly ActorSnapshot _fourth;
    private readonly ActorSnapshot[]? _overflow;

    private ActorSnapshotList(
        int count,
        ActorSnapshot first,
        ActorSnapshot second = default,
        ActorSnapshot third = default,
        ActorSnapshot fourth = default,
        ActorSnapshot[]? overflow = null)
    {
        Count = count;
        _first = first;
        _second = second;
        _third = third;
        _fourth = fourth;
        _overflow = overflow;
    }

    public int Count { get; }

    internal bool HasOverflow => _overflow is not null;

    public ActorSnapshot this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return index switch
            {
                0 => _first,
                1 => _second,
                2 => _third,
                3 => _fourth,
                _ => _overflow![index - 4]
            };
        }
    }

    public static ActorSnapshotList From(IReadOnlyList<ActorSnapshot> source)
    {
        return source.Count switch
        {
            0 => default,
            1 => new ActorSnapshotList(1, source[0]),
            2 => new ActorSnapshotList(2, source[0], source[1]),
            3 => new ActorSnapshotList(3, source[0], source[1], source[2]),
            4 => new ActorSnapshotList(4, source[0], source[1], source[2], source[3]),
            _ => FromLarge(source)
        };
    }

    public static ActorSnapshotList One(ActorSnapshot first)
    {
        return new ActorSnapshotList(1, first);
    }

    public static ActorSnapshotList Two(ActorSnapshot first, ActorSnapshot second)
    {
        return new ActorSnapshotList(2, first, second);
    }

    public static ActorSnapshotList Three(ActorSnapshot first, ActorSnapshot second, ActorSnapshot third)
    {
        return new ActorSnapshotList(3, first, second, third);
    }

    public static ActorSnapshotList Four(ActorSnapshot first, ActorSnapshot second, ActorSnapshot third, ActorSnapshot fourth)
    {
        return new ActorSnapshotList(4, first, second, third, fourth);
    }

    public static ActorSnapshotList Large(
        int count,
        ActorSnapshot first,
        ActorSnapshot second,
        ActorSnapshot third,
        ActorSnapshot fourth,
        ActorSnapshot[] overflow)
    {
        return new ActorSnapshotList(count, first, second, third, fourth, overflow);
    }

    private static ActorSnapshotList FromLarge(IReadOnlyList<ActorSnapshot> source)
    {
        var overflow = new ActorSnapshot[source.Count - 4];
        for (var i = 4; i < source.Count; i++)
        {
            overflow[i - 4] = source[i];
        }

        return new ActorSnapshotList(source.Count, source[0], source[1], source[2], source[3], overflow);
    }

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<ActorSnapshot> IEnumerable<ActorSnapshot>.GetEnumerator() => GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public struct Enumerator : IEnumerator<ActorSnapshot>
    {
        private readonly ActorSnapshotList _source;
        private int _index;

        internal Enumerator(ActorSnapshotList source)
        {
            _source = source;
            _index = -1;
            Current = default;
        }

        public ActorSnapshot Current { get; private set; }

        object System.Collections.IEnumerator.Current => Current;

        public bool MoveNext()
        {
            var next = _index + 1;
            if (next >= _source.Count)
            {
                return false;
            }

            _index = next;
            Current = _source[next];
            return true;
        }

        public void Reset()
        {
            _index = -1;
            Current = default;
        }

        public void Dispose()
        {
        }
    }
}
