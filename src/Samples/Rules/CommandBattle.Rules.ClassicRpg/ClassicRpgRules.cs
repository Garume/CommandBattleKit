using CommandBattle.Kernel;

namespace CommandBattle.Rules.ClassicRpg;

public sealed class ClassicRpgRules : IBattleRules
{
    public int GetLegalCommandCapacityHint(BattleSetup setup)
    {
        var activeHeroes = CountActive(setup, TeamSide.Heroes);
        var activeEnemies = CountActive(setup, TeamSide.Enemies);
        var maxCommands = 3;
        for (var i = 0; i < setup.Actors.Count; i++)
        {
            var actor = setup.Actors[i];
            var opponentTargets = actor.Side == TeamSide.Heroes ? activeEnemies : activeHeroes;
            var allyTargets = actor.Side == TeamSide.Heroes ? activeHeroes : activeEnemies;
            var commands = opponentTargets + 1;
            for (var skillIndex = 0; skillIndex < actor.Skills.Count; skillIndex++)
            {
                var skill = actor.Skills[skillIndex];
                var targetCount = skill.TargetSide switch
                {
                    TargetSide.Enemy => opponentTargets,
                    TargetSide.Ally => allyTargets,
                    TargetSide.Self => actor.IsActive ? 1 : 0,
                    _ => 0
                };
                commands += skill.HitsAllTargets ? targetCount > 0 ? 1 : 0 : targetCount;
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

        if (!actor.IsAlive || state.Phase == BattlePhase.Completed)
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
                "A basic physical attack.",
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

            if (skill.HitsAllTargets)
            {
                if (HasAnyTargetForSkill(state, actor, skill))
                {
                    commands.Add(new LegalCommand(
                        CommandType.Skill,
                        actor.ActorId,
                        skill.SkillId,
                        null,
                        null,
                        skill.Description,
                        skill.MpCost,
                        LabelKind: LegalCommandLabelKind.SkillAllTargets,
                        ActorName: actor.Name,
                        SkillName: skill.Name));
                }

                continue;
            }

            for (var i = 0; i < state.Actors.Count; i++)
            {
                var target = state.Actors[i];
                if (!IsTargetForSkill(target, actor, skill))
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

        commands.Add(new LegalCommand(
            CommandType.Defend,
            actor.ActorId,
            null,
            null,
            null,
            "Reduce incoming damage until this actor acts again.",
            0,
            LabelKind: LegalCommandLabelKind.Defend,
            ActorName: actor.Name));

        return commands;
    }

    public CommandValidationResult ValidateCommand(BattleState state, CommandEnvelope command)
    {
        var isLegal = IsCommandLegal(state, command);
        return isLegal
            ? new CommandValidationResult(true, null)
            : new CommandValidationResult(false, "That command is not currently legal.");
    }

    public EffectPlan PlanEffects(BattleState state, CommandEnvelope command)
    {
        var actor = state.GetActor(command.ActorId);

        return command.Intent.Type switch
        {
            CommandType.Attack => PlanAttack(state, actor, command.Intent),
            CommandType.Skill => PlanSkill(state, actor, command.Intent),
            CommandType.Defend => EffectPlan.One(EffectNode.Defend(actor.ActorId)),
            _ => throw new InvalidOperationException($"Unsupported command type {command.Intent.Type}.")
        };
    }

    public CommandEnvelope ChooseAiCommand(BattleState state, ActorId actorId, CommandId commandId)
    {
        var actor = state.GetActor(actorId);
        var legalCommands = GetLegalCommands(state, actorId);
        if (legalCommands.Count == 0)
        {
            throw new InvalidOperationException($"{actor.Name} has no legal command.");
        }

        LegalCommand? heal = null;
        var lowestHealTargetHp = int.MaxValue;
        for (var i = 0; i < legalCommands.Count; i++)
        {
            var command = legalCommands[i];
            if (command.Type != CommandType.Skill || command.SkillId is not { } skillId || command.TargetActorId is not { } targetId)
            {
                continue;
            }

            var skill = GetSkill(actor, skillId);
            if (skill.Kind != SkillKind.Heal)
            {
                continue;
            }

            var target = state.GetActor(targetId);
            if (target.Hp <= target.MaxHp / 2 && target.Hp < lowestHealTargetHp)
            {
                lowestHealTargetHp = target.Hp;
                heal = command;
            }
        }

        if (heal is { } healCommand)
        {
            return ToEnvelope(commandId, actorId, healCommand);
        }

        var bestDamage = int.MinValue;
        var bestCommand = legalCommands[0];
        for (var i = 0; i < legalCommands.Count; i++)
        {
            var command = legalCommands[i];
            if (command.Type is not (CommandType.Attack or CommandType.Skill))
            {
                continue;
            }

            var damage = EstimateDamage(state, actor, command);
            if (damage > bestDamage
                || damage == bestDamage
                && StringComparer.Ordinal.Compare(command.TargetActorId?.Value ?? string.Empty, bestCommand.TargetActorId?.Value ?? string.Empty) < 0)
            {
                bestDamage = damage;
                bestCommand = command;
            }
        }

        return ToEnvelope(commandId, actorId, bestCommand);
    }

    private EffectPlan PlanAttack(BattleState state, ActorState actor, CommandIntent intent)
    {
        var target = state.GetActor(intent.TargetActorId!.Value);
        var damage = Math.Max(1, actor.Attack - target.Defense / 2);
        return EffectPlan.One(EffectNode.Damage(actor.ActorId, target.ActorId, damage));
    }

    private EffectPlan PlanSkill(BattleState state, ActorState actor, CommandIntent intent)
    {
        var skill = GetSkill(actor, intent.SkillId!.Value);
        var effects = new EffectPlanBuilder(state);
        effects.Add(EffectNode.SpendMp(actor.ActorId, skill.MpCost));

        if (skill.HitsAllTargets)
        {
            for (var i = 0; i < state.Actors.Count; i++)
            {
                var target = state.Actors[i];
                if (IsTargetForSkill(target, actor, skill))
                {
                    AddSkillEffects(ref effects, actor, target, skill);
                }
            }
        }
        else
        {
            AddSkillEffects(ref effects, actor, state.GetActor(intent.TargetActorId!.Value), skill);
        }

        return effects.ToPlan();
    }

    private static void AddSkillEffects(
        ref EffectPlanBuilder effects,
        ActorState actor,
        ActorState target,
        SkillDefinition skill)
    {
        switch (skill.Kind)
        {
            case SkillKind.Damage:
            {
                var damage = Math.Max(1, actor.Attack + skill.Power - target.Defense / 3);
                effects.Add(EffectNode.Damage(actor.ActorId, target.ActorId, damage));
                break;
            }
            case SkillKind.Heal:
            {
                var heal = Math.Max(1, skill.Power + actor.Attack / 2);
                effects.Add(EffectNode.Heal(actor.ActorId, target.ActorId, heal));
                break;
            }
            default:
                throw new InvalidOperationException($"Unsupported skill kind {skill.Kind}.");
        }

        if (skill.AppliedStatus is not null && target.IsAlive)
        {
            effects.Add(EffectNode.ApplyStatus(actor.ActorId, target.ActorId, skill.AppliedStatus));
        }
    }

    private static CommandEnvelope ToEnvelope(CommandId commandId, ActorId actorId, LegalCommand command)
    {
        return new CommandEnvelope(
            commandId,
            actorId,
            new CommandIntent(command.Type, command.SkillId, command.TargetActorId));
    }

    private int EstimateDamage(BattleState state, ActorState actor, LegalCommand command)
    {
        if (command.Type == CommandType.Attack)
        {
            if (command.TargetActorId is null)
            {
                return 0;
            }

            var target = state.GetActor(command.TargetActorId.Value);
            return Math.Max(1, actor.Attack - target.Defense / 2);
        }

        if (command.Type == CommandType.Skill && command.SkillId is { } skillId)
        {
            var skill = GetSkill(actor, skillId);
            if (skill.Kind != SkillKind.Damage)
            {
                return 0;
            }

            if (command.TargetActorId is null && skill.HitsAllTargets)
            {
                var total = 0;
                for (var i = 0; i < state.Actors.Count; i++)
                {
                    var candidate = state.Actors[i];
                    if (IsTargetForSkill(candidate, actor, skill))
                    {
                        total += Math.Max(1, actor.Attack + skill.Power - candidate.Defense / 3);
                    }
                }

                return total;
            }

            if (command.TargetActorId is null)
            {
                return 0;
            }

            var target = state.GetActor(command.TargetActorId.Value);
            return Math.Max(1, actor.Attack + skill.Power - target.Defense / 3);
        }

        return 0;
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

        if (!actor.IsAlive)
        {
            return false;
        }

        return command.Intent.Type switch
        {
            CommandType.Attack => command.Intent.SkillId is null
                && command.Intent.TargetActorId is { } targetId
                && state.TryGetActor(targetId, out var target)
                && IsTargetable(target, OpponentOf(actor.Side)),
            CommandType.Defend => command.Intent.SkillId is null && command.Intent.TargetActorId is null,
            CommandType.Skill => IsSkillCommandLegal(state, actor, command.Intent),
            _ => false
        };
    }

    private static bool IsSkillCommandLegal(BattleState state, ActorState actor, CommandIntent intent)
    {
        if (intent.SkillId is not { } skillId || !TryGetSkill(actor, skillId, out var skill) || actor.Mp < skill.MpCost)
        {
            return false;
        }

        if (skill.HitsAllTargets)
        {
            return intent.TargetActorId is null && HasAnyTargetForSkill(state, actor, skill);
        }

        return intent.TargetActorId is { } targetId
            && state.TryGetActor(targetId, out var target)
            && IsTargetForSkill(target, actor, skill);
    }

    private static bool HasAnyTargetForSkill(BattleState state, ActorState actor, SkillDefinition skill)
    {
        for (var i = 0; i < state.Actors.Count; i++)
        {
            if (IsTargetForSkill(state.Actors[i], actor, skill))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTargetForSkill(ActorState target, ActorState actor, SkillDefinition skill)
    {
        return skill.TargetSide switch
        {
            TargetSide.Enemy => IsTargetable(target, OpponentOf(actor.Side)),
            TargetSide.Ally => IsTargetable(target, actor.Side),
            TargetSide.Self => target.ActorId == actor.ActorId && target.IsAlive && target.IsActive,
            _ => false
        };
    }

    private static bool IsTargetable(ActorState actor, TeamSide side)
    {
        return actor.Side == side && actor.IsAlive && actor.IsActive;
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

    private static TeamSide OpponentOf(TeamSide side)
    {
        return side == TeamSide.Heroes ? TeamSide.Enemies : TeamSide.Heroes;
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

}
