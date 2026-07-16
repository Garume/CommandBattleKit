using System.Globalization;

namespace CommandBattle.Kernel;

internal sealed class BattleEffectResolver
{
    private readonly IBattleRules _rules;
    private readonly BattleEventSink _events;

    public BattleEffectResolver(IBattleRules rules, BattleEventSink events)
    {
        _rules = rules;
        _events = events;
    }

    public void ApplyEffect(BattleState state, EffectNode effect)
    {
        switch (effect.Type)
        {
            case EffectNodeType.SpendMp:
                {
                    var actor = state.GetActor(effect.ActorId);
                    actor.Mp = Math.Max(0, actor.Mp - effect.Amount);
                    _events.AppendEvent(state, BattleEventType.SpendMp, BattleEventMessageKind.MpSpent, actor, amount: effect.Amount);
                    break;
                }
            case EffectNodeType.Damage:
                {
                    var source = state.GetActor(effect.SourceActorId);
                    var target = state.GetActor(effect.TargetActorId);
                    var finalDamage = target.IsDefending ? Math.Max(1, effect.Amount / 2) : effect.Amount;
                    target.Hp = Math.Max(0, target.Hp - finalDamage);
                    _events.AppendEvent(state, BattleEventType.Damage, BattleEventMessageKind.DamageDealt, source, target, finalDamage);
                    if (!target.IsAlive)
                    {
                        target.IsDefending = false;
                        target.Statuses.Clear();
                        _events.AppendEvent(state, BattleEventType.Defeated, BattleEventMessageKind.Defeated, target);
                        TryPromoteReserve(state, target);
                        TryPromoteBackRow(state, target.Side);
                    }
                    break;
                }
            case EffectNodeType.Heal:
                {
                    var source = state.GetActor(effect.SourceActorId);
                    var target = state.GetActor(effect.TargetActorId);
                    var before = target.Hp;
                    target.Hp = Math.Min(target.MaxHp, target.Hp + effect.Amount);
                    var recovered = target.Hp - before;
                    _events.AppendEvent(state, BattleEventType.Heal, BattleEventMessageKind.Healed, source, target, recovered);
                    break;
                }
            case EffectNodeType.Defend:
                {
                    var actor = state.GetActor(effect.ActorId);
                    actor.IsDefending = true;
                    _events.AppendEvent(state, BattleEventType.Defend, BattleEventMessageKind.Defended, actor);
                    break;
                }
            case EffectNodeType.Switch:
                {
                    var outActor = state.GetActor(effect.ActorId);
                    var inActor = state.GetActor(effect.SecondaryActorId);
                    outActor.IsActive = false;
                    outActor.Position = outActor.Position with { Zone = PositionZone.Reserve };
                    inActor.IsActive = true;
                    inActor.Position = inActor.Position with { Zone = PositionZone.Active, Row = outActor.Position.Row, Slot = outActor.Position.Slot };
                    ReplaceTurnActor(state, outActor.ActorId, inActor.ActorId);
                    _events.AppendEvent(state, BattleEventType.TurnStarted, BattleEventMessageKind.Switched, outActor, inActor);
                    break;
                }
            case EffectNodeType.Move:
                {
                    var actor = state.GetActor(effect.ActorId);
                    actor.Position = effect.Position;
                    _events.AppendEvent(state, BattleEventType.TurnStarted, BattleEventMessageKind.Moved, actor, row: effect.Position.Row);
                    break;
                }
            case EffectNodeType.ToughnessDamage:
                {
                    var source = state.GetActor(effect.SourceActorId);
                    var target = state.GetActor(effect.TargetActorId);
                    if (target.MaxToughness > 0)
                    {
                        target.Toughness = Math.Max(0, target.Toughness - effect.Amount);
                        _events.AppendEvent(state, BattleEventType.Damage, BattleEventMessageKind.ToughnessDamaged, source, target, effect.Amount);
                        if (target.Toughness == 0)
                        {
                            _events.AppendEvent(state, BattleEventType.Defeated, BattleEventMessageKind.Broken, target);
                        }
                    }
                    break;
                }
            case EffectNodeType.EnergyChange:
                {
                    var actor = state.GetActor(effect.ActorId);
                    actor.Energy = actor.MaxEnergy == 0
                        ? actor.Energy + effect.Amount
                        : Math.Clamp(actor.Energy + effect.Amount, 0, actor.MaxEnergy);
                    _events.AppendEvent(state, BattleEventType.SpendMp, BattleEventMessageKind.EnergyChanged, actor, amount: effect.Amount);
                    break;
                }
            case EffectNodeType.TeamResourceChange:
                {
                    state.TryGetTeamResource(effect.Side, out var current);
                    state.SetTeamResource(effect.Side, current + effect.Amount);
                    _events.AppendEvent(state, BattleEventType.SpendMp, BattleEventMessageKind.TeamResourceChanged, amount: effect.Amount, side: effect.Side);
                    break;
                }
            case EffectNodeType.ActorResourceChange:
                {
                    var actor = state.GetActor(effect.ActorId);
                    var before = actor.GetResourceCurrent(effect.ResourceId);
                    actor.ChangeResource(effect.ResourceId, effect.Amount);
                    var after = actor.GetResourceCurrent(effect.ResourceId);
                    _events.AppendCustomEvent(
                        state,
                        BattleEventType.SpendMp,
                        $"{actor.Name}'s {effect.ResourceId.Value} changed by {after - before}.",
                        actor,
                        amount: after - before);
                    break;
                }
            case EffectNodeType.TeamRuleResourceChange:
                {
                    var before = state.GetTeamResourceCurrent(effect.Side, effect.ResourceId);
                    state.ChangeTeamResource(effect.Side, effect.ResourceId, effect.Amount);
                    var after = state.GetTeamResourceCurrent(effect.Side, effect.ResourceId);
                    _events.AppendCustomEvent(
                        state,
                        BattleEventType.SpendMp,
                        $"{effect.Side} {effect.ResourceId.Value} changed by {after - before}.",
                        amount: after - before,
                        side: effect.Side);
                    break;
                }
            case EffectNodeType.FollowUpDamage:
                {
                    var source = state.GetActor(effect.SourceActorId);
                    var target = state.GetActor(effect.TargetActorId);
                    target.Hp = Math.Max(0, target.Hp - effect.Amount);
                    _events.AppendEvent(state, BattleEventType.Damage, BattleEventMessageKind.FollowUpDamaged, source, target, effect.Amount);
                    if (!target.IsAlive)
                    {
                        target.Statuses.Clear();
                        _events.AppendEvent(state, BattleEventType.Defeated, BattleEventMessageKind.Defeated, target);
                        TryPromoteReserve(state, target);
                        TryPromoteBackRow(state, target.Side);
                    }
                    break;
                }
            case EffectNodeType.ApplyStatus:
                {
                    var source = state.GetActor(effect.SourceActorId);
                    var target = state.GetActor(effect.TargetActorId);
                    var status = effect.Status ?? throw new InvalidOperationException("ApplyStatus effect requires a status definition.");
                    var existingIndex = -1;
                    for (var i = 0; i < target.Statuses.Count; i++)
                    {
                        var current = target.Statuses[i];
                        if (current.StatusId == status.StatusId)
                        {
                            existingIndex = i;
                            break;
                        }
                    }
                    if (existingIndex >= 0)
                    {
                        var existing = target.Statuses[existingIndex];
                        existing.RemainingTurns = Math.Max(existing.RemainingTurns, status.DurationTurns);
                        target.Statuses.Set(existingIndex, existing);
                        _events.AppendEvent(state, BattleEventType.StatusApplied, BattleEventMessageKind.StatusRefreshed, source, target, statusName: existing.Name);
                    }
                    else
                    {
                        target.Statuses.Add(new StatusState(status));
                        _events.AppendEvent(state, BattleEventType.StatusApplied, BattleEventMessageKind.StatusAfflicted, source, target, statusName: status.Name);
                    }
                    break;
                }
            default:
                throw new InvalidOperationException($"Unknown effect type {effect.Type}.");
        }
    }

    public void AdvanceTurn(BattleState state)
    {
        if (!EnsureCurrentActorIsAlive(state))
        {
            UpdateOutcome(state);
            return;
        }

        for (var i = 0; i < state.TurnOrder.Count; i++)
        {
            state.TurnIndex = (state.TurnIndex + 1) % state.TurnOrder.Count;
            var next = state.CurrentActor;
            if (next.IsAlive && next.IsActive)
            {
                TickStatusesForActor(state, next);
                UpdateOutcome(state);
                if (state.Phase == BattlePhase.Completed)
                {
                    return;
                }

                if (!next.IsAlive || !next.IsActive)
                {
                    continue;
                }

                ApplyTurnStartEffects(state, next);
                UpdateOutcome(state);
                if (state.Phase == BattlePhase.Completed)
                {
                    return;
                }

                if (!next.IsAlive || !next.IsActive)
                {
                    continue;
                }

                _events.AppendEvent(state, BattleEventType.TurnStarted, BattleEventMessageKind.TurnStarted, next);
                return;
            }
        }

        UpdateOutcome(state);
    }

    private void ApplyTurnStartEffects(BattleState state, ActorState actor)
    {
        var effects = _rules.OnTurnStart(state, actor.ActorId);
        for (var i = 0; i < effects.Count; i++)
        {
            ApplyEffect(state, effects[i]);
        }
    }

    public bool EnsureCurrentActorIsAlive(BattleState state)
    {
        if (state.Phase == BattlePhase.Completed)
        {
            return false;
        }

        for (var i = 0; i < state.TurnOrder.Count; i++)
        {
            if (state.CurrentActor.IsAlive && state.CurrentActor.IsActive)
            {
                return true;
            }

            state.TurnIndex = (state.TurnIndex + 1) % state.TurnOrder.Count;
        }

        return false;
    }

    private void TickStatusesForActor(BattleState state, ActorState actor)
    {
        for (var i = 0; i < actor.Statuses.Count; i++)
        {
            var status = actor.Statuses[i];
            switch (status.Kind)
            {
                case StatusKind.Poison:
                    {
                        var damage = Math.Max(1, status.Potency);
                        actor.Hp = Math.Max(0, actor.Hp - damage);
                        _events.AppendEvent(state, BattleEventType.StatusTick, BattleEventMessageKind.PoisonTicked, actor, amount: damage);
                        break;
                    }
                default:
                    throw new InvalidOperationException($"Unsupported status kind {status.Kind}.");
            }

            status.RemainingTurns--;
            if (!actor.IsAlive)
            {
                actor.IsDefending = false;
                actor.Statuses.Clear();
                _events.AppendEvent(state, BattleEventType.Defeated, BattleEventMessageKind.Defeated, actor);
                TryPromoteReserve(state, actor);
                TryPromoteBackRow(state, actor.Side);
                return;
            }

            if (status.RemainingTurns <= 0)
            {
                actor.Statuses.RemoveAt(i);
                i--;
                _events.AppendEvent(state, BattleEventType.StatusExpired, BattleEventMessageKind.StatusExpired, actor, statusName: status.Name);
                continue;
            }

            actor.Statuses.Set(i, status);
        }
    }

    public void UpdateOutcome(BattleState state)
    {
        var heroesAlive = state.HasAliveActors(TeamSide.Heroes);
        var enemiesAlive = state.HasAliveActors(TeamSide.Enemies);

        if (heroesAlive && enemiesAlive)
        {
            return;
        }

        state.Phase = BattlePhase.Completed;
        state.Winner = heroesAlive ? TeamSide.Heroes : enemiesAlive ? TeamSide.Enemies : null;
    }

    private static void ReplaceTurnActor(BattleState state, ActorId outActorId, ActorId inActorId)
    {
        for (var i = 0; i < state.TurnOrder.Count; i++)
        {
            if (state.TurnOrder[i] == outActorId)
            {
                state.SetTurnOrderAt(i, inActorId);
                return;
            }
        }

        for (var i = 0; i < state.TurnOrder.Count; i++)
        {
            if (state.TurnOrder[i] == inActorId)
            {
                return;
            }
        }

        state.AddTurnOrder(inActorId);
    }

    private void TryPromoteReserve(BattleState state, ActorState defeatedActor)
    {
        if (!defeatedActor.IsActive)
        {
            return;
        }

        ActorState? replacement = null;
        for (var i = 0; i < state.Actors.Count; i++)
        {
            var candidate = state.Actors[i];
            if (candidate.Side != defeatedActor.Side || !candidate.IsAlive || candidate.IsActive || candidate.Position.Zone != PositionZone.Reserve)
            {
                continue;
            }

            if (replacement is null
                || candidate.Position.Slot < replacement.Position.Slot
                || candidate.Position.Slot == replacement.Position.Slot
                && StringComparer.Ordinal.Compare(candidate.ActorId.Value, replacement.ActorId.Value) < 0)
            {
                replacement = candidate;
            }
        }

        if (replacement is null)
        {
            return;
        }

        defeatedActor.IsActive = false;
        defeatedActor.Position = defeatedActor.Position with { Zone = PositionZone.Removed };
        replacement.IsActive = true;
        replacement.Position = new BattlePosition(PositionZone.Active, defeatedActor.Position.Row, defeatedActor.Position.Slot);
        ReplaceTurnActor(state, defeatedActor.ActorId, replacement.ActorId);
        _events.AppendEvent(state, BattleEventType.TurnStarted, BattleEventMessageKind.EnteredBattle, replacement);
    }

    private void TryPromoteBackRow(BattleState state, TeamSide side)
    {
        var maxRow = 0;
        for (var i = 0; i < state.Actors.Count; i++)
        {
            var actor = state.Actors[i];
            if (actor.Side != side || !actor.IsAlive || !actor.IsActive)
            {
                continue;
            }

            if (actor.Position.Row == 0)
            {
                return;
            }

            if (actor.Position.Row > 0)
            {
                maxRow = Math.Max(maxRow, actor.Position.Row);
            }
        }

        if (maxRow == 0)
        {
            return;
        }

        for (var row = 1; row <= maxRow; row++)
        {
            while (TryFindNextBackRowPromotion(state, side, row, out var actor))
            {
                actor.Position = actor.Position with { Row = Math.Max(0, actor.Position.Row - 1) };
                _events.AppendEvent(state, BattleEventType.TurnStarted, BattleEventMessageKind.AdvancedRow, actor, row: actor.Position.Row);
            }
        }
    }

    private static bool TryFindNextBackRowPromotion(BattleState state, TeamSide side, int row, out ActorState actor)
    {
        ActorState? best = null;
        for (var i = 0; i < state.Actors.Count; i++)
        {
            var candidate = state.Actors[i];
            if (candidate.Side != side || !candidate.IsAlive || !candidate.IsActive || candidate.Position.Row != row)
            {
                continue;
            }

            if (best is null
                || candidate.Position.Slot < best.Position.Slot
                || candidate.Position.Slot == best.Position.Slot
                && StringComparer.Ordinal.Compare(candidate.ActorId.Value, best.ActorId.Value) < 0)
            {
                best = candidate;
            }
        }

        actor = best!;
        return best is not null;
    }
}
