using CommandBattle.Kernel;

namespace CommandBattle.Rules.RowBattle;

public sealed class RowBattleRules : IBattleRules
{
    public int GetLegalCommandCapacityHint(BattleSetup setup)
    {
        var maxCommands = 3;
        for (var i = 0; i < setup.Actors.Count; i++)
        {
            var actor = setup.Actors[i];
            if (!actor.IsActive)
            {
                continue;
            }

            var normalTargets = CountNormalTargets(setup, actor.Side);
            var allOpponentTargets = CountActive(setup, OpponentOf(actor.Side));
            var commands = normalTargets + 1;
            for (var skillIndex = 0; skillIndex < actor.Skills.Count; skillIndex++)
            {
                commands += actor.Skills[skillIndex].HitsAllTargets ? allOpponentTargets : normalTargets;
            }

            maxCommands = Math.Max(maxCommands, commands);
        }

        return maxCommands;
    }

    public IReadOnlyList<LegalCommand> GetLegalCommands(BattleState state, ActorId actorId)
    {
        if (!state.TryGetActor(actorId, out var actor))
        {
            return Array.Empty<LegalCommand>();
        }

        if (!actor.IsAlive || !actor.IsActive || state.Phase == BattlePhase.Completed)
        {
            return Array.Empty<LegalCommand>();
        }

        var commands = state.ReuseLegalCommandBuffer();
        for (var i = 0; i < state.Actors.Count; i++)
        {
            var target = state.Actors[i];
            if (!IsNormalTarget(state, actor, target))
            {
                continue;
            }

            commands.Add(new LegalCommand(
                CommandType.Attack,
                actor.ActorId,
                null,
                target.ActorId,
                null,
                "Can only hit the front row while it stands.",
                0,
                LabelKind: LegalCommandLabelKind.Attack,
                ActorName: actor.Name,
                TargetName: target.Name));
        }

        for (var skillIndex = 0; skillIndex < actor.Skills.Count; skillIndex++)
        {
            var skill = actor.Skills[skillIndex];
            if (actor.Mp < skill.MpCost)
            {
                continue;
            }

            for (var i = 0; i < state.Actors.Count; i++)
            {
                var target = state.Actors[i];
                var isTarget = skill.HitsAllTargets
                    ? target.Side == OpponentOf(actor.Side) && target.IsAlive && target.IsActive
                    : IsNormalTarget(state, actor, target);
                if (!isTarget)
                {
                    continue;
                }

                commands.Add(new LegalCommand(
                    CommandType.Skill,
                    actor.ActorId,
                    skill.SkillId,
                    target.ActorId,
                    null,
                    skill.Description,
                    skill.MpCost,
                    LabelKind: LegalCommandLabelKind.Skill,
                    ActorName: actor.Name,
                    TargetName: target.Name,
                    SkillName: skill.Name));
            }
        }

        var newRow = actor.Position.Row == 0 ? 1 : 0;
        commands.Add(new LegalCommand(
            CommandType.Move,
            actor.ActorId,
            null,
            null,
            null,
            "Change row position.",
            0,
            LabelKind: LegalCommandLabelKind.MoveToRow,
            ActorName: actor.Name,
            Row: newRow));

        return commands;
    }

    public CommandValidationResult ValidateCommand(BattleState state, CommandEnvelope command)
    {
        var legal = IsCommandLegal(state, command);

        return legal
            ? new CommandValidationResult(true, null)
            : new CommandValidationResult(false, "Row battle command is not legal.");
    }

    public EffectPlan PlanEffects(BattleState state, CommandEnvelope command)
    {
        var actor = state.GetActor(command.ActorId);
        return command.Intent.Type switch
        {
            CommandType.Attack => PlanDamage(state, actor, command.Intent.TargetActorId!.Value, bonus: 0),
            CommandType.Skill => PlanSkill(state, actor, command.Intent),
            CommandType.Move => EffectPlan.One(EffectNode.Move(actor.ActorId, actor.Position with { Row = actor.Position.Row == 0 ? 1 : 0 })),
            _ => throw new InvalidOperationException($"Unsupported row command {command.Intent.Type}.")
        };
    }

    public CommandEnvelope ChooseAiCommand(BattleState state, ActorId actorId, CommandId commandId)
    {
        var legal = GetLegalCommands(state, actorId);
        var chosen = legal[0];
        for (var i = 0; i < legal.Count; i++)
        {
            var command = legal[i];
            if (command.Type is not (CommandType.Skill or CommandType.Attack))
            {
                continue;
            }

            var chosenRank = chosen.Type == CommandType.Skill ? 1 : 0;
            var commandRank = command.Type == CommandType.Skill ? 1 : 0;
            if (commandRank > chosenRank
                || commandRank == chosenRank
                && StringComparer.Ordinal.Compare(command.TargetActorId?.Value ?? string.Empty, chosen.TargetActorId?.Value ?? string.Empty) < 0)
            {
                chosen = command;
            }
        }

        return new CommandEnvelope(commandId, actorId, new CommandIntent(chosen.Type, chosen.SkillId, chosen.TargetActorId));
    }

    private static EffectPlan PlanDamage(BattleState state, ActorState actor, ActorId targetId, int bonus)
    {
        var target = state.GetActor(targetId);
        var damage = Math.Max(1, actor.Attack + bonus - target.Defense / 2);
        return EffectPlan.One(EffectNode.Damage(actor.ActorId, target.ActorId, damage));
    }

    private static EffectPlan PlanSkill(BattleState state, ActorState actor, CommandIntent intent)
    {
        var skill = GetSkill(actor, intent.SkillId!.Value);
        var target = state.GetActor(intent.TargetActorId!.Value);
        return EffectPlan.Two(
            EffectNode.SpendMp(actor.ActorId, skill.MpCost),
            EffectNode.Damage(actor.ActorId, target.ActorId, Math.Max(1, actor.Attack + skill.Power - target.Defense / 2)));
    }

    private static TeamSide OpponentOf(TeamSide side)
    {
        return side == TeamSide.Heroes ? TeamSide.Enemies : TeamSide.Heroes;
    }

    private static bool IsCommandLegal(BattleState state, CommandEnvelope command)
    {
        if (state.Phase == BattlePhase.Completed)
        {
            return false;
        }

        if (!state.TryGetActor(command.ActorId, out var actor))
        {
            return false;
        }

        if (!actor.IsAlive || !actor.IsActive)
        {
            return false;
        }

        return command.Intent.Type switch
        {
            CommandType.Attack => command.Intent.SkillId is null
                && command.Intent.TargetActorId is { } targetId
                && state.TryGetActor(targetId, out var target)
                && IsNormalTarget(state, actor, target),
            CommandType.Skill => IsSkillCommandLegal(state, actor, command.Intent),
            CommandType.Move => command.Intent.SkillId is null && command.Intent.TargetActorId is null,
            _ => false
        };
    }

    private static bool IsSkillCommandLegal(BattleState state, ActorState actor, CommandIntent intent)
    {
        if (intent.SkillId is not { } skillId
            || intent.TargetActorId is not { } targetId
            || !TryGetSkill(actor, skillId, out var skill)
            || actor.Mp < skill.MpCost)
        {
            return false;
        }

        if (!state.TryGetActor(targetId, out var target))
        {
            return false;
        }

        return skill.HitsAllTargets
            ? target.Side == OpponentOf(actor.Side) && target.IsAlive && target.IsActive
            : IsNormalTarget(state, actor, target);
    }

    private static bool IsNormalTarget(BattleState state, ActorState actor, ActorState target)
    {
        var opponent = OpponentOf(actor.Side);
        if (target.Side != opponent || !target.IsAlive || !target.IsActive)
        {
            return false;
        }

        if (target.Position.Row == 0)
        {
            return true;
        }

        for (var i = 0; i < state.Actors.Count; i++)
        {
            var candidate = state.Actors[i];
            if (candidate.Side == opponent && candidate.IsAlive && candidate.IsActive && candidate.Position.Row == 0)
            {
                return false;
            }
        }

        return target.Position.Row > 0;
    }

    private static int CountNormalTargets(BattleSetup setup, TeamSide actingSide)
    {
        var opponent = OpponentOf(actingSide);
        var frontCount = 0;
        var backCount = 0;
        for (var i = 0; i < setup.Actors.Count; i++)
        {
            var actor = setup.Actors[i];
            if (actor.Side != opponent || !actor.IsActive)
            {
                continue;
            }

            var row = actor.Position?.Row ?? 0;
            if (row == 0)
            {
                frontCount++;
            }
            else if (row > 0)
            {
                backCount++;
            }
        }

        return frontCount > 0 ? frontCount : backCount;
    }

    private static int CountActive(BattleSetup setup, TeamSide side)
    {
        var count = 0;
        for (var i = 0; i < setup.Actors.Count; i++)
        {
            var actor = setup.Actors[i];
            if (actor.Side == side && actor.IsActive)
            {
                count++;
            }
        }

        return count;
    }

    private static SkillDefinition GetSkill(ActorState actor, SkillId skillId)
    {
        if (TryGetSkill(actor, skillId, out var skill))
        {
            return skill;
        }

        throw new InvalidOperationException($"Skill '{skillId.Value}' was not found.");
    }

    private static bool TryGetSkill(ActorState actor, SkillId skillId, out SkillDefinition skill)
    {
        for (var i = 0; i < actor.Skills.Count; i++)
        {
            var candidate = actor.Skills[i];
            if (candidate.SkillId == skillId)
            {
                skill = candidate;
                return true;
            }
        }

        skill = null!;
        return false;
    }
}
