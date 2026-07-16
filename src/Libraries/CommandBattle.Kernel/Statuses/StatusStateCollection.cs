using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly struct StatusStateCollection : IReadOnlyList<StatusState>
{
    private readonly ActorState? _owner;

    internal StatusStateCollection(ActorState owner)
    {
        _owner = owner;
    }

    public int Count => _owner?.StatusCount ?? 0;

    public int Capacity => _owner?.StatusCapacity ?? 0;

    public StatusState this[int index]
    {
        get => Owner.GetStatus(index);
        set => Owner.SetStatus(index, value);
    }

    private ActorState Owner => _owner ?? throw new InvalidOperationException("Status collection is not bound to an actor.");

    public void Add(StatusState status)
    {
        Owner.AddStatus(status);
    }

    public void Clear()
    {
        _owner?.ClearStatuses();
    }

    public void RemoveAt(int index)
    {
        Owner.RemoveStatusAt(index);
    }

    public void Set(int index, StatusState status)
    {
        Owner.SetStatus(index, status);
    }

    public Enumerator GetEnumerator() => new(_owner);

    IEnumerator<StatusState> IEnumerable<StatusState>.GetEnumerator() => GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public struct Enumerator : IEnumerator<StatusState>
    {
        private readonly ActorState? _owner;
        private int _index;

        internal Enumerator(ActorState? owner)
        {
            _owner = owner;
            _index = -1;
            Current = default;
        }

        public StatusState Current { get; private set; }

        object System.Collections.IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (_owner is null)
            {
                return false;
            }

            _index++;
            if (_index >= _owner.StatusCount)
            {
                return false;
            }

            Current = _owner.GetStatus(_index);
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
