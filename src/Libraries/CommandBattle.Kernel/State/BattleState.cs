using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public sealed class BattleState
{
    private const byte HasWinnerFlag = 1 << 0;
    private const byte WinnerEnemiesFlag = 1 << 1;
    private const byte HasTeamResourceHeroesFlag = 1 << 2;
    private const byte HasTeamResourceEnemiesFlag = 1 << 3;

    public BattleState(
        string battleId,
        IReadOnlyList<ActorState> actors,
        IReadOnlyList<ActorId> turnOrder,
        IReadOnlyDictionary<TeamSide, int>? teamResources = null,
        IReadOnlyList<TeamRuleResourceState>? ruleTeamResources = null,
        BattleStateBufferProfile? bufferProfile = null)
    {
        var profile = bufferProfile ?? BattleStateBufferProfile.Default;
        BattleId = battleId;
        Actors = CopyOrUseActorStates(actors);
        _turnOrder = TurnOrderState.From(turnOrder);
        CopyTeamResources(teamResources);
        CopyRuleTeamResources(ruleTeamResources);
        CommandHistory = new List<AcceptedCommandRecord>(profile.CommandHistoryCapacity);
        _rejectedCommandCapacity = profile.RejectedCommandCapacity;
        EventLog = new List<BattleEvent>(profile.EventLogCapacity);
        _legalCommandBuffer = new LegalCommandBuffer(profile.LegalCommandCapacity);
    }

    private static IReadOnlyList<ActorState> CopyOrUseActorStates(IReadOnlyList<ActorState> source)
    {
        return source is ActorState[] or List<ActorState>
            ? source
            : CopyActorStates(source);
    }

    private static ActorState[] CopyActorStates(IReadOnlyList<ActorState> source)
    {
        var result = new ActorState[source.Count];
        for (var i = 0; i < source.Count; i++)
        {
            result[i] = source[i];
        }

        return result;
    }

    private void CopyTeamResources(IReadOnlyDictionary<TeamSide, int>? source)
    {
        if (source is null || source.Count == 0)
        {
            return;
        }

        SetStateFlag(HasTeamResourceHeroesFlag, source.TryGetValue(TeamSide.Heroes, out _teamResourceHeroes));
        SetStateFlag(HasTeamResourceEnemiesFlag, source.TryGetValue(TeamSide.Enemies, out _teamResourceEnemies));
    }

    private void CopyRuleTeamResources(IReadOnlyList<TeamRuleResourceState>? source)
    {
        if (source is null || source.Count == 0)
        {
            return;
        }

        _ruleTeamResources = new TeamRuleResourceState[source.Count];
        for (var i = 0; i < source.Count; i++)
        {
            var resource = NormalizeTeamResource(source[i]);
            if (FindRuleTeamResourceIndex(resource.Side, resource.ResourceId) >= 0)
            {
                throw new ArgumentException($"Team '{resource.Side}' defines duplicate resource '{resource.ResourceId.Value}'.", nameof(source));
            }

            _ruleTeamResources[i] = resource;
            _ruleTeamResourceCount++;
        }
    }

    public string BattleId { get; }
    public BattlePhase Phase { get; internal set; } = BattlePhase.AwaitingCommand;
    public IReadOnlyList<ActorState> Actors { get; }
    public int TurnIndex { get; internal set; }
    public long StateVersion { get; internal set; }
    public long EventSequence { get; internal set; }
    public TeamSide? Winner
    {
        get => HasStateFlag(HasWinnerFlag)
            ? HasStateFlag(WinnerEnemiesFlag) ? TeamSide.Enemies : TeamSide.Heroes
            : null;
        internal set
        {
            if (value is { } side)
            {
                SetStateFlag(HasWinnerFlag, true);
                SetStateFlag(WinnerEnemiesFlag, side == TeamSide.Enemies);
            }
            else
            {
                SetStateFlag(HasWinnerFlag, false);
                SetStateFlag(WinnerEnemiesFlag, false);
            }
        }
    }

    public TeamResourceSnapshot TeamResources => TeamResourceSnapshot.Create(
        HasStateFlag(HasTeamResourceHeroesFlag),
        _teamResourceHeroes,
        HasStateFlag(HasTeamResourceEnemiesFlag),
        _teamResourceEnemies);
    public IReadOnlyList<TeamRuleResourceState> RuleTeamResources => _ruleTeamResources ?? Array.Empty<TeamRuleResourceState>();
    public IReadOnlyList<ActorId> TurnOrder => _turnOrder;
    public List<AcceptedCommandRecord> CommandHistory { get; }
    public RejectedCommandLog RejectedCommands => _runtimeStorage?.RejectedCommands ?? RejectedCommandLog.Empty;
    public List<BattleEvent> EventLog { get; }
    private readonly TurnOrderState _turnOrder;
    private byte _stateFlags;
    private int _teamResourceHeroes;
    private int _teamResourceEnemies;
    private TeamRuleResourceState[]? _ruleTeamResources;
    private int _ruleTeamResourceCount;
    private readonly int _rejectedCommandCapacity;
    private readonly LegalCommandBuffer _legalCommandBuffer;
    private BattleStateRuntimeStorage? _runtimeStorage;
    private BattleSetup? _replayPackageCandidateSetup;
    private string? _replayPackageCandidateRulesVersion;
    private long _replayPackageCandidateStateVersion = -1;
    private long _replayPackageCandidateEventSequence = -1;

    public ActorState CurrentActor => GetActor(TurnOrder[TurnIndex]);

    private bool HasStateFlag(byte flag) => (_stateFlags & flag) != 0;

    private void SetStateFlag(byte flag, bool value)
    {
        if (value)
        {
            _stateFlags |= flag;
        }
        else
        {
            _stateFlags &= (byte)~flag;
        }
    }

    public ActorState GetActor(ActorId actorId)
    {
        if (TryGetActor(actorId, out var actor))
        {
            return actor;
        }

        throw new InvalidOperationException($"Actor '{actorId.Value}' was not found.");
    }

    public bool TryGetActor(ActorId actorId, out ActorState actor)
    {
        for (var i = 0; i < Actors.Count; i++)
        {
            var candidate = Actors[i];
            if (candidate.ActorId == actorId)
            {
                actor = candidate;
                return true;
            }
        }

        actor = null!;
        return false;
    }

    public IReadOnlyList<ActorState> AliveActors(TeamSide side)
    {
        var buffers = RuntimeStorage.QueryBuffers ??= new BattleStateQueryBuffers();
        var result = side == TeamSide.Heroes
            ? buffers.AliveHeroActorBuffer ??= new List<ActorState>(Actors.Count)
            : buffers.AliveEnemyActorBuffer ??= new List<ActorState>(Actors.Count);
        result.Clear();
        for (var i = 0; i < Actors.Count; i++)
        {
            var actor = Actors[i];
            if (actor.Side == side && actor.IsAlive)
            {
                result.Add(actor);
            }
        }

        return result;
    }

    public IReadOnlyList<ActorState> TargetableActors(TeamSide side)
    {
        var buffers = RuntimeStorage.QueryBuffers ??= new BattleStateQueryBuffers();
        var result = side == TeamSide.Heroes
            ? buffers.TargetableHeroActorBuffer ??= new List<ActorState>(Actors.Count)
            : buffers.TargetableEnemyActorBuffer ??= new List<ActorState>(Actors.Count);
        result.Clear();
        for (var i = 0; i < Actors.Count; i++)
        {
            var actor = Actors[i];
            if (actor.Side == side && actor.IsAlive && actor.IsActive)
            {
                result.Add(actor);
            }
        }

        return result;
    }

    public bool HasAliveActors(TeamSide side)
    {
        for (var i = 0; i < Actors.Count; i++)
        {
            var actor = Actors[i];
            if (actor.Side == side && actor.IsAlive)
            {
                return true;
            }
        }

        return false;
    }

    internal bool TryGetTeamResource(TeamSide side, out int value)
    {
        switch (side)
        {
            case TeamSide.Heroes when HasStateFlag(HasTeamResourceHeroesFlag):
                value = _teamResourceHeroes;
                return true;
            case TeamSide.Enemies when HasStateFlag(HasTeamResourceEnemiesFlag):
                value = _teamResourceEnemies;
                return true;
            default:
                value = 0;
                return false;
        }
    }

    internal void SetTeamResource(TeamSide side, int value)
    {
        switch (side)
        {
            case TeamSide.Heroes:
                SetStateFlag(HasTeamResourceHeroesFlag, true);
                _teamResourceHeroes = value;
                break;
            case TeamSide.Enemies:
                SetStateFlag(HasTeamResourceEnemiesFlag, true);
                _teamResourceEnemies = value;
                break;
            default:
                throw new KeyNotFoundException($"Team resource '{side}' is not supported.");
        }
    }

    public bool TryGetTeamResource(TeamSide side, ResourceId resourceId, out TeamRuleResourceState resource)
    {
        var index = FindRuleTeamResourceIndex(side, resourceId);
        if (index >= 0)
        {
            resource = _ruleTeamResources![index];
            return true;
        }

        resource = default;
        return false;
    }

    public int GetTeamResourceCurrent(TeamSide side, ResourceId resourceId)
    {
        return TryGetTeamResource(side, resourceId, out var resource) ? resource.Current : 0;
    }

    public int GetTeamResourceMax(TeamSide side, ResourceId resourceId)
    {
        return TryGetTeamResource(side, resourceId, out var resource) ? resource.Max : 0;
    }

    internal void ChangeTeamResource(TeamSide side, ResourceId resourceId, int amount)
    {
        var index = FindRuleTeamResourceIndex(side, resourceId);
        if (index < 0)
        {
            AddRuleTeamResource(new TeamRuleResourceState(side, resourceId, Math.Max(0, amount), 0));
            return;
        }

        var resource = _ruleTeamResources![index];
        var next = resource.Current + amount;
        if (resource.Max > 0)
        {
            next = Math.Clamp(next, 0, resource.Max);
        }
        else
        {
            next = Math.Max(0, next);
        }

        _ruleTeamResources[index] = resource with { Current = next };
    }

    private int FindRuleTeamResourceIndex(TeamSide side, ResourceId resourceId)
    {
        if (_ruleTeamResourceCount == 0)
        {
            return -1;
        }

        for (var i = 0; i < _ruleTeamResourceCount; i++)
        {
            var resource = _ruleTeamResources![i];
            if (resource.Side == side && resource.ResourceId == resourceId)
            {
                return i;
            }
        }

        return -1;
    }

    private void AddRuleTeamResource(TeamRuleResourceState resource)
    {
        if (_ruleTeamResources is null || _ruleTeamResources.Length == 0)
        {
            _ruleTeamResources = [NormalizeTeamResource(resource)];
            _ruleTeamResourceCount = 1;
            return;
        }

        if (_ruleTeamResourceCount >= _ruleTeamResources.Length)
        {
            Array.Resize(ref _ruleTeamResources, Math.Max(_ruleTeamResourceCount + 1, _ruleTeamResources.Length * 2));
        }

        _ruleTeamResources[_ruleTeamResourceCount++] = NormalizeTeamResource(resource);
    }

    private static TeamRuleResourceState NormalizeTeamResource(TeamRuleResourceState resource)
    {
        var current = resource.Max > 0
            ? Math.Clamp(resource.Current, 0, resource.Max)
            : Math.Max(0, resource.Current);
        return resource with { Current = current };
    }

    internal void SetTurnOrderAt(int index, ActorId actorId)
    {
        _turnOrder[index] = actorId;
    }

    internal void AddTurnOrder(ActorId actorId)
    {
        _turnOrder.Add(actorId);
    }

    public LegalCommandBuffer ReuseLegalCommandBuffer()
    {
        _legalCommandBuffer.Clear();
        return _legalCommandBuffer;
    }

    public void RecordRejectedCommand(RejectedCommandRecord record)
    {
        var storage = RuntimeStorage;
        storage.RejectedCommands ??= new RejectedCommandLog(_rejectedCommandCapacity);
        storage.RejectedCommands.Record(record);
    }

    public List<EffectNode> ReuseEffectBuffer(int capacity = 1)
    {
        var storage = RuntimeStorage;
        storage.EffectBuffer ??= new List<EffectNode>(Math.Max(1, capacity));
        storage.EffectBuffer.Clear();
        return storage.EffectBuffer;
    }

    public List<CommandEnvelope> ReuseCommandOrderBuffer(int capacity = 1)
    {
        var storage = RuntimeStorage;
        storage.CommandOrderBuffer ??= new List<CommandEnvelope>(Math.Max(1, capacity));
        storage.CommandOrderBuffer.Clear();
        return storage.CommandOrderBuffer;
    }

    public List<ActorView> ReuseActorViewBuffer()
    {
        var buffers = RuntimeStorage.QueryBuffers ??= new BattleStateQueryBuffers();
        buffers.ActorViewBuffer ??= new List<ActorView>(Actors.Count);
        buffers.ActorViewBuffer.Clear();
        return buffers.ActorViewBuffer;
    }

    public List<ActorSnapshot> ReuseActorSnapshotBuffer()
    {
        var buffers = RuntimeStorage.QueryBuffers ??= new BattleStateQueryBuffers();
        buffers.ActorSnapshotBuffer ??= new List<ActorSnapshot>(Actors.Count);
        buffers.ActorSnapshotBuffer.Clear();
        return buffers.ActorSnapshotBuffer;
    }

    public List<ActorId> ReuseTimelinePreviewBuffer()
    {
        var buffers = RuntimeStorage.QueryBuffers ??= new BattleStateQueryBuffers();
        buffers.TimelinePreviewBuffer ??= new List<ActorId>(Math.Min(6, Math.Max(1, _turnOrder.Count) * 2));
        buffers.TimelinePreviewBuffer.Clear();
        return buffers.TimelinePreviewBuffer;
    }

    internal bool TryGetCachedStateHash(out string stateHash)
    {
        if (_runtimeStorage?.SnapshotCaches is { CachedStateHash: not null } caches
            && caches.CachedStateHashStateVersion == StateVersion
            && caches.CachedStateHashEventSequence == EventSequence)
        {
            stateHash = caches.CachedStateHash;
            return true;
        }

        stateHash = string.Empty;
        return false;
    }

    internal void CacheStateHash(string stateHash)
    {
        var caches = RuntimeStorage.SnapshotCaches ??= new BattleStateSnapshotCaches();
        caches.CachedStateHash = stateHash;
        caches.CachedStateHashStateVersion = StateVersion;
        caches.CachedStateHashEventSequence = EventSequence;
    }

    internal bool TryGetCachedSnapshot(string rulesVersion, out BattleSnapshot snapshot)
    {
        if (_runtimeStorage?.SnapshotCaches?.CachedSnapshot is { } cache
            && cache.RulesVersion == rulesVersion
            && cache.StateVersion == StateVersion
            && cache.EventSequence == EventSequence)
        {
            snapshot = cache.Snapshot;
            return true;
        }

        snapshot = default;
        return false;
    }

    internal void CacheSnapshot(string rulesVersion, BattleSnapshot snapshot)
    {
        if (!snapshot.UsesHeapStorage)
        {
            return;
        }

        var caches = RuntimeStorage.SnapshotCaches ??= new BattleStateSnapshotCaches();
        var cache = caches.CachedSnapshot ??= new BattleSnapshotCache();
        cache.Snapshot = snapshot;
        cache.RulesVersion = rulesVersion;
        cache.StateVersion = StateVersion;
        cache.EventSequence = EventSequence;
    }

    internal bool TryGetCachedReplayPackage(
        BattleSetup setup,
        string rulesVersion,
        BattleSnapshot finalSnapshot,
        out ReplayPackage package)
    {
        if (_runtimeStorage?.CachedReplayPackage is { } cache
            && ReferenceEquals(cache.Setup, setup)
            && cache.RulesVersion == rulesVersion
            && cache.StateVersion == StateVersion
            && cache.EventSequence == EventSequence)
        {
            package = new ReplayPackage(
                BattleContractVersions.ReplaySchemaVersion,
                BattleContractVersions.KernelVersion,
                rulesVersion,
                BattleContractVersions.EventLogSchemaVersion,
                setup,
                cache.Commands,
                finalSnapshot,
                cache.EventLog);
            return true;
        }

        package = default;
        return false;
    }

    internal void CacheReplayPackage(BattleSetup setup, string rulesVersion, ReplayPackage package)
    {
        if (!ReferenceEquals(_replayPackageCandidateSetup, setup)
            || _replayPackageCandidateRulesVersion != rulesVersion
            || _replayPackageCandidateStateVersion != StateVersion
            || _replayPackageCandidateEventSequence != EventSequence)
        {
            _replayPackageCandidateSetup = setup;
            _replayPackageCandidateRulesVersion = rulesVersion;
            _replayPackageCandidateStateVersion = StateVersion;
            _replayPackageCandidateEventSequence = EventSequence;
            return;
        }

        var cache = RuntimeStorage.CachedReplayPackage ??= new ReplayPackageCache();
        cache.Commands = package.Commands;
        cache.EventLog = package.EventLog;
        cache.Setup = setup;
        cache.RulesVersion = rulesVersion;
        cache.StateVersion = StateVersion;
        cache.EventSequence = EventSequence;
    }

    private sealed class BattleSnapshotCache
    {
        public BattleSnapshot Snapshot;
        public string? RulesVersion;
        public long StateVersion = -1;
        public long EventSequence = -1;
    }

    private sealed class BattleStateSnapshotCaches
    {
        public string? CachedStateHash;
        public long CachedStateHashStateVersion = -1;
        public long CachedStateHashEventSequence = -1;
        public BattleSnapshotCache? CachedSnapshot;
    }

    private BattleStateRuntimeStorage RuntimeStorage => _runtimeStorage ??= new BattleStateRuntimeStorage();

    private sealed class BattleStateRuntimeStorage
    {
        public List<EffectNode>? EffectBuffer;
        public List<CommandEnvelope>? CommandOrderBuffer;
        public BattleStateQueryBuffers? QueryBuffers;
        public BattleStateSnapshotCaches? SnapshotCaches;
        public RejectedCommandLog? RejectedCommands;
        public ReplayPackageCache? CachedReplayPackage;
    }

    private sealed class BattleStateQueryBuffers
    {
        public List<ActorState>? AliveHeroActorBuffer;
        public List<ActorState>? AliveEnemyActorBuffer;
        public List<ActorState>? TargetableHeroActorBuffer;
        public List<ActorState>? TargetableEnemyActorBuffer;
        public List<ActorView>? ActorViewBuffer;
        public List<ActorSnapshot>? ActorSnapshotBuffer;
        public List<ActorId>? TimelinePreviewBuffer;
    }

    private sealed class ReplayPackageCache
    {
        public SnapshotList<AcceptedCommandRecord> Commands;
        public SnapshotList<BattleEvent> EventLog;
        public BattleSetup? Setup;
        public string? RulesVersion;
        public long StateVersion = -1;
        public long EventSequence = -1;
    }
}
