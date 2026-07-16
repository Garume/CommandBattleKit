using System.Globalization;

namespace CommandBattle.Kernel;

internal sealed class BattleEventSink
{
    public void AppendEvent(
        BattleState state,
        BattleEventType type,
        BattleEventMessageKind messageKind,
        ActorState? actor = null,
        ActorState? target = null,
        int? amount = null,
        SkillDefinition? skill = null,
        string? statusName = null,
        CommandType? commandType = null,
        TeamSide? side = null,
        int? row = null)
    {
        state.EventLog.Add(CreateEvent(state, type, messageKind, actor, target, amount, skill, statusName, commandType, side, row));
    }

    public void AppendCustomEvent(
        BattleState state,
        BattleEventType type,
        string message,
        ActorState? actor = null,
        ActorState? target = null,
        int? amount = null,
        TeamSide? side = null)
    {
        state.EventSequence++;
        state.EventLog.Add(new BattleEvent(
            state.EventSequence,
            type,
            message,
            actor?.ActorId,
            target?.ActorId,
            amount,
            ActorName: actor?.Name,
            TargetName: target?.Name,
            Side: side));
    }

    private BattleEvent CreateEvent(
        BattleState state,
        BattleEventType type,
        BattleEventMessageKind messageKind,
        ActorState? actor = null,
        ActorState? target = null,
        int? amount = null,
        SkillDefinition? skill = null,
        string? statusName = null,
        CommandType? commandType = null,
        TeamSide? side = null,
        int? row = null)
    {
        state.EventSequence++;
        return new BattleEvent(
            state.EventSequence,
            type,
            null,
            actor?.ActorId,
            target?.ActorId,
            amount,
            messageKind,
            actor?.Name,
            target?.Name,
            skill?.Name,
            statusName,
            commandType,
            side,
            row);
    }

    public BattleEvent CreateTransientEvent(
        BattleEventType type,
        string message,
        ActorId? actorId = null,
        ActorId? targetActorId = null,
        int? amount = null)
    {
        return new BattleEvent(0, type, message, actorId, targetActorId, amount);
    }
}
