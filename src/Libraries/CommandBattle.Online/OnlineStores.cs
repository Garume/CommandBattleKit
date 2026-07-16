using CommandBattle.Kernel;

namespace CommandBattle.Online;

public readonly record struct IdempotencyKey(
    string BattleId,
    PlayerId PlayerId,
    RequestId RequestId);

public interface IIdempotencyStore
{
    bool TryGet(
        IdempotencyKey key,
        ulong payloadFingerprint,
        out SubmitCommandResponse response,
        out bool proposalMismatch);

    void Save(IdempotencyKey key, ulong payloadFingerprint, SubmitCommandResponse response);
}

public sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    private const int DefaultCapacity = 1024;
    private readonly object _syncRoot = new();
    private readonly StoredResponse[] _responses;
    private int _count;
    private int _nextEvictionIndex;

    public InMemoryIdempotencyStore(int capacity = DefaultCapacity)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _responses = new StoredResponse[capacity];
        lock (_syncRoot)
        {
        }
    }

    public bool TryGet(
        IdempotencyKey key,
        ulong payloadFingerprint,
        out SubmitCommandResponse response,
        out bool proposalMismatch)
    {
        lock (_syncRoot)
        {
            for (var i = 0; i < _count; i++)
            {
                var stored = _responses[i];
                if (stored.HasValue && stored.Key == key)
                {
                    response = stored.Response;
                    proposalMismatch = stored.PayloadFingerprint != payloadFingerprint;
                    return true;
                }
            }
        }

        response = default!;
        proposalMismatch = false;
        return false;
    }

    public void Save(IdempotencyKey key, ulong payloadFingerprint, SubmitCommandResponse response)
    {
        lock (_syncRoot)
        {
            for (var i = 0; i < _count; i++)
            {
                if (_responses[i].HasValue && _responses[i].Key == key)
                {
                    _responses[i] = new StoredResponse(true, key, payloadFingerprint, response);
                    return;
                }
            }

            if (_count < _responses.Length)
            {
                _responses[_count] = new StoredResponse(true, key, payloadFingerprint, response);
                _count++;
                return;
            }

            _responses[_nextEvictionIndex] = new StoredResponse(true, key, payloadFingerprint, response);
            _nextEvictionIndex = (_nextEvictionIndex + 1) % _responses.Length;
        }
    }

    private readonly record struct StoredResponse(
        bool HasValue,
        IdempotencyKey Key,
        ulong PayloadFingerprint,
        SubmitCommandResponse Response);
}

public enum TokenResolveFailure
{
    None,
    MissingToken,
    UnknownToken,
    ViewerMismatch,
    InputTokenMismatch,
    StaleState
}

public readonly record struct CommandTokenBinding(
    string BattleId,
    PlayerId PlayerId,
    ViewerStateCursor Cursor,
    long StateVersion,
    ViewerInputRequestToken InputToken,
    ViewerLegalCommandToken LegalCommandToken,
    ActorId ActorId,
    CommandIntent Intent,
    ulong Fingerprint);

public readonly record struct TokenResolveResult(
    bool IsResolved,
    CommandTokenBinding? Binding,
    TokenResolveFailure Failure,
    string? Reason);

public interface IViewerCommandTokenStore
{
    ViewerInputRequestToken IssueInputToken(
        string battleId,
        PlayerId playerId,
        ViewerStateCursor cursor,
        long stateVersion);

    CommandTokenBinding IssueLegalCommandToken(
        string battleId,
        PlayerId playerId,
        ViewerStateCursor cursor,
        long stateVersion,
        ViewerInputRequestToken inputToken,
        ActorId actorId,
        CommandIntent intent,
        ulong fingerprint);

    TokenResolveResult Resolve(
        string battleId,
        PlayerId playerId,
        ViewerInputRequestToken? inputToken,
        ViewerLegalCommandToken? legalCommandToken,
        long currentStateVersion);
}

public sealed class InMemoryViewerCommandTokenStore : IViewerCommandTokenStore
{
    private readonly object _syncRoot = new();
    private readonly Dictionary<ViewerLegalCommandToken, CommandTokenBinding> _bindings = new(64);
    private readonly Dictionary<InputTokenKey, ViewerInputRequestToken> _inputTokens = new(16);
    private readonly Dictionary<LegalTokenKey, CommandTokenBinding> _legalBindings = new(64);
    private readonly Dictionary<TokenViewerKey, long> _lastIssuedStateVersions = new(16);
    private long _nextTokenId;

    public ViewerInputRequestToken IssueInputToken(
        string battleId,
        PlayerId playerId,
        ViewerStateCursor cursor,
        long stateVersion)
    {
        lock (_syncRoot)
        {
            PruneStaleTokensForViewer(battleId, playerId, stateVersion);
            var key = new InputTokenKey(battleId, playerId, stateVersion);
            if (_inputTokens.TryGetValue(key, out var existing))
            {
                return existing;
            }

            var token = new ViewerInputRequestToken(Interlocked.Increment(ref _nextTokenId));
            _inputTokens[key] = token;
            return token;
        }
    }

    public CommandTokenBinding IssueLegalCommandToken(
        string battleId,
        PlayerId playerId,
        ViewerStateCursor cursor,
        long stateVersion,
        ViewerInputRequestToken inputToken,
        ActorId actorId,
        CommandIntent intent,
        ulong fingerprint)
    {
        lock (_syncRoot)
        {
            var key = new LegalTokenKey(battleId, playerId, stateVersion, actorId, intent, fingerprint);
            if (_legalBindings.TryGetValue(key, out var existing))
            {
                return existing;
            }

            var legalToken = new ViewerLegalCommandToken(Interlocked.Increment(ref _nextTokenId));
            var binding = new CommandTokenBinding(
                battleId,
                playerId,
                cursor,
                stateVersion,
                inputToken,
                legalToken,
                actorId,
                intent,
                fingerprint);

            _legalBindings[key] = binding;
            _bindings[legalToken] = binding;
            return binding;
        }
    }

    public TokenResolveResult Resolve(
        string battleId,
        PlayerId playerId,
        ViewerInputRequestToken? inputToken,
        ViewerLegalCommandToken? legalCommandToken,
        long currentStateVersion)
    {
        if (legalCommandToken is null)
        {
            return new TokenResolveResult(false, null, TokenResolveFailure.MissingToken, "Legal command token is required.");
        }

        CommandTokenBinding binding;
        lock (_syncRoot)
        {
            if (!_bindings.TryGetValue(legalCommandToken.Value, out binding!))
            {
                return new TokenResolveResult(false, null, TokenResolveFailure.UnknownToken, "Legal command token is unknown.");
            }
        }

        if (!StringComparer.Ordinal.Equals(binding.BattleId, battleId) || binding.PlayerId != playerId)
        {
            return new TokenResolveResult(false, binding, TokenResolveFailure.ViewerMismatch, "Legal command token was not issued to this viewer.");
        }

        if (inputToken is not null && inputToken.Value != binding.InputToken)
        {
            return new TokenResolveResult(false, binding, TokenResolveFailure.InputTokenMismatch, "Input token does not match legal command token.");
        }

        if (binding.StateVersion != currentStateVersion)
        {
            return new TokenResolveResult(false, binding, TokenResolveFailure.StaleState, "Legal command token is stale.");
        }

        return new TokenResolveResult(true, binding, TokenResolveFailure.None, null);
    }

    private void PruneStaleTokensForViewer(string battleId, PlayerId playerId, long stateVersion)
    {
        var viewerKey = new TokenViewerKey(battleId, playerId);
        if (_lastIssuedStateVersions.TryGetValue(viewerKey, out var lastStateVersion) && lastStateVersion == stateVersion)
        {
            return;
        }

        if (_lastIssuedStateVersions.ContainsKey(viewerKey))
        {
            foreach (var entry in _inputTokens)
            {
                if (entry.Key.BattleId == battleId && entry.Key.PlayerId == playerId && entry.Key.StateVersion != stateVersion)
                {
                    _inputTokens.Remove(entry.Key);
                }
            }

            foreach (var entry in _legalBindings)
            {
                if (entry.Key.BattleId == battleId && entry.Key.PlayerId == playerId && entry.Key.StateVersion != stateVersion)
                {
                    _legalBindings.Remove(entry.Key);
                    _bindings.Remove(entry.Value.LegalCommandToken);
                }
            }
        }

        _lastIssuedStateVersions[viewerKey] = stateVersion;
    }

    private readonly record struct TokenViewerKey(
        string BattleId,
        PlayerId PlayerId);

    private readonly record struct InputTokenKey(
        string BattleId,
        PlayerId PlayerId,
        long StateVersion);

    private readonly record struct LegalTokenKey(
        string BattleId,
        PlayerId PlayerId,
        long StateVersion,
        ActorId ActorId,
        CommandIntent Intent,
        ulong Fingerprint);
}

public interface IOnlineBattleRepository
{
    void Add(OnlineBattleSession session);
    void Save(OnlineBattleSession session);
    bool TryGet(string battleId, out OnlineBattleSession session);
}

public sealed class InMemoryOnlineBattleRepository : IOnlineBattleRepository
{
    private readonly Dictionary<string, OnlineBattleSession> _sessions = new(StringComparer.Ordinal);

    public void Add(OnlineBattleSession session)
    {
        _sessions[session.BattleId] = session;
    }

    public void Save(OnlineBattleSession session)
    {
        _sessions[session.BattleId] = session;
    }

    public bool TryGet(string battleId, out OnlineBattleSession session)
    {
        return _sessions.TryGetValue(battleId, out session!);
    }
}

public sealed class OnlineBattleSession
{
    internal OnlineBattleSession(
        string battleId,
        string rulesetId,
        string rulesVersion,
        BattleSetup setup,
        IBattleRules rules,
        BattleEngine engine,
        BattleState state,
        IReadOnlyDictionary<PlayerId, TeamSide> playerSides)
    {
        BattleId = battleId;
        RulesetId = rulesetId;
        RulesVersion = rulesVersion;
        Setup = setup;
        Rules = rules;
        Engine = engine;
        State = state;
        PlayerSides = new Dictionary<PlayerId, TeamSide>(playerSides.Count);
        foreach (var pair in playerSides)
        {
            PlayerSides[pair.Key] = pair.Value;
        }

        var playerIds = new PlayerId[PlayerSides.Count];
        var playerIndex = 0;
        foreach (var playerId in PlayerSides.Keys)
        {
            playerIds[playerIndex] = playerId;
            playerIndex++;
            LastClientSequence[playerId] = 0;
            ViewerEventSequences[playerId] = 0;
            ViewerEventLogs[playerId] = new List<VisibleBattleEvent>(64);
            PlayerViewBuffers[playerId] = new PlayerViewProjectionBuffer(state.Actors.Count);
        }

        PlayerIds = playerIds;
        _playerViewCache = new CachedPlayerView[playerIds.Length];
        _hasPlayerViewCache = new bool[playerIds.Length];
    }

    public string BattleId { get; }
    public string RulesetId { get; }
    public string RulesVersion { get; }
    public BattleSetup Setup { get; }
    public IBattleRules Rules { get; }
    public BattleEngine Engine { get; }
    public BattleState State { get; }
    public Dictionary<PlayerId, TeamSide> PlayerSides { get; }
    internal IReadOnlyList<PlayerId> PlayerIds { get; }
    internal object SyncRoot { get; } = new();
    internal long NextCommandSequence { get; set; } = 1;
    internal Dictionary<PlayerId, long> LastClientSequence { get; } = new(4);
    internal Dictionary<PlayerId, long> ViewerEventSequences { get; } = new(4);
    internal Dictionary<PlayerId, List<VisibleBattleEvent>> ViewerEventLogs { get; } = new(4);
    internal Dictionary<PlayerId, PlayerViewProjectionBuffer> PlayerViewBuffers { get; } = new(4);

    private readonly CachedPlayerView[] _playerViewCache;
    private readonly bool[] _hasPlayerViewCache;

    internal bool TryGetCachedPlayerView(PlayerId playerId, ViewerStateCursor cursor, out OnlinePlayerView view)
    {
        var index = GetPlayerIndex(playerId);
        if (_hasPlayerViewCache[index])
        {
            var cached = _playerViewCache[index];
            if (cached.Cursor == cursor)
            {
                view = cached.View;
                return true;
            }
        }

        view = default;
        return false;
    }

    internal void CachePlayerView(PlayerId playerId, ViewerStateCursor cursor, OnlinePlayerView view)
    {
        var index = GetPlayerIndex(playerId);
        _playerViewCache[index] = new CachedPlayerView(cursor, view);
        _hasPlayerViewCache[index] = true;
    }

    private int GetPlayerIndex(PlayerId playerId)
    {
        for (var i = 0; i < PlayerIds.Count; i++)
        {
            if (PlayerIds[i] == playerId)
            {
                return i;
            }
        }

        throw new InvalidOperationException("Player is not part of this online battle.");
    }
}

internal readonly record struct CachedPlayerView(
    ViewerStateCursor Cursor,
    OnlinePlayerView View);

internal sealed class PlayerViewProjectionBuffer
{
    public PlayerViewProjectionBuffer(int actorCapacity)
    {
        Actors = new List<VisibleActorView>(actorCapacity);
        LegalCommands = new List<VisibleLegalCommand>(32);
        TimelinePreview = new List<ActorId>(6);
    }

    public List<VisibleActorView> Actors { get; }
    public List<VisibleLegalCommand> LegalCommands { get; }
    public List<ActorId> TimelinePreview { get; }
}
