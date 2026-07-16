using System.Buffers;
using CommandBattle.Online;
using CommandBattle.Transport.MagicOnion;
using Cysharp.Runtime.Multicast;

namespace CommandBattle.Server.MagicOnion;

public sealed class BattleHubPushService
{
    private readonly IMulticastGroupProvider _groupProvider;
    private readonly OnlineBattleApplication _application;
    private readonly object _syncRoot = new();
    private readonly Dictionary<Guid, BattleHubMember> _members = new();

    public BattleHubPushService(
        IMulticastGroupProvider groupProvider,
        OnlineBattleApplication application)
    {
        _groupProvider = groupProvider;
        _application = application;
    }

    public void Register(
        Guid connectionId,
        string battleId,
        PlayerId playerId,
        IBattleHubReceiver receiver,
        long lastViewerSequence)
    {
        var groupName = GetGroupName(battleId, playerId);
        var group = GetGroup(groupName);
        group.Add(connectionId, receiver);
        lock (_syncRoot)
        {
            _members[connectionId] = new BattleHubMember(connectionId, battleId, playerId, groupName, lastViewerSequence);
        }
    }

    public void Unregister(Guid connectionId)
    {
        BattleHubMember? member;
        lock (_syncRoot)
        {
            if (!_members.Remove(connectionId, out member))
            {
                return;
            }
        }

        GetGroup(member.GroupName).Remove(connectionId);
    }

    public void UpdateLastViewerSequence(Guid connectionId, long lastViewerSequence)
    {
        lock (_syncRoot)
        {
            if (_members.TryGetValue(connectionId, out var member))
            {
                member.LastViewerSequence = Math.Max(member.LastViewerSequence, lastViewerSequence);
            }
        }
    }

    public void PublishBattleUpdates(string battleId)
    {
        BattleHubMember[] members;
        var memberCount = 0;
        lock (_syncRoot)
        {
            if (_members.Count == 0)
            {
                return;
            }

            members = ArrayPool<BattleHubMember>.Shared.Rent(_members.Count);
            foreach (var member in _members.Values)
            {
                if (string.Equals(member.BattleId, battleId, StringComparison.Ordinal))
                {
                    members[memberCount++] = member;
                }
            }
        }

        try
        {
            for (var i = 0; i < memberCount; i++)
            {
                var member = members[i];
                var update = _application.GetBattleUpdates(
                    new GetBattleUpdatesRequest(member.BattleId, member.LastViewerSequence),
                    new AuthenticatedPlayer(member.PlayerId));
                var lastSequence = update.Events.Count == 0
                    ? member.LastViewerSequence
                    : update.Events.LastViewerSequence;
                UpdateLastViewerSequence(member.ConnectionId, lastSequence);
                GetGroup(member.GroupName).Single(member.ConnectionId).OnBattleUpdate(update);
            }
        }
        finally
        {
            ArrayPool<BattleHubMember>.Shared.Return(members, clearArray: true);
        }
    }

    private IMulticastSyncGroup<Guid, IBattleHubReceiver> GetGroup(string groupName)
    {
        return _groupProvider.GetOrAddSynchronousGroup<Guid, IBattleHubReceiver>(groupName);
    }

    private static string GetGroupName(string battleId, PlayerId playerId)
    {
        return $"battle:{battleId}:player:{playerId.Value}";
    }

    private sealed class BattleHubMember
    {
        public BattleHubMember(Guid connectionId, string battleId, PlayerId playerId, string groupName, long lastViewerSequence)
        {
            ConnectionId = connectionId;
            BattleId = battleId;
            PlayerId = playerId;
            GroupName = groupName;
            LastViewerSequence = lastViewerSequence;
        }

        public Guid ConnectionId { get; }
        public string BattleId { get; }
        public PlayerId PlayerId { get; }
        public string GroupName { get; }
        public long LastViewerSequence { get; set; }
    }
}
