using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public sealed class LegalCommandBuffer : IReadOnlyList<LegalCommand>
{
    private const int InlineCapacity = 3;

    private InlineItems _items;
    private LegalCommand[]? _overflow;

    public LegalCommandBuffer(int capacity)
    {
        if (capacity > InlineCapacity)
        {
            _overflow = new LegalCommand[capacity - InlineCapacity];
        }
    }

    public int Count { get; private set; }

    public LegalCommand this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return index < InlineCapacity
                ? _items[index]
                : _overflow![index - InlineCapacity];
        }
    }

    public void Add(LegalCommand command)
    {
        EnsureCapacity(Count + 1);
        SetAt(Count, command);
        Count++;
    }

    public void Clear()
    {
        Count = 0;
    }

    private int Capacity => InlineCapacity + (_overflow?.Length ?? 0);

    private void EnsureCapacity(int requiredCapacity)
    {
        if (requiredCapacity <= Capacity)
        {
            return;
        }

        var requiredOverflowCapacity = requiredCapacity - InlineCapacity;
        var replacement = new LegalCommand[Math.Max(requiredOverflowCapacity, Math.Max(1, (_overflow?.Length ?? 0) * 2))];
        if (_overflow is not null)
        {
            Array.Copy(_overflow, replacement, _overflow.Length);
        }

        _overflow = replacement;
    }

    private void SetAt(int index, LegalCommand command)
    {
        if (index < InlineCapacity)
        {
            _items[index] = command;
            return;
        }

        _overflow![index - InlineCapacity] = command;
    }

#if NETSTANDARD2_1
    private struct InlineItems
    {
        private LegalCommand[]? _items;

        public LegalCommand this[int index]
        {
            get => _items![index];
            set
            {
                _items ??= new LegalCommand[InlineCapacity];
                _items[index] = value;
            }
        }
    }
#else
    [InlineArray(InlineCapacity)]
    private struct InlineItems
    {
        private LegalCommand _element0;
    }
#endif

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<LegalCommand> IEnumerable<LegalCommand>.GetEnumerator() => GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public struct Enumerator : IEnumerator<LegalCommand>
    {
        private readonly LegalCommandBuffer _source;
        private int _index;

        internal Enumerator(LegalCommandBuffer source)
        {
            _source = source;
            _index = -1;
            Current = default;
        }

        public LegalCommand Current { get; private set; }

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
