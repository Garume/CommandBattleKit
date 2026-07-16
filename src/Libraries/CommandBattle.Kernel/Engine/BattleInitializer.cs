using System.Globalization;

namespace CommandBattle.Kernel;

internal sealed class BattleInitializer
{
    private readonly IBattleRules _rules;
    private readonly BattleEffectResolver _resolver;

    public BattleInitializer(IBattleRules rules, BattleEffectResolver resolver)
    {
        _rules = rules;
        _resolver = resolver;
    }

    public BattleState Initialize(BattleSetup setup)
    {
        ValidateSetupIdentity(setup);

        if (setup.Actors.Count == 0)
        {
            throw new ArgumentException("Battle setup must contain at least one actor.", nameof(setup));
        }

        var bufferProfile = CreateBufferProfile(setup);
        var actors = new ActorState[setup.Actors.Count];
        var activeActorCount = 0;
        for (var i = 0; i < setup.Actors.Count; i++)
        {
            var actor = new ActorState(setup.Actors[i], bufferProfile.StatusCapacity);
            actors[i] = actor;
            if (actor.IsActive)
            {
                activeActorCount++;
            }
        }

        var turnOrder = new TurnOrderState(activeActorCount);
        for (var i = 0; i < actors.Length; i++)
        {
            if (actors[i].IsActive)
            {
                turnOrder.Add(actors[i].ActorId);
            }
        }

        SortInitialTurnOrder(actors, turnOrder);

        var state = new BattleState(setup.BattleId, actors, turnOrder, setup.InitialTeamResources, setup.InitialRuleTeamResources, bufferProfile);
        _resolver.EnsureCurrentActorIsAlive(state);
        _resolver.UpdateOutcome(state);
        return state;
    }

    private static void ValidateSetupIdentity(BattleSetup setup)
    {
        if (string.IsNullOrWhiteSpace(setup.BattleId))
        {
            throw new ArgumentException("Battle setup must define a non-empty battle id.", nameof(setup));
        }

        for (var i = 0; i < setup.Actors.Count; i++)
        {
            var actorId = setup.Actors[i].ActorId.Value;
            if (string.IsNullOrWhiteSpace(actorId))
            {
                throw new ArgumentException("Actor setup must define a non-empty actor id.", nameof(setup));
            }

            for (var previous = 0; previous < i; previous++)
            {
                if (setup.Actors[previous].ActorId == setup.Actors[i].ActorId)
                {
                    throw new ArgumentException($"Battle setup defines duplicate actor id '{actorId}'.", nameof(setup));
                }
            }
        }
    }

    private BattleStateBufferProfile CreateBufferProfile(BattleSetup setup)
    {
        var actorCount = setup.Actors.Count;
        var activeActorCount = 0;
        var activeHeroes = 0;
        var activeEnemies = 0;
        var reserveHeroes = 0;
        var reserveEnemies = 0;
        var maxSkillCount = 0;
        var uniqueAppliedStatuses = 0;

        for (var actorIndex = 0; actorIndex < setup.Actors.Count; actorIndex++)
        {
            var actor = setup.Actors[actorIndex];
            if (actor.IsActive)
            {
                activeActorCount++;
                if (actor.Side == TeamSide.Heroes)
                {
                    activeHeroes++;
                }
                else
                {
                    activeEnemies++;
                }
            }
            else if (actor.Side == TeamSide.Heroes)
            {
                reserveHeroes++;
            }
            else
            {
                reserveEnemies++;
            }

            maxSkillCount = Math.Max(maxSkillCount, actor.Skills.Count);
            for (var skillIndex = 0; skillIndex < actor.Skills.Count; skillIndex++)
            {
                var status = actor.Skills[skillIndex].AppliedStatus;
                if (status is not null && !HasAppliedStatusBefore(setup, actorIndex, skillIndex, status.StatusId))
                {
                    uniqueAppliedStatuses++;
                }
            }
        }

        var maxActiveTargets = Math.Max(activeHeroes, activeEnemies);
        var maxReserveOptions = Math.Max(reserveHeroes, reserveEnemies);
        var statusCapacity = uniqueAppliedStatuses;
        var commandHistoryMinimumCapacity = uniqueAppliedStatuses > 0 ? 8 : maxReserveOptions > 0 ? 7 : activeActorCount <= 2 ? activeActorCount + 1 : 4;
        var commandHistoryExpectedCapacity = maxReserveOptions == 0 && uniqueAppliedStatuses == 0 && activeActorCount <= 2
            ? activeActorCount + 1
            : activeActorCount * 2 + (uniqueAppliedStatuses > 0 ? 2 : 1);
        var commandHistoryCapacity = Math.Max(commandHistoryMinimumCapacity, commandHistoryExpectedCapacity);
        var eventLogHeadroom = uniqueAppliedStatuses > 0 ? activeActorCount * 2 : 0;
        var eventLogMinimumCapacity = maxReserveOptions > 0 ? 28 : uniqueAppliedStatuses > 0 ? 24 : 21;
        var eventLogPerActiveActor = uniqueAppliedStatuses > 0 ? 9 : 8;
        var eventLogActiveCapacity = activeActorCount * eventLogPerActiveActor + eventLogHeadroom;
        if (uniqueAppliedStatuses == 0 && maxReserveOptions == 0 && eventLogActiveCapacity > 0)
        {
            eventLogActiveCapacity--;
        }

        var eventLogCapacity = Math.Max(eventLogMinimumCapacity, eventLogActiveCapacity);
        var legalCommandHeadroom = 0;
        var inferredLegalCommandCapacity = maxActiveTargets * Math.Max(1, maxSkillCount + 1) + maxReserveOptions + legalCommandHeadroom;
        var hintedLegalCommandCapacity = _rules.GetLegalCommandCapacityHint(setup);
        var legalCommandCapacity = Math.Max(3, hintedLegalCommandCapacity > 0 ? hintedLegalCommandCapacity : inferredLegalCommandCapacity);
        return new BattleStateBufferProfile(
            statusCapacity,
            commandHistoryCapacity,
            eventLogCapacity,
            rejectedCommandCapacity: 1,
            legalCommandCapacity);
    }

    private static bool HasAppliedStatusBefore(BattleSetup setup, int actorIndex, int skillIndex, string statusId)
    {
        for (var previousActorIndex = 0; previousActorIndex <= actorIndex; previousActorIndex++)
        {
            var actor = setup.Actors[previousActorIndex];
            var lastSkillIndex = previousActorIndex == actorIndex ? skillIndex : actor.Skills.Count;
            for (var previousSkillIndex = 0; previousSkillIndex < lastSkillIndex; previousSkillIndex++)
            {
                if (actor.Skills[previousSkillIndex].AppliedStatus?.StatusId == statusId)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void SortInitialTurnOrder(IReadOnlyList<ActorState> actors, TurnOrderState turnOrder)
    {
        for (var i = 1; i < turnOrder.Count; i++)
        {
            var current = turnOrder[i];
            var j = i - 1;
            while (j >= 0 && CompareInitialTurnOrder(actors, current, turnOrder[j]) < 0)
            {
                turnOrder[j + 1] = turnOrder[j];
                j--;
            }

            turnOrder[j + 1] = current;
        }
    }

    private static int CompareInitialTurnOrder(IReadOnlyList<ActorState> actors, ActorId left, ActorId right)
    {
        var leftActor = FindActorForInitialTurnOrder(actors, left);
        var rightActor = FindActorForInitialTurnOrder(actors, right);
        var speed = rightActor.Speed.CompareTo(leftActor.Speed);
        return speed != 0 ? speed : StringComparer.Ordinal.Compare(left.Value, right.Value);
    }

    private static ActorState FindActorForInitialTurnOrder(IReadOnlyList<ActorState> actors, ActorId actorId)
    {
        for (var i = 0; i < actors.Count; i++)
        {
            if (actors[i].ActorId == actorId)
            {
                return actors[i];
            }
        }

        throw new InvalidOperationException($"Actor '{actorId.Value}' was not found while building the initial turn order.");
    }
}
