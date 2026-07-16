using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly struct ResourceStateCollection : IReadOnlyList<ResourceState>
{
    private readonly ActorState? _owner;

    internal ResourceStateCollection(ActorState owner)
    {
        _owner = owner;
    }

    public int Count => _owner?.ResourceCount ?? 0;

    public ResourceState this[int index] => Owner.GetResource(index);

    private ActorState Owner => _owner ?? throw new InvalidOperationException("Resource collection is not bound to an actor.");

    public Enumerator GetEnumerator() => new(_owner);

    IEnumerator<ResourceState> IEnumerable<ResourceState>.GetEnumerator() => GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public struct Enumerator : IEnumerator<ResourceState>
    {
        private readonly ActorState? _owner;
        private int _index;

        internal Enumerator(ActorState? owner)
        {
            _owner = owner;
            _index = -1;
            Current = default;
        }

        public ResourceState Current { get; private set; }

        object System.Collections.IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (_owner is null)
            {
                return false;
            }

            _index++;
            if (_index >= _owner.ResourceCount)
            {
                return false;
            }

            Current = _owner.GetResource(_index);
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
