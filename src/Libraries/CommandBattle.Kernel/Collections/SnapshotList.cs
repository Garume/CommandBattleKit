using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly record struct SnapshotList<T> : IReadOnlyList<T>
{
    private const int InlineCapacity = 64;

    private readonly InlineItems _items;
    private readonly T[]? _overflow;

    private SnapshotList(
        int count,
        InlineItems items,
        T[]? overflow = null)
    {
        Count = count;
        _items = items;
        _overflow = overflow;
    }

    public int Count { get; }

    internal bool HasOverflow => _overflow is not null;

    internal bool UsesSameStorageAs(SnapshotList<T> other)
    {
        return Count == other.Count && ReferenceEquals(_overflow, other._overflow);
    }

    public T this[int index]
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

    public static SnapshotList<T> From(IReadOnlyList<T> source)
    {
        if (source.Count == 0)
        {
            return default;
        }

        var items = default(InlineItems);
        var inlineCount = Math.Min(source.Count, InlineCapacity);
        for (var i = 0; i < inlineCount; i++)
        {
            items[i] = source[i];
        }

        return source.Count <= InlineCapacity
            ? new SnapshotList<T>(source.Count, items)
            : FromLarge(source, items);
    }

    private static SnapshotList<T> FromLarge(IReadOnlyList<T> source, InlineItems items)
    {
        var overflow = new T[source.Count - InlineCapacity];
        for (var i = InlineCapacity; i < source.Count; i++)
        {
            overflow[i - InlineCapacity] = source[i];
        }

        return new SnapshotList<T>(source.Count, items, overflow);
    }

    internal struct Builder
    {
        private InlineItems _items;
        private T[]? _overflow;

        public int Count { get; private set; }

        public void Add(T item)
        {
            if (Count < InlineCapacity)
            {
                _items[Count] = item;
            }
            else
            {
                var overflowIndex = Count - InlineCapacity;
                EnsureOverflowCapacity(overflowIndex + 1);
                _overflow![overflowIndex] = item;
            }

            Count++;
        }

        public SnapshotList<T> ToSnapshotList()
        {
            return Count == 0 ? default : new SnapshotList<T>(Count, _items, _overflow);
        }

        private void EnsureOverflowCapacity(int requiredCapacity)
        {
            if (_overflow is { Length: var length } && length >= requiredCapacity)
            {
                return;
            }

            var replacement = new T[Math.Max(requiredCapacity, Math.Max(1, (_overflow?.Length ?? 0) * 2))];
            if (_overflow is not null)
            {
                Array.Copy(_overflow, replacement, _overflow.Length);
            }

            _overflow = replacement;
        }
    }

#if NETSTANDARD2_1
    private struct InlineItems
    {
        private T[]? _items;

        public T this[int index]
        {
            get => _items![index];
            set
            {
                _items ??= new T[InlineCapacity];
                _items[index] = value;
            }
        }
    }
#else
    [InlineArray(InlineCapacity)]
    private struct InlineItems
    {
        private T _element0;
    }
#endif

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public struct Enumerator : IEnumerator<T>
    {
        private readonly SnapshotList<T> _source;
        private int _index;

        internal Enumerator(SnapshotList<T> source)
        {
            _source = source;
            _index = -1;
            Current = default!;
        }

        public T Current { get; private set; }

        object? System.Collections.IEnumerator.Current => Current;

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
            Current = default!;
        }

        public void Dispose()
        {
        }
    }
}
