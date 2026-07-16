using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly struct EventLogBatch
{
    private readonly IReadOnlyList<BattleEvent>? _source;
    private readonly int _startIndex;
    private readonly BattleEvent _singleEvent;

    public EventLogBatch(IReadOnlyList<BattleEvent> events)
    {
        _source = events;
        _startIndex = 0;
        _singleEvent = default;
        Count = events.Count;
    }

    private EventLogBatch(IReadOnlyList<BattleEvent> source, int startIndex, int count)
    {
        _source = source;
        _startIndex = startIndex;
        _singleEvent = default;
        Count = count;
    }

    private EventLogBatch(BattleEvent singleEvent)
    {
        _source = null;
        _startIndex = 0;
        _singleEvent = singleEvent;
        Count = 1;
    }

    public int Count { get; }

    public BattleEvent this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return _source is null ? _singleEvent : _source[_startIndex + index];
        }
    }

    public IReadOnlyList<BattleEvent> Events
    {
        get
        {
            if (Count == 0)
            {
                return Array.Empty<BattleEvent>();
            }

            if (_source is not null && _startIndex == 0 && Count == _source.Count)
            {
                return _source;
            }

            var events = new List<BattleEvent>(Count);
            for (var i = 0; i < Count; i++)
            {
                events.Add(this[i]);
            }

            return events;
        }
    }

    public bool TryCopyTo(Span<BattleEvent> destination)
    {
        if (destination.Length < Count)
        {
            return false;
        }

        for (var i = 0; i < Count; i++)
        {
            destination[i] = this[i];
        }

        return true;
    }

    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator
    {
        private readonly EventLogBatch _batch;
        private int _index;

        internal Enumerator(EventLogBatch batch)
        {
            _batch = batch;
            _index = -1;
            Current = default;
        }

        public BattleEvent Current { get; private set; }

        public bool MoveNext()
        {
            var nextIndex = _index + 1;
            if (nextIndex >= _batch.Count)
            {
                return false;
            }

            Current = _batch[nextIndex];
            _index = nextIndex;
            return true;
        }
    }

    public static EventLogBatch Empty { get; } = new(Array.Empty<BattleEvent>());

    public static EventLogBatch One(BattleEvent singleEvent) => new(singleEvent);

    public static EventLogBatch FromSource(IReadOnlyList<BattleEvent> source, int startIndex, int count)
    {
        return count == 0 ? Empty : new EventLogBatch(source, startIndex, count);
    }
}
