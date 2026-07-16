namespace CommandBattle.Online;

public sealed record OnlineAuthSession(
    PlayerId PlayerId,
    string DisplayName,
    OnlineSessionToken SessionToken,
    string? ClientInstanceId,
    long CreatedAtUnixTimeMilliseconds,
    long ExpiresAtUnixTimeMilliseconds);

public sealed record OnlinePresenceRecord(
    PlayerId PlayerId,
    OnlineConnectionStatus Status,
    string? LobbyId,
    string? BattleId,
    long LastSeenUnixTimeMilliseconds,
    int ConnectionCount);

public sealed class OnlineLobby
{
    public OnlineLobby(
        string lobbyId,
        string scenarioName,
        string name,
        int maxPlayers,
        bool isPrivate,
        PlayerId ownerPlayerId,
        long createdAtUnixTimeMilliseconds)
    {
        LobbyId = lobbyId;
        ScenarioName = scenarioName;
        Name = name;
        MaxPlayers = maxPlayers;
        IsPrivate = isPrivate;
        OwnerPlayerId = ownerPlayerId;
        CreatedAtUnixTimeMilliseconds = createdAtUnixTimeMilliseconds;
        UpdatedAtUnixTimeMilliseconds = createdAtUnixTimeMilliseconds;
    }

    public string LobbyId { get; }
    public string ScenarioName { get; }
    public string Name { get; }
    public int MaxPlayers { get; }
    public bool IsPrivate { get; }
    public PlayerId OwnerPlayerId { get; set; }
    public OnlineLobbyStatus Status { get; set; } = OnlineLobbyStatus.Waiting;
    public string? BattleId { get; set; }
    public long CreatedAtUnixTimeMilliseconds { get; }
    public long UpdatedAtUnixTimeMilliseconds { get; set; }
    public List<OnlineLobbyPlayer> Players { get; } = new(2);
}

public sealed class OnlineLobbyPlayer
{
    public OnlineLobbyPlayer(
        PlayerId playerId,
        string displayName,
        bool isOwner,
        bool isReady,
        long joinedAtUnixTimeMilliseconds)
    {
        PlayerId = playerId;
        DisplayName = displayName;
        IsOwner = isOwner;
        IsReady = isReady;
        JoinedAtUnixTimeMilliseconds = joinedAtUnixTimeMilliseconds;
    }

    public PlayerId PlayerId { get; }
    public string DisplayName { get; }
    public bool IsOwner { get; set; }
    public bool IsReady { get; set; }
    public long JoinedAtUnixTimeMilliseconds { get; }
}

public sealed class OnlineMatchmakingTicket
{
    public OnlineMatchmakingTicket(
        string ticketId,
        string scenarioName,
        PlayerId playerId,
        long createdAtUnixTimeMilliseconds)
    {
        TicketId = ticketId;
        ScenarioName = scenarioName;
        PlayerId = playerId;
        CreatedAtUnixTimeMilliseconds = createdAtUnixTimeMilliseconds;
        UpdatedAtUnixTimeMilliseconds = createdAtUnixTimeMilliseconds;
    }

    public string TicketId { get; }
    public string ScenarioName { get; }
    public PlayerId PlayerId { get; }
    public MatchmakingTicketStatus Status { get; set; } = MatchmakingTicketStatus.Queued;
    public string? BattleId { get; set; }
    public long CreatedAtUnixTimeMilliseconds { get; }
    public long UpdatedAtUnixTimeMilliseconds { get; set; }
}

public interface IOnlinePlatformStore
{
    void SaveSession(OnlineAuthSession session);
    bool TryGetSession(OnlineSessionToken token, out OnlineAuthSession session);
    void RemoveSession(OnlineSessionToken token);

    void UpsertPresence(OnlinePresenceRecord presence);
    OnlinePresenceRecord? GetPresence(PlayerId playerId);
    void AddConnection(PlayerId playerId, string connectionId);
    void RemoveConnection(PlayerId playerId, string connectionId);
    int GetConnectionCount(PlayerId playerId);

    void SaveLobby(OnlineLobby lobby);
    bool TryGetLobby(string lobbyId, out OnlineLobby lobby);
    IReadOnlyList<OnlineLobby> GetLobbies();

    void SaveMatchmakingTicket(OnlineMatchmakingTicket ticket);
    bool TryGetMatchmakingTicket(string ticketId, out OnlineMatchmakingTicket ticket);
    IReadOnlyList<OnlineMatchmakingTicket> GetMatchmakingTickets();
}

public sealed class InMemoryOnlinePlatformStore : IOnlinePlatformStore
{
    private readonly Dictionary<OnlineSessionToken, OnlineAuthSession> _sessions = new();
    private readonly Dictionary<PlayerId, OnlinePresenceRecord> _presence = new();
    private readonly Dictionary<PlayerId, HashSet<string>> _connections = new();
    private readonly Dictionary<string, OnlineLobby> _lobbies = new(StringComparer.Ordinal);
    private readonly Dictionary<string, OnlineMatchmakingTicket> _tickets = new(StringComparer.Ordinal);

    public void SaveSession(OnlineAuthSession session)
    {
        _sessions[session.SessionToken] = session;
    }

    public bool TryGetSession(OnlineSessionToken token, out OnlineAuthSession session)
    {
        return _sessions.TryGetValue(token, out session!);
    }

    public void RemoveSession(OnlineSessionToken token)
    {
        _sessions.Remove(token);
    }

    public void UpsertPresence(OnlinePresenceRecord presence)
    {
        var connectionCount = GetConnectionCount(presence.PlayerId);
        _presence[presence.PlayerId] = presence with { ConnectionCount = connectionCount };
    }

    public OnlinePresenceRecord? GetPresence(PlayerId playerId)
    {
        return _presence.TryGetValue(playerId, out var presence)
            ? presence with { ConnectionCount = GetConnectionCount(playerId) }
            : null;
    }

    public void AddConnection(PlayerId playerId, string connectionId)
    {
        if (!_connections.TryGetValue(playerId, out var connections))
        {
            connections = new HashSet<string>(StringComparer.Ordinal);
            _connections[playerId] = connections;
        }

        connections.Add(connectionId);
        if (_presence.TryGetValue(playerId, out var presence))
        {
            _presence[playerId] = presence with { ConnectionCount = connections.Count };
        }
    }

    public void RemoveConnection(PlayerId playerId, string connectionId)
    {
        if (!_connections.TryGetValue(playerId, out var connections))
        {
            return;
        }

        connections.Remove(connectionId);
        if (connections.Count == 0)
        {
            _connections.Remove(playerId);
        }

        if (_presence.TryGetValue(playerId, out var presence))
        {
            _presence[playerId] = presence with { ConnectionCount = GetConnectionCount(playerId) };
        }
    }

    public int GetConnectionCount(PlayerId playerId)
    {
        return _connections.TryGetValue(playerId, out var connections) ? connections.Count : 0;
    }

    public void SaveLobby(OnlineLobby lobby)
    {
        _lobbies[lobby.LobbyId] = lobby;
    }

    public bool TryGetLobby(string lobbyId, out OnlineLobby lobby)
    {
        return _lobbies.TryGetValue(lobbyId, out lobby!);
    }

    public IReadOnlyList<OnlineLobby> GetLobbies()
    {
        if (_lobbies.Count == 0)
        {
            return Array.Empty<OnlineLobby>();
        }

        var result = new OnlineLobby[_lobbies.Count];
        var index = 0;
        foreach (var lobby in _lobbies.Values)
        {
            result[index++] = lobby;
        }

        Array.Sort(result, static (left, right) =>
        {
            var created = left.CreatedAtUnixTimeMilliseconds.CompareTo(right.CreatedAtUnixTimeMilliseconds);
            return created != 0
                ? created
                : StringComparer.Ordinal.Compare(left.LobbyId, right.LobbyId);
        });
        return result;
    }

    public void SaveMatchmakingTicket(OnlineMatchmakingTicket ticket)
    {
        _tickets[ticket.TicketId] = ticket;
    }

    public bool TryGetMatchmakingTicket(string ticketId, out OnlineMatchmakingTicket ticket)
    {
        return _tickets.TryGetValue(ticketId, out ticket!);
    }

    public IReadOnlyList<OnlineMatchmakingTicket> GetMatchmakingTickets()
    {
        if (_tickets.Count == 0)
        {
            return Array.Empty<OnlineMatchmakingTicket>();
        }

        var result = new OnlineMatchmakingTicket[_tickets.Count];
        var index = 0;
        foreach (var ticket in _tickets.Values)
        {
            result[index++] = ticket;
        }

        Array.Sort(result, static (left, right) =>
        {
            var created = left.CreatedAtUnixTimeMilliseconds.CompareTo(right.CreatedAtUnixTimeMilliseconds);
            return created != 0
                ? created
                : StringComparer.Ordinal.Compare(left.TicketId, right.TicketId);
        });
        return result;
    }
}
