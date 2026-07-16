using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public sealed class RejectedCommandLog : IReadOnlyList<RejectedCommandRecord>
{
    public static RejectedCommandLog Empty { get; } = new(1);

    private readonly int _capacity;
    private int _count;
    private int _nextIndex;
    private RejectedCommandRecord _item0;
    private readonly RejectedCommandRecord[]? _overflow;

    public RejectedCommandLog(int capacity)
    {
        _capacity = Math.Max(1, capacity);
        if (_capacity > 1)
        {
            _overflow = new RejectedCommandRecord[_capacity - 1];
        }
    }

    public int Count => _count;
    public int Capacity => _capacity;

    public RejectedCommandRecord this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return GetAt(index);
        }
    }

    internal void Record(RejectedCommandRecord record)
    {
        if (_count < _capacity)
        {
            SetAt(_count, record);
            _count++;
            return;
        }

        SetAt(_nextIndex, record);
        _nextIndex = (_nextIndex + 1) % _capacity;
    }

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<RejectedCommandRecord> IEnumerable<RejectedCommandRecord>.GetEnumerator() => GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    private RejectedCommandRecord GetAt(int index)
    {
        return index switch
        {
            0 => _item0,
            _ => _overflow![index - 1]
        };
    }

    private void SetAt(int index, RejectedCommandRecord record)
    {
        switch (index)
        {
            case 0:
                _item0 = record;
                break;
            default:
                _overflow![index - 1] = record;
                break;
        }
    }

    public struct Enumerator : IEnumerator<RejectedCommandRecord>
    {
        private readonly RejectedCommandLog _owner;
        private int _index;

        internal Enumerator(RejectedCommandLog owner)
        {
            _owner = owner;
            _index = -1;
            Current = default;
        }

        public RejectedCommandRecord Current { get; private set; }

        object System.Collections.IEnumerator.Current => Current;

        public bool MoveNext()
        {
            var next = _index + 1;
            if (next >= _owner._count)
            {
                return false;
            }

            _index = next;
            Current = _owner.GetAt(next);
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
