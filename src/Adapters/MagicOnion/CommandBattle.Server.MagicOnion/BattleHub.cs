using CommandBattle.Online;
using CommandBattle.Transport.MagicOnion;
using MagicOnion.Server.Hubs;

namespace CommandBattle.Server.MagicOnion;

public sealed class BattleHub : StreamingHubBase<IBattleHub, IBattleHubReceiver>, IBattleHub
{
    private readonly OnlineBattleApplication _application;
    private readonly OnlinePlatformApplication _platform;
    private readonly BattleHubPushService _pushService;
    private string? _battleId;
    private PlayerId? _playerId;
    private OnlineSessionToken? _sessionToken;

    public BattleHub(
        OnlineBattleApplication application,
        OnlinePlatformApplication platform,
        BattleHubPushService pushService)
    {
        _application = application;
        _platform = platform;
        _pushService = pushService;
    }

    public ValueTask<OnlineReconnectSnapshot> JoinBattleAsync(string battleId, PlayerId playerId, long afterViewerSequence = 0)
    {
        _battleId = battleId;
        _playerId = playerId;

        var snapshot = _application.GetReconnectSnapshot(
            new GetReconnectSnapshotRequest(battleId, afterViewerSequence),
            new AuthenticatedPlayer(playerId));
        var lastSequence = snapshot.Events.Count == 0
            ? afterViewerSequence
            : snapshot.Events.LastViewerSequence;

        _pushService.Register(ConnectionId, battleId, playerId, Client, lastSequence);
        Client.OnReconnectSnapshot(snapshot);
        return ValueTask.FromResult(snapshot);
    }

    public ValueTask<OnlineReconnectSnapshot> JoinBattleWithSessionAsync(string battleId, OnlineSessionToken sessionToken, long afterViewerSequence = 0)
    {
        var authenticated = _platform.Authenticate(sessionToken);
        _battleId = battleId;
        _playerId = authenticated.PlayerId;
        _sessionToken = sessionToken;

        var snapshot = _platform.GetReconnectSnapshot(
            new GetReconnectSnapshotRequest(battleId, afterViewerSequence),
            sessionToken);
        var lastSequence = snapshot.Events.Count == 0
            ? afterViewerSequence
            : snapshot.Events.LastViewerSequence;

        _platform.Connect(sessionToken, ConnectionId.ToString(), battleId: battleId);
        _pushService.Register(ConnectionId, battleId, authenticated.PlayerId, Client, lastSequence);
        Client.OnReconnectSnapshot(snapshot);
        return ValueTask.FromResult(snapshot);
    }

    public ValueTask LeaveBattleAsync()
    {
        _pushService.Unregister(ConnectionId);
        if (_sessionToken is { } sessionToken)
        {
            _platform.Disconnect(sessionToken, ConnectionId.ToString());
        }

        _battleId = null;
        _playerId = null;
        _sessionToken = null;
        return CompletedTask;
    }

    public ValueTask<SubmitCommandResponse> SubmitCommandAsync(CommandSubmitDto command)
    {
        EnsureJoined(command.BattleId);
        var playerId = _playerId!.Value;
        var response = _sessionToken is { } sessionToken
            ? _platform.SubmitCommand(command, sessionToken)
            : _application.SubmitCommand(command, new AuthenticatedPlayer(playerId));

        if (response.Events.Count > 0)
        {
            _pushService.UpdateLastViewerSequence(
                ConnectionId,
                response.Events.LastViewerSequence);
        }

        Client.OnCommandResponse(response);
        if (response.Status == SubmitCommandStatus.Accepted || response.Status == SubmitCommandStatus.BattleCompleted)
        {
            _pushService.PublishBattleUpdates(command.BattleId);
        }

        return ValueTask.FromResult(response);
    }

    protected override ValueTask OnDisconnected()
    {
        _pushService.Unregister(ConnectionId);
        if (_sessionToken is { } sessionToken)
        {
            _platform.Disconnect(sessionToken, ConnectionId.ToString());
        }

        return CompletedTask;
    }

    private void EnsureJoined(string battleId)
    {
        if (_battleId is null || _playerId is null)
        {
            throw new InvalidOperationException("BattleHub client is not joined to a battle.");
        }

        if (!string.Equals(_battleId, battleId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Command battle id does not match the joined battle.");
        }
    }
}
