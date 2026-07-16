using System.Globalization;

namespace CommandBattle.Kernel;

internal sealed class BattleCommandExecutor
{
    private const string BattleCompletedReason = "Battle has already completed.";
    private const string NotCurrentActorReason = "It is not this actor's turn.";
    private const string CommandNotLegalReason = "Command is not legal.";

    private readonly IBattleRules _rules;
    private readonly BattleEffectResolver _resolver;
    private readonly BattleEventSink _events;

    public BattleCommandExecutor(IBattleRules rules, BattleEffectResolver resolver, BattleEventSink events)
    {
        _rules = rules;
        _resolver = resolver;
        _events = events;
    }

    public IReadOnlyList<LegalCommand> GetLegalCommands(BattleState state)
    {
        if (state.Phase == BattlePhase.Completed)
        {
            return Array.Empty<LegalCommand>();
        }

        return _rules.GetLegalCommands(state, state.CurrentActor.ActorId);
    }

    public CommandEnvelope ChooseAiCommand(BattleState state, CommandId commandId)
    {
        if (state.Phase == BattlePhase.Completed)
        {
            throw new InvalidOperationException("Battle has already completed.");
        }

        return _rules.ChooseAiCommand(state, state.CurrentActor.ActorId, commandId);
    }

    public ApplyCommandResult ApplyCommand(BattleState state, CommandEnvelope command)
    {
        if (state.Phase == BattlePhase.Completed)
        {
            return Reject(state, BattleCompletedReason);
        }

        if (command.ActorId != state.CurrentActor.ActorId)
        {
            return Reject(state, command, NotCurrentActorReason);
        }

        var validation = _rules.ValidateCommand(state, command);
        if (!validation.IsValid)
        {
            return Reject(state, command, validation.Reason ?? CommandNotLegalReason);
        }

        var result = ApplyAcceptedCommand(state, command, advanceTurn: true);
        return result;
    }

    public ApplyCommandResult ApplySimultaneousCommands(BattleState state, IReadOnlyList<CommandEnvelope> commands)
    {
        if (state.Phase == BattlePhase.Completed)
        {
            return Reject(state, BattleCompletedReason);
        }

        for (var i = 0; i < commands.Count; i++)
        {
            var command = commands[i];
            var validation = _rules.ValidateCommand(state, command);
            if (!validation.IsValid)
            {
                return Reject(state, command, validation.Reason ?? CommandNotLegalReason);
            }
        }

        if (commands.Count <= SmallCommandOrderBuffer.Capacity)
        {
            var ordered = default(SmallCommandOrderBuffer);
            for (var i = 0; i < commands.Count; i++)
            {
                ordered.Add(commands[i]);

                var insert = ordered.Count - 1;
                while (insert > 0 && CompareCommandOrder(state, ordered[insert], ordered[insert - 1]) < 0)
                {
                    (ordered[insert], ordered[insert - 1]) = (ordered[insert - 1], ordered[insert]);
                    insert--;
                }
            }

            return ApplyOrderedSimultaneousCommands(state, ordered);
        }

        var orderedLarge = state.ReuseCommandOrderBuffer(commands.Count);
        for (var i = 0; i < commands.Count; i++)
        {
            orderedLarge.Add(commands[i]);

            var insert = orderedLarge.Count - 1;
            while (insert > 0 && CompareCommandOrder(state, orderedLarge[insert], orderedLarge[insert - 1]) < 0)
            {
                (orderedLarge[insert], orderedLarge[insert - 1]) = (orderedLarge[insert - 1], orderedLarge[insert]);
                insert--;
            }
        }

        return ApplyOrderedSimultaneousCommands(state, orderedLarge);
    }

    private ApplyCommandResult ApplyOrderedSimultaneousCommands(BattleState state, SmallCommandOrderBuffer ordered)
    {
        var eventStart = state.EventLog.Count;
        for (var i = 0; i < ordered.Count; i++)
        {
            var command = ordered[i];
            if (state.Phase == BattlePhase.Completed)
            {
                break;
            }

            if (!state.GetActor(command.ActorId).IsAlive)
            {
                continue;
            }

            ApplyAcceptedCommand(state, command, advanceTurn: false);
        }

        if (state.Phase != BattlePhase.Completed)
        {
            _resolver.AdvanceTurn(state);
        }

        return new ApplyCommandResult(true, state, EventLogBatch.FromSource(state.EventLog, eventStart, state.EventLog.Count - eventStart), null);
    }

    private ApplyCommandResult ApplyOrderedSimultaneousCommands(BattleState state, IReadOnlyList<CommandEnvelope> ordered)
    {
        var eventStart = state.EventLog.Count;
        for (var i = 0; i < ordered.Count; i++)
        {
            var command = ordered[i];
            if (state.Phase == BattlePhase.Completed)
            {
                break;
            }

            if (!state.GetActor(command.ActorId).IsAlive)
            {
                continue;
            }

            ApplyAcceptedCommand(state, command, advanceTurn: false);
        }

        if (state.Phase != BattlePhase.Completed)
        {
            _resolver.AdvanceTurn(state);
        }

        return new ApplyCommandResult(true, state, EventLogBatch.FromSource(state.EventLog, eventStart, state.EventLog.Count - eventStart), null);
    }

    private int CompareCommandOrder(BattleState state, CommandEnvelope left, CommandEnvelope right)
    {
        var priority = _rules.GetCommandPriority(state, right).CompareTo(_rules.GetCommandPriority(state, left));
        if (priority != 0)
        {
            return priority;
        }

        var speed = state.GetActor(right.ActorId).Speed.CompareTo(state.GetActor(left.ActorId).Speed);
        return speed != 0 ? speed : StringComparer.Ordinal.Compare(left.ActorId.Value, right.ActorId.Value);
    }

    private struct SmallCommandOrderBuffer
    {
        public const int Capacity = 4;

        private CommandEnvelope _first;
        private CommandEnvelope _second;
        private CommandEnvelope _third;
        private CommandEnvelope _fourth;

        public int Count { get; private set; }

        public CommandEnvelope this[int index]
        {
            readonly get
            {
                if ((uint)index >= (uint)Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                return index switch
                {
                    0 => _first,
                    1 => _second,
                    2 => _third,
                    3 => _fourth,
                    _ => throw new ArgumentOutOfRangeException(nameof(index))
                };
            }
            set
            {
                if ((uint)index >= (uint)Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                SetAt(index, value);
            }
        }

        public void Add(CommandEnvelope command)
        {
            if (Count >= Capacity)
            {
                throw new InvalidOperationException("Small command order buffer capacity exceeded.");
            }

            SetAt(Count, command);
            Count++;
        }

        private void SetAt(int index, CommandEnvelope command)
        {
            switch (index)
            {
                case 0:
                    _first = command;
                    break;
                case 1:
                    _second = command;
                    break;
                case 2:
                    _third = command;
                    break;
                case 3:
                    _fourth = command;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(index));
            }
        }
    }

    private ApplyCommandResult ApplyAcceptedCommand(BattleState state, CommandEnvelope command, bool advanceTurn)
    {
        var eventStart = state.EventLog.Count;
        var actor = state.GetActor(command.ActorId);

        if (actor.IsDefending && command.Intent.Type != CommandType.Defend)
        {
            actor.IsDefending = false;
        }

        state.CommandHistory.Add(new AcceptedCommandRecord(
            command.CommandId,
            command.ActorId,
            command.Intent,
            state.StateVersion));

        AppendCommandAcceptedEvent(state, actor, command);

        var plan = _rules.PlanEffects(state, command);
        for (var i = 0; i < plan.Count; i++)
        {
            _resolver.ApplyEffect(state, plan[i]);
        }

        _resolver.UpdateOutcome(state);
        if (state.Phase == BattlePhase.Completed)
        {
            _events.AppendEvent(state, BattleEventType.BattleEnded, BattleEventMessageKind.BattleEnded, side: state.Winner);
        }
        else if (advanceTurn)
        {
            _resolver.AdvanceTurn(state);
        }

        state.StateVersion++;
        return new ApplyCommandResult(true, state, EventLogBatch.FromSource(state.EventLog, eventStart, state.EventLog.Count - eventStart), null);
    }

    private ApplyCommandResult Reject(BattleState state, string reason)
    {
        var ev = _events.CreateTransientEvent(BattleEventType.Rejected, reason);
        return new ApplyCommandResult(false, state, EventLogBatch.One(ev), reason);
    }

    private ApplyCommandResult Reject(BattleState state, CommandEnvelope command, string reason)
    {
        state.RecordRejectedCommand(new RejectedCommandRecord(
            command.CommandId,
            command.ActorId,
            command.Intent,
            state.StateVersion,
            reason));
        var ev = _events.CreateTransientEvent(BattleEventType.Rejected, reason, command.ActorId);
        return new ApplyCommandResult(false, state, EventLogBatch.One(ev), reason);
    }

    private void AppendCommandAcceptedEvent(BattleState state, ActorState actor, CommandEnvelope command)
    {
        ActorState? target = null;
        if (command.Intent.TargetActorId is { } targetId)
        {
            target = state.GetActor(targetId);
        }

        SkillDefinition? skill = null;
        if (command.Intent.SkillId is { } skillId)
        {
            skill = FindSkill(actor, skillId);
        }

        _events.AppendEvent(
            state,
            BattleEventType.CommandAccepted,
            BattleEventMessageKind.CommandAccepted,
            actor,
            target,
            skill: skill,
            commandType: command.Intent.Type);
    }

    private static SkillDefinition? FindSkill(ActorState actor, SkillId skillId)
    {
        for (var i = 0; i < actor.Skills.Count; i++)
        {
            var skill = actor.Skills[i];
            if (skill.SkillId == skillId)
            {
                return skill;
            }
        }

        return null;
    }
}
