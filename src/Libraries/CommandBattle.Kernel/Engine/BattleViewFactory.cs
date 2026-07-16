using System.Globalization;

namespace CommandBattle.Kernel;

internal sealed class BattleViewFactory
{
    private readonly IBattleRules _rules;

    public BattleViewFactory(IBattleRules rules)
    {
        _rules = rules;
    }

    public PlayerView CreatePlayerView(BattleState state)
    {
        IReadOnlyList<LegalCommand> legalCommands = Array.Empty<LegalCommand>();
        ActorId? currentActorId = null;

        if (state.Phase == BattlePhase.AwaitingCommand)
        {
            currentActorId = state.CurrentActor.ActorId;
            legalCommands = _rules.GetLegalCommands(state, state.CurrentActor.ActorId);
        }

        var actorViews = state.ReuseActorViewBuffer();
        for (var i = 0; i < state.Actors.Count; i++)
        {
            var actor = state.Actors[i];
            actorViews.Add(new ActorView(
                actor.ActorId,
                actor.Name,
                actor.Side,
                actor.Hp,
                actor.MaxHp,
                actor.Mp,
                actor.MaxMp,
                actor.IsDefending,
                actor.IsAlive,
                actor.IsActive,
                actor.Position,
                actor.Toughness,
                actor.MaxToughness,
                actor.Energy,
                actor.MaxEnergy,
                CreateStatusViews(actor),
                actor.Resources.Count == 0 ? Array.Empty<ResourceState>() : actor.Resources));
        }

        return new PlayerView(
            state.Phase,
            state.Winner,
            currentActorId,
            actorViews,
            legalCommands,
            CreateTimelinePreview(state),
            state.TeamResources,
            state.RuleTeamResources);
    }

    private static IReadOnlyList<ActorId> CreateTimelinePreview(BattleState state)
    {
        if (state.TurnOrder.Count == 0)
        {
            return Array.Empty<ActorId>();
        }

        var preview = state.ReuseTimelinePreviewBuffer();
        var index = state.TurnIndex;
        for (var i = 0; i < state.TurnOrder.Count * 2 && preview.Count < 6; i++)
        {
            var actorId = state.TurnOrder[index];
            var actor = state.GetActor(actorId);
            if (actor.IsAlive && actor.IsActive)
            {
                preview.Add(actorId);
            }

            index = (index + 1) % state.TurnOrder.Count;
        }

        return preview;
    }

    private static IReadOnlyList<StatusView> CreateStatusViews(ActorState actor)
    {
        if (actor.Statuses.Count == 0)
        {
            return Array.Empty<StatusView>();
        }

        var views = actor.ReuseStatusViewBuffer();
        for (var i = 0; i < actor.Statuses.Count; i++)
        {
            var status = actor.Statuses[i];
            views.Add(new StatusView(status.StatusId, status.Name, status.Kind, status.Potency, status.RemainingTurns));
        }

        return views;
    }
}
