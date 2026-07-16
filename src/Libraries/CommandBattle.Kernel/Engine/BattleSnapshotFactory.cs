using System.Globalization;

namespace CommandBattle.Kernel;

internal sealed class BattleSnapshotFactory
{
    private readonly IBattleRules _rules;
    private readonly BattleStateHasher _hasher;

    public BattleSnapshotFactory(IBattleRules rules, BattleStateHasher hasher)
    {
        _rules = rules;
        _hasher = hasher;
    }

    public BattleSnapshot CreateSnapshot(BattleState state)
    {
        if (state.TryGetCachedSnapshot(_rules.RulesVersion, out var cached))
        {
            return cached;
        }

        var snapshot = new BattleSnapshot(
            BattleContractVersions.SnapshotSchemaVersion,
            BattleContractVersions.KernelVersion,
            _rules.RulesVersion,
            state.BattleId,
            state.Phase,
            state.TurnIndex,
            state.StateVersion,
            state.EventSequence,
            state.Winner,
            CreateActorSnapshotList(state),
            ActorIdSnapshotList.From(state.TurnOrder),
            state.TeamResources,
            _hasher.ComputeStateFingerprint(state),
            SnapshotList<TeamRuleResourceState>.From(state.RuleTeamResources));
        state.CacheSnapshot(_rules.RulesVersion, snapshot);
        return snapshot;
    }

    private static ActorSnapshotList CreateActorSnapshotList(BattleState state)
    {
        return state.Actors.Count switch
        {
            0 => default,
            1 => ActorSnapshotList.One(CreateActorSnapshot(state.Actors[0])),
            2 => ActorSnapshotList.Two(
                CreateActorSnapshot(state.Actors[0]),
                CreateActorSnapshot(state.Actors[1])),
            3 => ActorSnapshotList.Three(
                CreateActorSnapshot(state.Actors[0]),
                CreateActorSnapshot(state.Actors[1]),
                CreateActorSnapshot(state.Actors[2])),
            4 => ActorSnapshotList.Four(
                CreateActorSnapshot(state.Actors[0]),
                CreateActorSnapshot(state.Actors[1]),
                CreateActorSnapshot(state.Actors[2]),
                CreateActorSnapshot(state.Actors[3])),
            _ => CreateLargeActorSnapshotList(state)
        };
    }

    private static ActorSnapshotList CreateLargeActorSnapshotList(BattleState state)
    {
        var overflow = new ActorSnapshot[state.Actors.Count - 4];
        for (var i = 4; i < state.Actors.Count; i++)
        {
            overflow[i - 4] = CreateActorSnapshot(state.Actors[i]);
        }

        return ActorSnapshotList.Large(
            state.Actors.Count,
            CreateActorSnapshot(state.Actors[0]),
            CreateActorSnapshot(state.Actors[1]),
            CreateActorSnapshot(state.Actors[2]),
            CreateActorSnapshot(state.Actors[3]),
            overflow);
    }

    private static ActorSnapshot CreateActorSnapshot(ActorState actor)
    {
        return new ActorSnapshot(
            actor.ActorId,
            actor.Hp,
            actor.Mp,
            actor.IsDefending,
            actor.IsActive,
            actor.Position,
            actor.Toughness,
            actor.Energy,
            CreateStatusSnapshotList(actor),
            CreateResourceSnapshotList(actor));
    }

    public BattleSnapshotView CreateSnapshotView(BattleState state)
    {
        var actorSnapshots = state.ReuseActorSnapshotBuffer();
        for (var i = 0; i < state.Actors.Count; i++)
        {
            var actor = state.Actors[i];
            actorSnapshots.Add(new ActorSnapshot(
                actor.ActorId,
                actor.Hp,
                actor.Mp,
                actor.IsDefending,
                actor.IsActive,
                actor.Position,
                actor.Toughness,
                actor.Energy,
                CreateStatusSnapshotList(actor),
                CreateResourceSnapshotList(actor)));
        }

        return new BattleSnapshotView(
            BattleContractVersions.SnapshotSchemaVersion,
            BattleContractVersions.KernelVersion,
            _rules.RulesVersion,
            state.BattleId,
            state.Phase,
            state.TurnIndex,
            state.StateVersion,
            state.EventSequence,
            state.Winner,
            actorSnapshots,
            state.TurnOrder,
            state.TeamResources,
            _hasher.ComputeStateFingerprint(state),
            state.RuleTeamResources);
    }

    private static SnapshotList<StatusView> CreateStatusSnapshotList(ActorState actor)
    {
        if (actor.Statuses.Count == 0)
        {
            return default;
        }

        var builder = default(SnapshotList<StatusView>.Builder);
        for (var i = 0; i < actor.Statuses.Count; i++)
        {
            var status = actor.Statuses[i];
            builder.Add(new StatusView(status.StatusId, status.Name, status.Kind, status.Potency, status.RemainingTurns));
        }

        return builder.ToSnapshotList();
    }

    private static SnapshotList<ResourceState> CreateResourceSnapshotList(ActorState actor)
    {
        if (actor.Resources.Count == 0)
        {
            return default;
        }

        var builder = default(SnapshotList<ResourceState>.Builder);
        for (var i = 0; i < actor.Resources.Count; i++)
        {
            builder.Add(actor.Resources[i]);
        }

        return builder.ToSnapshotList();
    }
}
