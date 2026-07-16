using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public enum EffectNodeType
{
    SpendMp,
    Damage,
    Heal,
    Defend,
    Switch,
    Move,
    ToughnessDamage,
    EnergyChange,
    TeamResourceChange,
    FollowUpDamage,
    ApplyStatus,
    ActorResourceChange,
    TeamRuleResourceChange
}

public readonly record struct EffectNode(
    EffectNodeType Type,
    ActorId ActorId,
    ActorId SourceActorId,
    ActorId TargetActorId,
    ActorId SecondaryActorId,
    TeamSide Side,
    BattlePosition Position,
    ResourceId ResourceId,
    int Amount,
    StatusDefinition? Status)
{
    public static EffectNode SpendMp(ActorId actorId, int amount)
    {
        return new EffectNode(EffectNodeType.SpendMp, actorId, default, default, default, default, default, default, amount, null);
    }

    public static EffectNode Damage(ActorId sourceActorId, ActorId targetActorId, int amount)
    {
        return new EffectNode(EffectNodeType.Damage, default, sourceActorId, targetActorId, default, default, default, default, amount, null);
    }

    public static EffectNode Heal(ActorId sourceActorId, ActorId targetActorId, int amount)
    {
        return new EffectNode(EffectNodeType.Heal, default, sourceActorId, targetActorId, default, default, default, default, amount, null);
    }

    public static EffectNode Defend(ActorId actorId)
    {
        return new EffectNode(EffectNodeType.Defend, actorId, default, default, default, default, default, default, 0, null);
    }

    public static EffectNode Switch(ActorId outActorId, ActorId inActorId)
    {
        return new EffectNode(EffectNodeType.Switch, outActorId, default, default, inActorId, default, default, default, 0, null);
    }

    public static EffectNode Move(ActorId actorId, BattlePosition position)
    {
        return new EffectNode(EffectNodeType.Move, actorId, default, default, default, default, position, default, 0, null);
    }

    public static EffectNode ToughnessDamage(ActorId sourceActorId, ActorId targetActorId, int amount)
    {
        return new EffectNode(EffectNodeType.ToughnessDamage, default, sourceActorId, targetActorId, default, default, default, default, amount, null);
    }

    public static EffectNode EnergyChange(ActorId actorId, int amount)
    {
        return new EffectNode(EffectNodeType.EnergyChange, actorId, default, default, default, default, default, default, amount, null);
    }

    public static EffectNode TeamResourceChange(TeamSide side, int amount)
    {
        return new EffectNode(EffectNodeType.TeamResourceChange, default, default, default, default, side, default, default, amount, null);
    }

    public static EffectNode ActorResourceChange(ActorId actorId, ResourceId resourceId, int amount)
    {
        return new EffectNode(EffectNodeType.ActorResourceChange, actorId, default, default, default, default, default, resourceId, amount, null);
    }

    public static EffectNode TeamResourceChange(TeamSide side, ResourceId resourceId, int amount)
    {
        return new EffectNode(EffectNodeType.TeamRuleResourceChange, default, default, default, default, side, default, resourceId, amount, null);
    }

    public static EffectNode FollowUpDamage(ActorId sourceActorId, ActorId targetActorId, int amount)
    {
        return new EffectNode(EffectNodeType.FollowUpDamage, default, sourceActorId, targetActorId, default, default, default, default, amount, null);
    }

    public static EffectNode ApplyStatus(ActorId sourceActorId, ActorId targetActorId, StatusDefinition status)
    {
        return new EffectNode(EffectNodeType.ApplyStatus, default, sourceActorId, targetActorId, default, default, default, default, 0, status);
    }
}
