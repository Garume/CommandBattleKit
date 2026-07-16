using CommandBattle.Kernel;
using CommandBattle.Online;
using CommandBattle.Scenarios;
using CommandBattle.Transport.MagicOnion;
using MagicOnion;
using MagicOnion.Server;

namespace CommandBattle.Server.MagicOnion;

public sealed class BattleService : ServiceBase<IBattleService>, IBattleService
{
    private readonly OnlineBattleApplication _application;
    private readonly OnlinePlatformApplication _platform;
    private readonly BattleScenarioSource _scenarioSource;

    public BattleService(
        OnlineBattleApplication application,
        OnlinePlatformApplication platform,
        BattleScenarioSource scenarioSource)
    {
        _application = application;
        _platform = platform;
        _scenarioSource = scenarioSource;
    }

    public UnaryResult<LoginResponse> LoginAsync(LoginRequest request)
    {
        return new(_platform.Login(request));
    }

    public UnaryResult<HeartbeatResponse> HeartbeatAsync(HeartbeatRequest request)
    {
        return new(_platform.Heartbeat(request));
    }

    public UnaryResult<ListLobbiesResponse> ListLobbiesAsync(ListLobbiesRequest request)
    {
        return new(_platform.ListLobbies(request));
    }

    public UnaryResult<LobbyOperationResponse> GetLobbyAsync(GetLobbyRequest request)
    {
        return new(_platform.GetLobby(request));
    }

    public UnaryResult<LobbyOperationResponse> CreateLobbyAsync(CreateLobbyRequest request)
    {
        return new(_platform.CreateLobby(request));
    }

    public UnaryResult<LobbyOperationResponse> JoinLobbyAsync(JoinLobbyRequest request)
    {
        return new(_platform.JoinLobby(request));
    }

    public UnaryResult<LobbyOperationResponse> LeaveLobbyAsync(LeaveLobbyRequest request)
    {
        return new(_platform.LeaveLobby(request));
    }

    public UnaryResult<LobbyOperationResponse> SetLobbyReadyAsync(SetLobbyReadyRequest request)
    {
        return new(_platform.SetLobbyReady(request));
    }

    public UnaryResult<StartLobbyBattleResponse> StartLobbyBattleAsync(StartLobbyBattleRequest request)
    {
        return new(_platform.StartLobbyBattle(request));
    }

    public UnaryResult<MatchmakingTicketResponse> EnqueueMatchmakingAsync(EnqueueMatchmakingRequest request)
    {
        return new(_platform.EnqueueMatchmaking(request));
    }

    public UnaryResult<MatchmakingTicketResponse> GetMatchmakingTicketAsync(GetMatchmakingTicketRequest request)
    {
        return new(_platform.GetMatchmakingTicket(request));
    }

    public UnaryResult<MatchmakingTicketResponse> CancelMatchmakingAsync(CancelMatchmakingRequest request)
    {
        return new(_platform.CancelMatchmaking(request));
    }

    public UnaryResult<CreateOnlineBattleResult> CreateDemoBattleAsync(CreateDemoBattleRequest request)
    {
        var scenario = _scenarioSource.Create(request.ScenarioName);
        var battleId = string.IsNullOrWhiteSpace(request.BattleId)
            ? scenario.Setup.BattleId
            : request.BattleId;
        var setup = scenario.Setup with { BattleId = battleId };

        return new(_application.CreateBattle(new OnlineBattleDefinition(
            battleId,
            setup,
            scenario.Rules,
            new Dictionary<PlayerId, TeamSide>
            {
                [request.HeroesPlayerId] = TeamSide.Heroes,
                [request.EnemiesPlayerId] = TeamSide.Enemies
            },
            scenario.RulesetId,
            scenario.Rules.RulesVersion)));
    }

    public UnaryResult<OnlinePlayerView> GetPlayerViewAsync(GetPlayerViewRequest request, PlayerId playerId)
    {
        return new(_application.GetPlayerView(request, new AuthenticatedPlayer(playerId)));
    }

    public UnaryResult<OnlinePlayerView> GetAuthenticatedPlayerViewAsync(GetPlayerViewRequest request, OnlineSessionToken sessionToken)
    {
        return new(_platform.GetPlayerView(request, sessionToken));
    }

    public UnaryResult<OnlineBattleUpdate> GetBattleUpdatesAsync(GetBattleUpdatesRequest request, PlayerId playerId)
    {
        return new(_application.GetBattleUpdates(request, new AuthenticatedPlayer(playerId)));
    }

    public UnaryResult<OnlineBattleUpdate> GetAuthenticatedBattleUpdatesAsync(GetBattleUpdatesRequest request, OnlineSessionToken sessionToken)
    {
        return new(_platform.GetBattleUpdates(request, sessionToken));
    }

    public UnaryResult<OnlineReconnectSnapshot> GetReconnectSnapshotAsync(GetReconnectSnapshotRequest request, PlayerId playerId)
    {
        return new(_application.GetReconnectSnapshot(request, new AuthenticatedPlayer(playerId)));
    }

    public UnaryResult<OnlineReconnectSnapshot> GetAuthenticatedReconnectSnapshotAsync(GetReconnectSnapshotRequest request, OnlineSessionToken sessionToken)
    {
        return new(_platform.GetReconnectSnapshot(request, sessionToken));
    }

    public UnaryResult<SubmitCommandResponse> SubmitCommandAsync(CommandSubmitDto command, PlayerId playerId)
    {
        return new(_application.SubmitCommand(command, new AuthenticatedPlayer(playerId)));
    }

    public UnaryResult<SubmitCommandResponse> SubmitAuthenticatedCommandAsync(CommandSubmitDto command, OnlineSessionToken sessionToken)
    {
        return new(_platform.SubmitCommand(command, sessionToken));
    }
}
