using CommandBattle.Kernel;

namespace CommandBattle.Rules.MonsterDuel;

public sealed class MonsterDuelRules : IBattleRules
{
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
        var opponent = OpponentOf(actor.Side);
        for (var i = 0; i < state.Actors.Count; i++)
        {
            var target = state.Actors[i];
            if (!IsTargetable(target, opponent))
            {
                continue;
            }

            commands.Add(new LegalCommand(
                CommandType.Attack,
                actor.ActorId,
                null,
                target.ActorId,
                null,
                "A simple monster attack.",
                0,
                LabelKind: LegalCommandLabelKind.Attack,
                ActorName: actor.Name,
                TargetName: target.Name,
                SkillName: "Tackle"));

            for (var skillIndex = 0; skillIndex < actor.Skills.Count; skillIndex++)
            {
                var skill = actor.Skills[skillIndex];
                if (actor.Mp < skill.MpCost)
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

        for (var i = 0; i < state.Actors.Count; i++)
        {
            var reserve = state.Actors[i];
            if (!CanSwitchTo(reserve, actor.Side))
            {
                continue;
            }

            commands.Add(new LegalCommand(
                CommandType.Switch,
                actor.ActorId,
                null,
                reserve.ActorId,
                null,
                "Swap the active monster. Switches resolve before attacks.",
                0,
                Priority: 6,
                LabelKind: LegalCommandLabelKind.Switch,
                ActorName: actor.Name,
                TargetName: reserve.Name));
        }

        return commands;
    }

    public CommandValidationResult ValidateCommand(BattleState state, CommandEnvelope command)
    {
        var legal = IsCommandLegal(state, command);

        return legal
            ? new CommandValidationResult(true, null)
            : new CommandValidationResult(false, "Monster command is not legal.");
    }

    public EffectPlan PlanEffects(BattleState state, CommandEnvelope command)
    {
        var actor = state.GetActor(command.ActorId);
        return command.Intent.Type switch
        {
            CommandType.Switch => EffectPlan.One(EffectNode.Switch(actor.ActorId, command.Intent.TargetActorId!.Value)),
            CommandType.Attack => PlanAttack(state, actor, command.Intent.TargetActorId!.Value),
            CommandType.Skill => PlanSkill(state, actor, command.Intent),
            _ => throw new InvalidOperationException($"Unsupported monster command {command.Intent.Type}.")
        };
    }

    public CommandEnvelope ChooseAiCommand(BattleState state, ActorId actorId, CommandId commandId)
    {
        var actor = state.GetActor(actorId);
        var legal = GetLegalCommands(state, actorId);

        LegalCommand? switchCommand = null;
        if (actor.Hp <= actor.MaxHp / 4)
        {
            for (var i = 0; i < legal.Count; i++)
            {
                if (legal[i].Type == CommandType.Switch)
                {
                    switchCommand = legal[i];
                    break;
                }
            }
        }

        var chosen = switchCommand ?? legal[0];
        for (var i = 0; i < legal.Count && switchCommand is null; i++)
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

    public int GetCommandPriority(BattleState state, CommandEnvelope command)
    {
        return command.Intent.Type == CommandType.Switch ? 6 : 0;
    }

    private static EffectPlan PlanAttack(BattleState state, ActorState actor, ActorId targetId)
    {
        var target = state.GetActor(targetId);
        var damage = Math.Max(1, actor.Attack - target.Defense / 2);
        return EffectPlan.One(EffectNode.Damage(actor.ActorId, target.ActorId, damage));
    }

    private static EffectPlan PlanSkill(BattleState state, ActorState actor, CommandIntent intent)
    {
        var skill = GetSkill(actor, intent.SkillId!.Value);
        var target = state.GetActor(intent.TargetActorId!.Value);
        return EffectPlan.Two(
            EffectNode.SpendMp(actor.ActorId, skill.MpCost),
            EffectNode.Damage(actor.ActorId, target.ActorId, Math.Max(1, actor.Attack + skill.Power - target.Defense / 3)));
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
                && IsTargetable(target, OpponentOf(actor.Side)),
            CommandType.Skill => IsSkillCommandLegal(state, actor, command.Intent),
            CommandType.Switch => command.Intent.SkillId is null
                && command.Intent.TargetActorId is { } targetId
                && state.TryGetActor(targetId, out var switchTarget)
                && CanSwitchTo(switchTarget, actor.Side),
            _ => false
        };
    }

    private static bool IsSkillCommandLegal(BattleState state, ActorState actor, CommandIntent intent)
    {
        return intent.SkillId is { } skillId
            && intent.TargetActorId is { } targetId
            && TryGetSkill(actor, skillId, out var skill)
            && actor.Mp >= skill.MpCost
            && state.TryGetActor(targetId, out var target)
            && IsTargetable(target, OpponentOf(actor.Side));
    }

    private static bool IsTargetable(ActorState actor, TeamSide side)
    {
        return actor.Side == side && actor.IsAlive && actor.IsActive;
    }

    private static bool CanSwitchTo(ActorState actor, TeamSide side)
    {
        return actor.Side == side && actor.IsAlive && !actor.IsActive && actor.Position.Zone == PositionZone.Reserve;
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
