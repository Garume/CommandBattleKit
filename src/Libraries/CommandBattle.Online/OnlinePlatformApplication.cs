using System.Security.Cryptography;
using CommandBattle.Kernel;

namespace CommandBattle.Online;

public sealed class OnlinePlatformApplication
{
    private const int DefaultSessionLifetimeMinutes = 120;
    private readonly OnlineBattleApplication _battleApplication;
    private readonly IOnlineBattleDefinitionFactory _battleDefinitionFactory;
    private readonly IOnlinePlatformStore _store;
    private readonly IOnlineClock _clock;
    private readonly IOnlineIdGenerator _idGenerator;
    private readonly TimeSpan _sessionLifetime;
    private readonly object _syncRoot = new();

    public OnlinePlatformApplication(
        OnlineBattleApplication battleApplication,
        IOnlineBattleDefinitionFactory battleDefinitionFactory,
        IOnlinePlatformStore? store = null,
        IOnlineClock? clock = null,
        IOnlineIdGenerator? idGenerator = null,
        TimeSpan? sessionLifetime = null)
    {
        _battleApplication = battleApplication;
        _battleDefinitionFactory = battleDefinitionFactory;
        _store = store ?? new InMemoryOnlinePlatformStore();
        _clock = clock ?? SystemOnlineClock.Instance;
        _idGenerator = idGenerator ?? SecureOnlineIdGenerator.Instance;
        _sessionLifetime = sessionLifetime ?? TimeSpan.FromMinutes(DefaultSessionLifetimeMinutes);
    }

    public LoginResponse Login(LoginRequest request)
    {
        var displayName = NormalizeDisplayName(request.DisplayName);
        if (displayName is null)
        {
            return new LoginResponse(
                OnlineLoginStatus.Rejected,
                default,
                default,
                string.Empty,
                0,
                "Display name is required.");
        }

        var now = _clock.UtcNowUnixTimeMilliseconds;
        var expiresAt = now + (long)_sessionLifetime.TotalMilliseconds;
        var session = new OnlineAuthSession(
            new PlayerId(_idGenerator.NewId("player")),
            displayName,
            new OnlineSessionToken(_idGenerator.NewSecret("session")),
            request.ClientInstanceId,
            now,
            expiresAt);

        lock (_syncRoot)
        {
            _store.SaveSession(session);
            _store.UpsertPresence(new OnlinePresenceRecord(
                session.PlayerId,
                OnlineConnectionStatus.Online,
                null,
                null,
                now,
                0));
        }

        return new LoginResponse(
            OnlineLoginStatus.Succeeded,
            session.PlayerId,
            session.SessionToken,
            session.DisplayName,
            session.ExpiresAtUnixTimeMilliseconds);
    }

    public AuthenticatedPlayer Authenticate(OnlineSessionToken token)
    {
        return new AuthenticatedPlayer(AuthenticateSession(token).PlayerId);
    }

    public OnlinePlayerView GetPlayerView(GetPlayerViewRequest request, OnlineSessionToken token)
    {
        var session = AuthenticateSession(token);
        TouchPresence(session.PlayerId, OnlineConnectionStatus.InBattle, battleId: request.BattleId);
        return _battleApplication.GetPlayerView(request, new AuthenticatedPlayer(session.PlayerId));
    }

    public OnlineBattleUpdate GetBattleUpdates(GetBattleUpdatesRequest request, OnlineSessionToken token)
    {
        var session = AuthenticateSession(token);
        TouchPresence(session.PlayerId, OnlineConnectionStatus.InBattle, battleId: request.BattleId);
        return _battleApplication.GetBattleUpdates(request, new AuthenticatedPlayer(session.PlayerId));
    }

    public OnlineReconnectSnapshot GetReconnectSnapshot(GetReconnectSnapshotRequest request, OnlineSessionToken token)
    {
        var session = AuthenticateSession(token);
        TouchPresence(session.PlayerId, OnlineConnectionStatus.InBattle, battleId: request.BattleId);
        return _battleApplication.GetReconnectSnapshot(request, new AuthenticatedPlayer(session.PlayerId));
    }

    public SubmitCommandResponse SubmitCommand(CommandSubmitDto command, OnlineSessionToken token)
    {
        var session = AuthenticateSession(token);
        TouchPresence(session.PlayerId, OnlineConnectionStatus.InBattle, battleId: command.BattleId);
        return _battleApplication.SubmitCommand(command, new AuthenticatedPlayer(session.PlayerId));
    }

    public HeartbeatResponse Heartbeat(HeartbeatRequest request)
    {
        var session = AuthenticateSession(request.SessionToken);
        var status = request.BattleId is not null
            ? OnlineConnectionStatus.InBattle
            : request.LobbyId is not null
                ? OnlineConnectionStatus.InLobby
                : OnlineConnectionStatus.Online;
        var presence = TouchPresence(session.PlayerId, status, request.LobbyId, request.BattleId);
        return new HeartbeatResponse(
            true,
            ToPresenceInfo(presence),
            _clock.UtcNowUnixTimeMilliseconds,
            session.ExpiresAtUnixTimeMilliseconds);
    }

    public OnlinePresenceInfo Connect(OnlineSessionToken token, string connectionId, string? lobbyId = null, string? battleId = null)
    {
        var session = AuthenticateSession(token);
        lock (_syncRoot)
        {
            var status = battleId is not null
                ? OnlineConnectionStatus.InBattle
                : lobbyId is not null
                    ? OnlineConnectionStatus.InLobby
                    : OnlineConnectionStatus.Online;
            var presence = GetOrCreatePresence(session.PlayerId);
            presence = presence with
            {
                Status = status,
                LobbyId = lobbyId,
                BattleId = battleId,
                LastSeenUnixTimeMilliseconds = _clock.UtcNowUnixTimeMilliseconds
            };
            _store.UpsertPresence(presence);
            _store.AddConnection(session.PlayerId, connectionId);
            return ToPresenceInfo(_store.GetPresence(session.PlayerId) ?? presence);
        }
    }

    public OnlinePresenceInfo Disconnect(OnlineSessionToken token, string connectionId)
    {
        var session = AuthenticateSession(token);
        lock (_syncRoot)
        {
            _store.RemoveConnection(session.PlayerId, connectionId);
            var presence = GetOrCreatePresence(session.PlayerId);
            if (_store.GetConnectionCount(session.PlayerId) == 0)
            {
                presence = presence with
                {
                    Status = OnlineConnectionStatus.Offline,
                    LobbyId = null,
                    BattleId = null,
                    LastSeenUnixTimeMilliseconds = _clock.UtcNowUnixTimeMilliseconds
                };
                _store.UpsertPresence(presence);
            }

            return ToPresenceInfo(_store.GetPresence(session.PlayerId) ?? presence);
        }
    }

    public ListLobbiesResponse ListLobbies(ListLobbiesRequest request)
    {
        var session = AuthenticateSession(request.SessionToken);
        TouchPresence(session.PlayerId, OnlineConnectionStatus.Online);

        lock (_syncRoot)
        {
            var lobbies = _store.GetLobbies();
            var visible = new List<LobbyInfo>(lobbies.Count);
            for (var i = 0; i < lobbies.Count; i++)
            {
                var lobby = lobbies[i];
                if (lobby.Status != OnlineLobbyStatus.Waiting)
                {
                    continue;
                }

                if (lobby.IsPrivate && !request.IncludePrivate)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(request.ScenarioName)
                    && !string.Equals(lobby.ScenarioName, request.ScenarioName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                visible.Add(ToLobbyInfo(lobby));
            }

            return new ListLobbiesResponse(true, visible.ToArray());
        }
    }

    public LobbyOperationResponse GetLobby(GetLobbyRequest request)
    {
        var session = AuthenticateSession(request.SessionToken);
        TouchPresence(session.PlayerId, OnlineConnectionStatus.InLobby, lobbyId: request.LobbyId);

        lock (_syncRoot)
        {
            if (!_store.TryGetLobby(request.LobbyId, out var lobby))
            {
                return new LobbyOperationResponse(false, null, "Lobby does not exist.");
            }

            return new LobbyOperationResponse(true, ToLobbyInfo(lobby));
        }
    }

    public LobbyOperationResponse CreateLobby(CreateLobbyRequest request)
    {
        var session = AuthenticateSession(request.SessionToken);
        if (string.IsNullOrWhiteSpace(request.ScenarioName))
        {
            return new LobbyOperationResponse(false, null, "Scenario name is required.");
        }

        if (request.MaxPlayers < 2)
        {
            return new LobbyOperationResponse(false, null, "Lobby requires at least two players.");
        }

        lock (_syncRoot)
        {
            var lobbyId = string.IsNullOrWhiteSpace(request.RequestedLobbyId)
                ? _idGenerator.NewId("lobby")
                : request.RequestedLobbyId!;
            if (_store.TryGetLobby(lobbyId, out var existing) && existing.Status != OnlineLobbyStatus.Closed)
            {
                return new LobbyOperationResponse(false, ToLobbyInfo(existing), "Lobby already exists.");
            }

            var now = _clock.UtcNowUnixTimeMilliseconds;
            var lobby = new OnlineLobby(
                lobbyId,
                request.ScenarioName,
                string.IsNullOrWhiteSpace(request.Name) ? lobbyId : request.Name,
                request.MaxPlayers,
                request.IsPrivate,
                session.PlayerId,
                now);
            lobby.Players.Add(new OnlineLobbyPlayer(session.PlayerId, session.DisplayName, isOwner: true, isReady: false, joinedAtUnixTimeMilliseconds: now));
            _store.SaveLobby(lobby);
            TouchPresenceUnderLock(session.PlayerId, OnlineConnectionStatus.InLobby, lobbyId: lobby.LobbyId);
            return new LobbyOperationResponse(true, ToLobbyInfo(lobby));
        }
    }

    public LobbyOperationResponse JoinLobby(JoinLobbyRequest request)
    {
        var session = AuthenticateSession(request.SessionToken);
        lock (_syncRoot)
        {
            if (!_store.TryGetLobby(request.LobbyId, out var lobby))
            {
                return new LobbyOperationResponse(false, null, "Lobby does not exist.");
            }

            if (lobby.Status != OnlineLobbyStatus.Waiting)
            {
                return new LobbyOperationResponse(false, ToLobbyInfo(lobby), "Lobby is not accepting players.");
            }

            var existingIndex = FindLobbyPlayerIndex(lobby, session.PlayerId);
            if (existingIndex >= 0)
            {
                TouchPresenceUnderLock(session.PlayerId, OnlineConnectionStatus.InLobby, lobbyId: lobby.LobbyId);
                return new LobbyOperationResponse(true, ToLobbyInfo(lobby));
            }

            if (lobby.Players.Count >= lobby.MaxPlayers)
            {
                return new LobbyOperationResponse(false, ToLobbyInfo(lobby), "Lobby is full.");
            }

            var now = _clock.UtcNowUnixTimeMilliseconds;
            lobby.Players.Add(new OnlineLobbyPlayer(session.PlayerId, session.DisplayName, isOwner: false, isReady: false, joinedAtUnixTimeMilliseconds: now));
            lobby.UpdatedAtUnixTimeMilliseconds = now;
            _store.SaveLobby(lobby);
            TouchPresenceUnderLock(session.PlayerId, OnlineConnectionStatus.InLobby, lobbyId: lobby.LobbyId);
            return new LobbyOperationResponse(true, ToLobbyInfo(lobby));
        }
    }

    public LobbyOperationResponse LeaveLobby(LeaveLobbyRequest request)
    {
        var session = AuthenticateSession(request.SessionToken);
        lock (_syncRoot)
        {
            if (!_store.TryGetLobby(request.LobbyId, out var lobby))
            {
                return new LobbyOperationResponse(false, null, "Lobby does not exist.");
            }

            var index = FindLobbyPlayerIndex(lobby, session.PlayerId);
            if (index < 0)
            {
                return new LobbyOperationResponse(false, ToLobbyInfo(lobby), "Player is not in lobby.");
            }

            lobby.Players.RemoveAt(index);
            if (lobby.Players.Count == 0)
            {
                lobby.Status = OnlineLobbyStatus.Closed;
            }
            else if (lobby.OwnerPlayerId == session.PlayerId)
            {
                lobby.OwnerPlayerId = lobby.Players[0].PlayerId;
                lobby.Players[0].IsOwner = true;
            }

            lobby.UpdatedAtUnixTimeMilliseconds = _clock.UtcNowUnixTimeMilliseconds;
            _store.SaveLobby(lobby);
            TouchPresenceUnderLock(session.PlayerId, OnlineConnectionStatus.Online);
            return new LobbyOperationResponse(true, ToLobbyInfo(lobby));
        }
    }

    public LobbyOperationResponse SetLobbyReady(SetLobbyReadyRequest request)
    {
        var session = AuthenticateSession(request.SessionToken);
        lock (_syncRoot)
        {
            if (!_store.TryGetLobby(request.LobbyId, out var lobby))
            {
                return new LobbyOperationResponse(false, null, "Lobby does not exist.");
            }

            var index = FindLobbyPlayerIndex(lobby, session.PlayerId);
            if (index < 0)
            {
                return new LobbyOperationResponse(false, ToLobbyInfo(lobby), "Player is not in lobby.");
            }

            lobby.Players[index].IsReady = request.IsReady;
            lobby.UpdatedAtUnixTimeMilliseconds = _clock.UtcNowUnixTimeMilliseconds;
            _store.SaveLobby(lobby);
            TouchPresenceUnderLock(session.PlayerId, OnlineConnectionStatus.InLobby, lobbyId: lobby.LobbyId);
            return new LobbyOperationResponse(true, ToLobbyInfo(lobby));
        }
    }

    public StartLobbyBattleResponse StartLobbyBattle(StartLobbyBattleRequest request)
    {
        var session = AuthenticateSession(request.SessionToken);
        lock (_syncRoot)
        {
            if (!_store.TryGetLobby(request.LobbyId, out var lobby))
            {
                return new StartLobbyBattleResponse(false, null, null, "Lobby does not exist.");
            }

            if (lobby.OwnerPlayerId != session.PlayerId)
            {
                return new StartLobbyBattleResponse(false, null, ToLobbyInfo(lobby), "Only the lobby owner can start the battle.");
            }

            if (lobby.Status != OnlineLobbyStatus.Waiting)
            {
                return new StartLobbyBattleResponse(false, lobby.BattleId, ToLobbyInfo(lobby), "Lobby battle has already started or closed.");
            }

            var startFailure = ValidateLobbyStart(lobby);
            if (startFailure is not null)
            {
                return new StartLobbyBattleResponse(false, null, ToLobbyInfo(lobby), startFailure);
            }

            var battleId = _idGenerator.NewId("battle");
            if (!TryCreateBattleFromLobby(lobby, battleId, out var reason))
            {
                return new StartLobbyBattleResponse(false, null, ToLobbyInfo(lobby), reason ?? "Battle could not be created.");
            }

            lobby.Status = OnlineLobbyStatus.InBattle;
            lobby.BattleId = battleId;
            lobby.UpdatedAtUnixTimeMilliseconds = _clock.UtcNowUnixTimeMilliseconds;
            _store.SaveLobby(lobby);
            for (var i = 0; i < lobby.Players.Count; i++)
            {
                TouchPresenceUnderLock(lobby.Players[i].PlayerId, OnlineConnectionStatus.InBattle, battleId: battleId);
            }

            return new StartLobbyBattleResponse(true, battleId, ToLobbyInfo(lobby));
        }
    }

    public MatchmakingTicketResponse EnqueueMatchmaking(EnqueueMatchmakingRequest request)
    {
        var session = AuthenticateSession(request.SessionToken);
        if (string.IsNullOrWhiteSpace(request.ScenarioName))
        {
            return new MatchmakingTicketResponse(false, null, "Scenario name is required.");
        }

        lock (_syncRoot)
        {
            var existingTicket = FindActiveTicketForPlayer(session.PlayerId);
            if (existingTicket is not null)
            {
                return new MatchmakingTicketResponse(true, ToTicketInfo(existingTicket));
            }

            var now = _clock.UtcNowUnixTimeMilliseconds;
            var ticket = new OnlineMatchmakingTicket(
                _idGenerator.NewId("ticket"),
                request.ScenarioName,
                session.PlayerId,
                now);
            var opponent = FindQueuedOpponent(ticket);
            _store.SaveMatchmakingTicket(ticket);
            TouchPresenceUnderLock(session.PlayerId, OnlineConnectionStatus.Online);

            if (opponent is not null)
            {
                var battleId = _idGenerator.NewId("match");
                var participants = CreateTwoPlayerParticipants(opponent.PlayerId, ticket.PlayerId);
                if (!_battleDefinitionFactory.TryCreateBattleDefinition(
                    ticket.ScenarioName,
                    battleId,
                    participants,
                    out var definition,
                    out var reason))
                {
                    ticket.Status = MatchmakingTicketStatus.Cancelled;
                    ticket.UpdatedAtUnixTimeMilliseconds = now;
                    _store.SaveMatchmakingTicket(ticket);
                    return new MatchmakingTicketResponse(false, ToTicketInfo(ticket), reason ?? "Match battle could not be created.");
                }

                _battleApplication.CreateBattle(definition);
                opponent.Status = MatchmakingTicketStatus.Matched;
                opponent.BattleId = battleId;
                opponent.UpdatedAtUnixTimeMilliseconds = now;
                ticket.Status = MatchmakingTicketStatus.Matched;
                ticket.BattleId = battleId;
                ticket.UpdatedAtUnixTimeMilliseconds = now;
                _store.SaveMatchmakingTicket(opponent);
                _store.SaveMatchmakingTicket(ticket);
                TouchPresenceUnderLock(opponent.PlayerId, OnlineConnectionStatus.InBattle, battleId: battleId);
                TouchPresenceUnderLock(ticket.PlayerId, OnlineConnectionStatus.InBattle, battleId: battleId);
            }

            return new MatchmakingTicketResponse(true, ToTicketInfo(ticket));
        }
    }

    public MatchmakingTicketResponse GetMatchmakingTicket(GetMatchmakingTicketRequest request)
    {
        var session = AuthenticateSession(request.SessionToken);
        lock (_syncRoot)
        {
            if (!_store.TryGetMatchmakingTicket(request.TicketId, out var ticket))
            {
                return new MatchmakingTicketResponse(false, null, "Ticket does not exist.");
            }

            if (ticket.PlayerId != session.PlayerId)
            {
                return new MatchmakingTicketResponse(false, null, "Ticket belongs to another player.");
            }

            return new MatchmakingTicketResponse(true, ToTicketInfo(ticket));
        }
    }

    public MatchmakingTicketResponse CancelMatchmaking(CancelMatchmakingRequest request)
    {
        var session = AuthenticateSession(request.SessionToken);
        lock (_syncRoot)
        {
            if (!_store.TryGetMatchmakingTicket(request.TicketId, out var ticket))
            {
                return new MatchmakingTicketResponse(false, null, "Ticket does not exist.");
            }

            if (ticket.PlayerId != session.PlayerId)
            {
                return new MatchmakingTicketResponse(false, null, "Ticket belongs to another player.");
            }

            if (ticket.Status == MatchmakingTicketStatus.Queued)
            {
                ticket.Status = MatchmakingTicketStatus.Cancelled;
                ticket.UpdatedAtUnixTimeMilliseconds = _clock.UtcNowUnixTimeMilliseconds;
                _store.SaveMatchmakingTicket(ticket);
            }

            return new MatchmakingTicketResponse(true, ToTicketInfo(ticket));
        }
    }

    private OnlineAuthSession AuthenticateSession(OnlineSessionToken token)
    {
        if (string.IsNullOrWhiteSpace(token.Value))
        {
            throw new InvalidOperationException("Session token is required.");
        }

        lock (_syncRoot)
        {
            if (!_store.TryGetSession(token, out var session))
            {
                throw new InvalidOperationException("Session token is unknown.");
            }

            if (session.ExpiresAtUnixTimeMilliseconds <= _clock.UtcNowUnixTimeMilliseconds)
            {
                _store.RemoveSession(token);
                throw new InvalidOperationException("Session token has expired.");
            }

            return session;
        }
    }

    private OnlinePresenceRecord TouchPresence(
        PlayerId playerId,
        OnlineConnectionStatus status,
        string? lobbyId = null,
        string? battleId = null)
    {
        lock (_syncRoot)
        {
            return TouchPresenceUnderLock(playerId, status, lobbyId, battleId);
        }
    }

    private OnlinePresenceRecord TouchPresenceUnderLock(
        PlayerId playerId,
        OnlineConnectionStatus status,
        string? lobbyId = null,
        string? battleId = null)
    {
        var presence = GetOrCreatePresence(playerId) with
        {
            Status = status,
            LobbyId = lobbyId,
            BattleId = battleId,
            LastSeenUnixTimeMilliseconds = _clock.UtcNowUnixTimeMilliseconds
        };
        _store.UpsertPresence(presence);
        return presence;
    }

    private OnlinePresenceRecord GetOrCreatePresence(PlayerId playerId)
    {
        return _store.GetPresence(playerId)
            ?? new OnlinePresenceRecord(
                playerId,
                OnlineConnectionStatus.Online,
                null,
                null,
                _clock.UtcNowUnixTimeMilliseconds,
                _store.GetConnectionCount(playerId));
    }

    private OnlineMatchmakingTicket? FindActiveTicketForPlayer(PlayerId playerId)
    {
        var tickets = _store.GetMatchmakingTickets();
        for (var i = 0; i < tickets.Count; i++)
        {
            var ticket = tickets[i];
            if (ticket.PlayerId == playerId
                && (ticket.Status == MatchmakingTicketStatus.Queued || ticket.Status == MatchmakingTicketStatus.Matched))
            {
                return ticket;
            }
        }

        return null;
    }

    private OnlineMatchmakingTicket? FindQueuedOpponent(OnlineMatchmakingTicket requester)
    {
        var tickets = _store.GetMatchmakingTickets();
        for (var i = 0; i < tickets.Count; i++)
        {
            var ticket = tickets[i];
            if (ticket.Status == MatchmakingTicketStatus.Queued
                && ticket.PlayerId != requester.PlayerId
                && string.Equals(ticket.ScenarioName, requester.ScenarioName, StringComparison.OrdinalIgnoreCase))
            {
                return ticket;
            }
        }

        return null;
    }

    private bool TryCreateBattleFromLobby(OnlineLobby lobby, string battleId, out string? reason)
    {
        var participants = CreateTwoPlayerParticipants(lobby.Players[0].PlayerId, lobby.Players[1].PlayerId);
        if (!_battleDefinitionFactory.TryCreateBattleDefinition(lobby.ScenarioName, battleId, participants, out var definition, out reason))
        {
            return false;
        }

        _battleApplication.CreateBattle(definition);
        return true;
    }

    private static OnlineBattleParticipant[] CreateTwoPlayerParticipants(PlayerId heroes, PlayerId enemies)
    {
        return new[]
        {
            new OnlineBattleParticipant(heroes, TeamSide.Heroes),
            new OnlineBattleParticipant(enemies, TeamSide.Enemies)
        };
    }

    private static string? ValidateLobbyStart(OnlineLobby lobby)
    {
        if (lobby.Players.Count < 2)
        {
            return "At least two players are required.";
        }

        if (lobby.Players.Count > 2)
        {
            return "The current battle factory supports two-player battles.";
        }

        for (var i = 0; i < lobby.Players.Count; i++)
        {
            if (!lobby.Players[i].IsReady)
            {
                return "All players must be ready.";
            }
        }

        return null;
    }

    private LobbyInfo ToLobbyInfo(OnlineLobby lobby)
    {
        var players = new LobbyPlayerInfo[lobby.Players.Count];
        for (var i = 0; i < lobby.Players.Count; i++)
        {
            var player = lobby.Players[i];
            var presence = _store.GetPresence(player.PlayerId)
                ?? new OnlinePresenceRecord(player.PlayerId, OnlineConnectionStatus.Offline, null, null, 0, 0);
            players[i] = new LobbyPlayerInfo(
                player.PlayerId,
                player.DisplayName,
                player.IsOwner,
                player.IsReady,
                presence.Status,
                presence.LastSeenUnixTimeMilliseconds);
        }

        return new LobbyInfo(
            lobby.LobbyId,
            lobby.ScenarioName,
            lobby.Name,
            lobby.Status,
            lobby.OwnerPlayerId,
            lobby.MaxPlayers,
            lobby.IsPrivate,
            lobby.BattleId,
            players,
            lobby.CreatedAtUnixTimeMilliseconds,
            lobby.UpdatedAtUnixTimeMilliseconds);
    }

    private MatchmakingTicketInfo ToTicketInfo(OnlineMatchmakingTicket ticket)
    {
        return new MatchmakingTicketInfo(
            ticket.TicketId,
            ticket.ScenarioName,
            ticket.Status,
            ticket.PlayerId,
            ticket.BattleId,
            ticket.CreatedAtUnixTimeMilliseconds,
            ticket.UpdatedAtUnixTimeMilliseconds);
    }

    private OnlinePresenceInfo ToPresenceInfo(OnlinePresenceRecord presence)
    {
        return new OnlinePresenceInfo(
            presence.PlayerId,
            presence.Status,
            presence.LobbyId,
            presence.BattleId,
            presence.LastSeenUnixTimeMilliseconds,
            _store.GetConnectionCount(presence.PlayerId));
    }

    private static int FindLobbyPlayerIndex(OnlineLobby lobby, PlayerId playerId)
    {
        for (var i = 0; i < lobby.Players.Count; i++)
        {
            if (lobby.Players[i].PlayerId == playerId)
            {
                return i;
            }
        }

        return -1;
    }

    private static string? NormalizeDisplayName(string displayName)
    {
        var normalized = displayName.Trim();
        if (normalized.Length == 0)
        {
            return null;
        }

        return normalized.Length <= 32 ? normalized : normalized[..32];
    }
}

public interface IOnlineClock
{
    long UtcNowUnixTimeMilliseconds { get; }
}

public sealed class SystemOnlineClock : IOnlineClock
{
    public static SystemOnlineClock Instance { get; } = new();

    private SystemOnlineClock()
    {
    }

    public long UtcNowUnixTimeMilliseconds => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
}

public interface IOnlineIdGenerator
{
    string NewId(string prefix);
    string NewSecret(string prefix);
}

public sealed class SecureOnlineIdGenerator : IOnlineIdGenerator
{
    public static SecureOnlineIdGenerator Instance { get; } = new();

    private SecureOnlineIdGenerator()
    {
    }

    public string NewId(string prefix)
    {
        return $"{prefix}-{Guid.NewGuid():N}";
    }

    public string NewSecret(string prefix)
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return $"{prefix}-{Convert.ToHexString(bytes).ToLowerInvariant()}";
    }
}
