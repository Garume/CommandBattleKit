using CommandBattle.Kernel;
using MessagePack;

namespace CommandBattle.Online;

[MessagePackObject(true)]
public readonly record struct OnlineSessionToken(string Value)
{
    public override string ToString() => Value;
}

public enum OnlineLoginStatus
{
    Succeeded,
    Rejected
}

public enum OnlineConnectionStatus
{
    Offline,
    Online,
    InLobby,
    InBattle
}

public enum OnlineLobbyStatus
{
    Waiting,
    InBattle,
    Closed
}

public enum MatchmakingTicketStatus
{
    Queued,
    Matched,
    Cancelled
}

[MessagePackObject(true)]
public readonly record struct OnlineBattleParticipant(
    PlayerId PlayerId,
    TeamSide Side);

[MessagePackObject(true)]
public readonly record struct LoginRequest(
    string DisplayName,
    string? ClientInstanceId = null);

[MessagePackObject(true)]
public readonly record struct LoginResponse(
    OnlineLoginStatus Status,
    PlayerId PlayerId,
    OnlineSessionToken SessionToken,
    string DisplayName,
    long ExpiresAtUnixTimeMilliseconds,
    string? Reason = null);

[MessagePackObject(true)]
public readonly record struct HeartbeatRequest(
    OnlineSessionToken SessionToken,
    string? LobbyId = null,
    string? BattleId = null,
    string? ClientInstanceId = null);

[MessagePackObject(true)]
public readonly record struct HeartbeatResponse(
    bool Succeeded,
    OnlinePresenceInfo Presence,
    long ServerTimeUnixTimeMilliseconds,
    long SessionExpiresAtUnixTimeMilliseconds,
    string? Reason = null);

[MessagePackObject(true)]
public readonly record struct OnlinePresenceInfo(
    PlayerId PlayerId,
    OnlineConnectionStatus Status,
    string? LobbyId,
    string? BattleId,
    long LastSeenUnixTimeMilliseconds,
    int ConnectionCount);

[MessagePackObject(true)]
public readonly record struct LobbyPlayerInfo(
    PlayerId PlayerId,
    string DisplayName,
    bool IsOwner,
    bool IsReady,
    OnlineConnectionStatus ConnectionStatus,
    long LastSeenUnixTimeMilliseconds);

[MessagePackObject(true)]
public readonly record struct LobbyInfo(
    string LobbyId,
    string ScenarioName,
    string Name,
    OnlineLobbyStatus Status,
    PlayerId OwnerPlayerId,
    int MaxPlayers,
    bool IsPrivate,
    string? BattleId,
    LobbyPlayerInfo[] Players,
    long CreatedAtUnixTimeMilliseconds,
    long UpdatedAtUnixTimeMilliseconds);

[MessagePackObject(true)]
public readonly record struct ListLobbiesRequest(
    OnlineSessionToken SessionToken,
    string? ScenarioName = null,
    bool IncludePrivate = false);

[MessagePackObject(true)]
public readonly record struct ListLobbiesResponse(
    bool Succeeded,
    LobbyInfo[] Lobbies,
    string? Reason = null);

[MessagePackObject(true)]
public readonly record struct GetLobbyRequest(
    OnlineSessionToken SessionToken,
    string LobbyId);

[MessagePackObject(true)]
public readonly record struct CreateLobbyRequest(
    OnlineSessionToken SessionToken,
    string ScenarioName,
    string Name,
    int MaxPlayers = 2,
    bool IsPrivate = false,
    string? RequestedLobbyId = null);

[MessagePackObject(true)]
public readonly record struct JoinLobbyRequest(
    OnlineSessionToken SessionToken,
    string LobbyId);

[MessagePackObject(true)]
public readonly record struct LeaveLobbyRequest(
    OnlineSessionToken SessionToken,
    string LobbyId);

[MessagePackObject(true)]
public readonly record struct SetLobbyReadyRequest(
    OnlineSessionToken SessionToken,
    string LobbyId,
    bool IsReady);

[MessagePackObject(true)]
public readonly record struct LobbyOperationResponse(
    bool Succeeded,
    LobbyInfo? Lobby,
    string? Reason = null);

[MessagePackObject(true)]
public readonly record struct StartLobbyBattleRequest(
    OnlineSessionToken SessionToken,
    string LobbyId);

[MessagePackObject(true)]
public readonly record struct StartLobbyBattleResponse(
    bool Succeeded,
    string? BattleId,
    LobbyInfo? Lobby,
    string? Reason = null);

[MessagePackObject(true)]
public readonly record struct EnqueueMatchmakingRequest(
    OnlineSessionToken SessionToken,
    string ScenarioName);

[MessagePackObject(true)]
public readonly record struct GetMatchmakingTicketRequest(
    OnlineSessionToken SessionToken,
    string TicketId);

[MessagePackObject(true)]
public readonly record struct CancelMatchmakingRequest(
    OnlineSessionToken SessionToken,
    string TicketId);

[MessagePackObject(true)]
public readonly record struct MatchmakingTicketInfo(
    string TicketId,
    string ScenarioName,
    MatchmakingTicketStatus Status,
    PlayerId PlayerId,
    string? BattleId,
    long CreatedAtUnixTimeMilliseconds,
    long UpdatedAtUnixTimeMilliseconds);

[MessagePackObject(true)]
public readonly record struct MatchmakingTicketResponse(
    bool Succeeded,
    MatchmakingTicketInfo? Ticket,
    string? Reason = null);

public interface IOnlineBattleDefinitionFactory
{
    bool TryCreateBattleDefinition(
        string scenarioName,
        string battleId,
        IReadOnlyList<OnlineBattleParticipant> participants,
        out OnlineBattleDefinition definition,
        out string? reason);
}
