using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly record struct ActorIdSnapshotList : IReadOnlyList<ActorId>
{
    private readonly ActorId _first;
    private readonly ActorId _second;
    private readonly ActorId _third;
    private readonly ActorId _fourth;
    private readonly ActorId[]? _overflow;

    private ActorIdSnapshotList(
        int count,
        ActorId first,
        ActorId second = default,
        ActorId third = default,
        ActorId fourth = default,
        ActorId[]? overflow = null)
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

    public ActorId this[int index]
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

    public static ActorIdSnapshotList From(IReadOnlyList<ActorId> source)
    {
        return source.Count switch
        {
            0 => default,
            1 => new ActorIdSnapshotList(1, source[0]),
            2 => new ActorIdSnapshotList(2, source[0], source[1]),
            3 => new ActorIdSnapshotList(3, source[0], source[1], source[2]),
            4 => new ActorIdSnapshotList(4, source[0], source[1], source[2], source[3]),
            _ => FromLarge(source)
        };
    }

    private static ActorIdSnapshotList FromLarge(IReadOnlyList<ActorId> source)
    {
        var overflow = new ActorId[source.Count - 4];
        for (var i = 4; i < source.Count; i++)
        {
            overflow[i - 4] = source[i];
        }

        return new ActorIdSnapshotList(source.Count, source[0], source[1], source[2], source[3], overflow);
    }

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<ActorId> IEnumerable<ActorId>.GetEnumerator() => GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public struct Enumerator : IEnumerator<ActorId>
    {
        private readonly ActorIdSnapshotList _source;
        private int _index;

        internal Enumerator(ActorIdSnapshotList source)
        {
            _source = source;
            _index = -1;
            Current = default;
        }

        public ActorId Current { get; private set; }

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
