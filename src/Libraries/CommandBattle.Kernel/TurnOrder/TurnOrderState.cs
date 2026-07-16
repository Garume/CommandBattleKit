using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

internal sealed class TurnOrderState : IReadOnlyList<ActorId>
{
    private ActorId _first;
    private ActorId _second;
    private ActorId _third;
    private ActorId _fourth;
    private ActorId[]? _overflow;

    public TurnOrderState(int capacity)
    {
        if (capacity > 4)
        {
            _overflow = new ActorId[capacity - 4];
        }
    }

    public int Count { get; private set; }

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
        set
        {
            if ((uint)index >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            switch (index)
            {
                case 0:
                    _first = value;
                    break;
                case 1:
                    _second = value;
                    break;
                case 2:
                    _third = value;
                    break;
                case 3:
                    _fourth = value;
                    break;
                default:
                    _overflow![index - 4] = value;
                    break;
            }
        }
    }

    public void Add(ActorId actorId)
    {
        EnsureCapacity(Count + 1);
        switch (Count)
        {
            case 0:
                _first = actorId;
                break;
            case 1:
                _second = actorId;
                break;
            case 2:
                _third = actorId;
                break;
            case 3:
                _fourth = actorId;
                break;
            default:
                _overflow![Count - 4] = actorId;
                break;
        }

        Count++;
    }

    public static TurnOrderState From(IReadOnlyList<ActorId> source)
    {
        if (source is TurnOrderState existing)
        {
            return existing;
        }

        var result = new TurnOrderState(source.Count);
        for (var i = 0; i < source.Count; i++)
        {
            result.Add(source[i]);
        }

        return result;
    }

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<ActorId> IEnumerable<ActorId>.GetEnumerator() => GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    private void EnsureCapacity(int requiredCapacity)
    {
        if (requiredCapacity <= 4)
        {
            return;
        }

        var requiredOverflowCapacity = requiredCapacity - 4;
        if (_overflow is { Length: var length } && length >= requiredOverflowCapacity)
        {
            return;
        }

        var replacement = new ActorId[Math.Max(requiredOverflowCapacity, Math.Max(1, _overflow?.Length * 2 ?? 0))];
        if (_overflow is not null)
        {
            Array.Copy(_overflow, replacement, _overflow.Length);
        }

        _overflow = replacement;
    }

    public struct Enumerator : IEnumerator<ActorId>
    {
        private readonly TurnOrderState _source;
        private int _index;

        internal Enumerator(TurnOrderState source)
        {
            _source = source;
            _index = -1;
            Current = default;
        }

        public ActorId Current { get; private set; }

        object System.Collections.IEnumerator.Current => Current;

        public bool MoveNext()
        {
            _index++;
            if (_index >= _source.Count)
            {
                return false;
            }

            Current = _source[_index];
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
