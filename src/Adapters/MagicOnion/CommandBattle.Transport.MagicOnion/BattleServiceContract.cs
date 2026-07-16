using CommandBattle.Online;
using MagicOnion;
using MessagePack;

namespace CommandBattle.Transport.MagicOnion;

public interface IBattleService : IService<IBattleService>
{
    UnaryResult<LoginResponse> LoginAsync(LoginRequest request);

    UnaryResult<HeartbeatResponse> HeartbeatAsync(HeartbeatRequest request);

    UnaryResult<ListLobbiesResponse> ListLobbiesAsync(ListLobbiesRequest request);

    UnaryResult<LobbyOperationResponse> GetLobbyAsync(GetLobbyRequest request);

    UnaryResult<LobbyOperationResponse> CreateLobbyAsync(CreateLobbyRequest request);

    UnaryResult<LobbyOperationResponse> JoinLobbyAsync(JoinLobbyRequest request);

    UnaryResult<LobbyOperationResponse> LeaveLobbyAsync(LeaveLobbyRequest request);

    UnaryResult<LobbyOperationResponse> SetLobbyReadyAsync(SetLobbyReadyRequest request);

    UnaryResult<StartLobbyBattleResponse> StartLobbyBattleAsync(StartLobbyBattleRequest request);

    UnaryResult<MatchmakingTicketResponse> EnqueueMatchmakingAsync(EnqueueMatchmakingRequest request);

    UnaryResult<MatchmakingTicketResponse> GetMatchmakingTicketAsync(GetMatchmakingTicketRequest request);

    UnaryResult<MatchmakingTicketResponse> CancelMatchmakingAsync(CancelMatchmakingRequest request);

    UnaryResult<CreateOnlineBattleResult> CreateDemoBattleAsync(CreateDemoBattleRequest request);

    UnaryResult<OnlinePlayerView> GetPlayerViewAsync(GetPlayerViewRequest request, PlayerId playerId);

    UnaryResult<OnlinePlayerView> GetAuthenticatedPlayerViewAsync(GetPlayerViewRequest request, OnlineSessionToken sessionToken);

    UnaryResult<OnlineBattleUpdate> GetBattleUpdatesAsync(GetBattleUpdatesRequest request, PlayerId playerId);

    UnaryResult<OnlineBattleUpdate> GetAuthenticatedBattleUpdatesAsync(GetBattleUpdatesRequest request, OnlineSessionToken sessionToken);

    UnaryResult<OnlineReconnectSnapshot> GetReconnectSnapshotAsync(GetReconnectSnapshotRequest request, PlayerId playerId);

    UnaryResult<OnlineReconnectSnapshot> GetAuthenticatedReconnectSnapshotAsync(GetReconnectSnapshotRequest request, OnlineSessionToken sessionToken);

    UnaryResult<SubmitCommandResponse> SubmitCommandAsync(CommandSubmitDto command, PlayerId playerId);

    UnaryResult<SubmitCommandResponse> SubmitAuthenticatedCommandAsync(CommandSubmitDto command, OnlineSessionToken sessionToken);
}
[MessagePackObject(true)]
public sealed record CreateDemoBattleRequest(
    string ScenarioName,
    string BattleId,
    PlayerId HeroesPlayerId,
    PlayerId EnemiesPlayerId);

public interface IBattleHub : IStreamingHub<IBattleHub, IBattleHubReceiver>
{
    ValueTask<OnlineReconnectSnapshot> JoinBattleAsync(string battleId, PlayerId playerId, long afterViewerSequence = 0);

    ValueTask<OnlineReconnectSnapshot> JoinBattleWithSessionAsync(string battleId, OnlineSessionToken sessionToken, long afterViewerSequence = 0);

    ValueTask LeaveBattleAsync();

    ValueTask<SubmitCommandResponse> SubmitCommandAsync(CommandSubmitDto command);
}

public interface IBattleHubReceiver
{
    void OnReconnectSnapshot(OnlineReconnectSnapshot snapshot);

    void OnBattleUpdate(OnlineBattleUpdate update);

    void OnCommandResponse(SubmitCommandResponse response);
}
