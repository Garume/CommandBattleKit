using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public sealed class ActorState
{
    private const byte SideEnemiesFlag = 1 << 0;
    private const byte IsDefendingFlag = 1 << 1;
    private const byte IsActiveFlag = 1 << 2;

    public ActorState(ActorSetup setup, int statusCapacity = BattleStateBufferProfile.DefaultStatusCapacity)
    {
        ActorId = setup.ActorId;
        Name = setup.Name;
        SetActorFlag(SideEnemiesFlag, setup.Side == TeamSide.Enemies);
        MaxHp = setup.MaxHp;
        Hp = setup.MaxHp;
        MaxMp = setup.MaxMp;
        Mp = setup.MaxMp;
        Attack = setup.Attack;
        Defense = setup.Defense;
        Speed = setup.Speed;
        Skills = setup.Skills;
        Position = setup.Position ?? new BattlePosition(setup.IsActive ? PositionZone.Active : PositionZone.Reserve, 0, 0);
        IsActive = setup.IsActive;
        if (setup.MaxToughness != 0 || setup.MaxEnergy != 0)
        {
            var extra = ExtraStorage;
            extra.MaxToughness = setup.MaxToughness;
            extra.Toughness = setup.MaxToughness;
            extra.MaxEnergy = setup.MaxEnergy;
            extra.Energy = Math.Min(setup.MaxEnergy, setup.InitialEnergy);
        }

        if (setup.Resources is { Count: > 0 } resources)
        {
            var extra = ExtraStorage;
            extra.Resources = new ResourceState[resources.Count];
            for (var i = 0; i < resources.Count; i++)
            {
                var resource = NormalizeResource(resources[i]);
                if (FindResourceIndex(resource.ResourceId) >= 0)
                {
                    throw new ArgumentException($"Actor '{ActorId.Value}' defines duplicate resource '{resource.ResourceId.Value}'.", nameof(setup));
                }

                extra.Resources[i] = resource;
                _resourceCount++;
            }
        }

        statusCapacity = Math.Max(0, statusCapacity);
        if (statusCapacity > 1)
        {
            ExtraStorage.Overflow = new StatusState[statusCapacity - 1];
        }

    }

    public ActorId ActorId { get; }
    public string Name { get; }
    public TeamSide Side => HasActorFlag(SideEnemiesFlag) ? TeamSide.Enemies : TeamSide.Heroes;
    public int MaxHp { get; }
    public int Hp { get; internal set; }
    public int MaxMp { get; }
    public int Mp { get; internal set; }
    public int Attack { get; }
    public int Defense { get; }
    public int Speed { get; }
    public bool IsDefending
    {
        get => HasActorFlag(IsDefendingFlag);
        internal set => SetActorFlag(IsDefendingFlag, value);
    }

    public BattlePosition Position
    {
        get => new((PositionZone)_positionZone, _positionRow, _positionSlot);
        internal set
        {
            _positionZone = (byte)value.Zone;
            _positionRow = value.Row;
            _positionSlot = value.Slot;
        }
    }

    public bool IsActive
    {
        get => HasActorFlag(IsActiveFlag);
        internal set => SetActorFlag(IsActiveFlag, value);
    }

    public int MaxToughness => _extraStorage?.MaxToughness ?? 0;
    public int Toughness
    {
        get => _extraStorage?.Toughness ?? 0;
        internal set
        {
            if (value != 0 || _extraStorage is not null)
            {
                ExtraStorage.Toughness = value;
            }
        }
    }

    public int MaxEnergy => _extraStorage?.MaxEnergy ?? 0;
    public int Energy
    {
        get => _extraStorage?.Energy ?? 0;
        internal set
        {
            if (value != 0 || _extraStorage is not null)
            {
                ExtraStorage.Energy = value;
            }
        }
    }

    public IReadOnlyList<SkillDefinition> Skills { get; }
    public StatusStateCollection Statuses => new(this);
    public ResourceStateCollection Resources => new(this);
    private byte _actorFlags;
    private byte _positionZone;
    private int _positionRow;
    private int _positionSlot;
    private int _statusCount;
    private int _resourceCount;
    private StatusState _firstStatus;
    private ActorExtraStorage? _extraStorage;
    public bool IsAlive => Hp > 0;

    internal int StatusCount => _statusCount;

    internal int ResourceCount => _resourceCount;

    internal int StatusCapacity => _extraStorage?.Overflow is { Length: var length }
        ? length + 1
        : _statusCount > 0 ? 1 : 0;

    internal StatusState GetStatus(int index)
    {
        if ((uint)index >= (uint)_statusCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return index == 0
            ? _firstStatus
            : _extraStorage!.Overflow![index - 1];
    }

    internal void SetStatus(int index, StatusState status)
    {
        if ((uint)index >= (uint)_statusCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        if (index == 0)
        {
            _firstStatus = status;
            return;
        }

        _extraStorage!.Overflow![index - 1] = status;
    }

    internal void AddStatus(StatusState status)
    {
        if (_statusCount == 0)
        {
            _firstStatus = status;
            _statusCount = 1;
            return;
        }

        EnsureStatusOverflowCapacity(_statusCount);
        _extraStorage!.Overflow![_statusCount - 1] = status;
        _statusCount++;
    }

    internal void ClearStatuses()
    {
        if (_statusCount == 0)
        {
            return;
        }

        _firstStatus = default;
        if (_extraStorage?.Overflow is { } overflow && _statusCount > 1)
        {
            Array.Clear(overflow, 0, _statusCount - 1);
        }

        _statusCount = 0;
    }

    internal void RemoveStatusAt(int index)
    {
        if ((uint)index >= (uint)_statusCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        if (_statusCount == 1)
        {
            _firstStatus = default;
            _statusCount = 0;
            return;
        }

        if (index == 0)
        {
            _firstStatus = _extraStorage!.Overflow![0];
            index = 1;
        }

        for (var i = index; i < _statusCount - 1; i++)
        {
            _extraStorage!.Overflow![i - 1] = _extraStorage.Overflow[i];
        }

        _extraStorage!.Overflow![_statusCount - 2] = default;
        _statusCount--;
    }

    internal ResourceState GetResource(int index)
    {
        if ((uint)index >= (uint)_resourceCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return _extraStorage!.Resources![index];
    }

    public bool TryGetResource(ResourceId resourceId, out ResourceState resource)
    {
        var index = FindResourceIndex(resourceId);
        if (index >= 0)
        {
            resource = _extraStorage!.Resources![index];
            return true;
        }

        resource = default;
        return false;
    }

    public int GetResourceCurrent(ResourceId resourceId)
    {
        return TryGetResource(resourceId, out var resource) ? resource.Current : 0;
    }

    public int GetResourceMax(ResourceId resourceId)
    {
        return TryGetResource(resourceId, out var resource) ? resource.Max : 0;
    }

    internal void ChangeResource(ResourceId resourceId, int amount)
    {
        var index = FindResourceIndex(resourceId);
        if (index < 0)
        {
            AddResource(new ResourceState(resourceId, Math.Max(0, amount), 0));
            return;
        }

        var resources = _extraStorage!.Resources!;
        var current = resources[index];
        var next = current.Current + amount;
        if (current.Max > 0)
        {
            next = Math.Clamp(next, 0, current.Max);
        }
        else
        {
            next = Math.Max(0, next);
        }

        resources[index] = current with { Current = next };
    }

    internal void SetResource(ResourceId resourceId, int current)
    {
        var index = FindResourceIndex(resourceId);
        if (index < 0)
        {
            AddResource(new ResourceState(resourceId, Math.Max(0, current), 0));
            return;
        }

        var resources = _extraStorage!.Resources!;
        var resource = resources[index];
        var next = resource.Max > 0
            ? Math.Clamp(current, 0, resource.Max)
            : Math.Max(0, current);
        resources[index] = resource with { Current = next };
    }

    private int FindResourceIndex(ResourceId resourceId)
    {
        if (_resourceCount == 0)
        {
            return -1;
        }

        var resources = _extraStorage!.Resources!;
        for (var i = 0; i < _resourceCount; i++)
        {
            if (resources[i].ResourceId == resourceId)
            {
                return i;
            }
        }

        return -1;
    }

    private void AddResource(ResourceState resource)
    {
        var extra = ExtraStorage;
        var resources = extra.Resources;
        if (resources is null || resources.Length == 0)
        {
            extra.Resources = [NormalizeResource(resource)];
            _resourceCount = 1;
            return;
        }

        if (_resourceCount >= resources.Length)
        {
            Array.Resize(ref resources, Math.Max(_resourceCount + 1, resources.Length * 2));
            extra.Resources = resources;
        }

        resources[_resourceCount++] = NormalizeResource(resource);
    }

    private static ResourceState NormalizeResource(ResourceState resource)
    {
        var current = resource.Max > 0
            ? Math.Clamp(resource.Current, 0, resource.Max)
            : Math.Max(0, resource.Current);
        return resource with { Current = current };
    }

    private void EnsureStatusOverflowCapacity(int requiredTotalCapacity)
    {
        var requiredOverflowCapacity = requiredTotalCapacity - 1;
        if (requiredOverflowCapacity <= 0 || _extraStorage?.Overflow is { Length: var length } && length >= requiredOverflowCapacity)
        {
            return;
        }

        var currentOverflow = _extraStorage?.Overflow;
        var newCapacity = Math.Max(requiredOverflowCapacity, Math.Max(1, currentOverflow?.Length * 2 ?? 0));
        var replacement = new StatusState[newCapacity];
        if (currentOverflow is not null)
        {
            Array.Copy(currentOverflow, replacement, currentOverflow.Length);
        }

        ExtraStorage.Overflow = replacement;
    }

    public List<StatusView> ReuseStatusViewBuffer()
    {
        var storage = ExtraStorage;
        storage.ViewBuffer ??= new List<StatusView>(Math.Max(StatusCapacity, Statuses.Count));
        storage.ViewBuffer.Clear();
        return storage.ViewBuffer;
    }

    private bool HasActorFlag(byte flag) => (_actorFlags & flag) != 0;

    private void SetActorFlag(byte flag, bool value)
    {
        if (value)
        {
            _actorFlags |= flag;
        }
        else
        {
            _actorFlags &= (byte)~flag;
        }
    }

    private ActorExtraStorage ExtraStorage => _extraStorage ??= new ActorExtraStorage();

    private sealed class ActorExtraStorage
    {
        public StatusState[]? Overflow;
        public List<StatusView>? ViewBuffer;
        public int MaxToughness;
        public int Toughness;
        public int MaxEnergy;
        public int Energy;
        public ResourceState[]? Resources;
    }
}
