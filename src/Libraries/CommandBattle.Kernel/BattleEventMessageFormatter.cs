using System.Globalization;

namespace CommandBattle.Kernel;

public static class BattleEventMessageFormatter
{
    public const int DefaultBufferLength = 256;

    public static bool TryFormat(
        BattleEventType type,
        BattleEventMessageKind messageKind,
        string? messageOverride,
        ActorId? actorId,
        ActorId? targetActorId,
        int? amount,
        CommandType? commandType,
        TeamSide? side,
        int? row,
        string? actorName,
        string? targetName,
        string? skillName,
        string? statusName,
        Span<char> destination,
        out int charsWritten)
    {
        var writer = new SpanMessageWriter(destination);
        if (messageOverride is not null)
        {
            writer.Append(messageOverride);
            return writer.TryGetWritten(out charsWritten);
        }

        WriteMessage(
            ref writer,
            type,
            messageKind,
            actorId,
            targetActorId,
            amount,
            commandType,
            side,
            row,
            actorName,
            targetName,
            skillName,
            statusName);
        return writer.TryGetWritten(out charsWritten);
    }

    private static void WriteMessage(
        ref SpanMessageWriter writer,
        BattleEventType type,
        BattleEventMessageKind messageKind,
        ActorId? actorId,
        ActorId? targetActorId,
        int? amount,
        CommandType? commandType,
        TeamSide? side,
        int? row,
        string? actorName,
        string? targetName,
        string? skillName,
        string? statusName)
    {
        switch (messageKind)
        {
            case BattleEventMessageKind.CommandAccepted:
                AppendActor(ref writer, actorName, actorId);
                writer.Append(" chose ");
                AppendCommand(ref writer, commandType, targetActorId, targetName, skillName);
                writer.Append('.');
                break;
            case BattleEventMessageKind.BattleEnded:
                if (side == TeamSide.Heroes)
                {
                    writer.Append("Battle ended. Heroes win.");
                }
                else if (side == TeamSide.Enemies)
                {
                    writer.Append("Battle ended. Enemies win.");
                }
                else
                {
                    writer.Append("Battle ended in a draw.");
                }

                break;
            case BattleEventMessageKind.MpSpent:
                AppendActor(ref writer, actorName, actorId);
                writer.Append(" spent ");
                writer.Append(amount ?? 0);
                writer.Append(" MP.");
                break;
            case BattleEventMessageKind.DamageDealt:
                AppendActor(ref writer, actorName, actorId);
                writer.Append(" dealt ");
                writer.Append(amount ?? 0);
                writer.Append(" damage to ");
                AppendTarget(ref writer, targetName, targetActorId);
                writer.Append('.');
                break;
            case BattleEventMessageKind.Healed:
                AppendActor(ref writer, actorName, actorId);
                writer.Append(" healed ");
                AppendTarget(ref writer, targetName, targetActorId);
                writer.Append(" for ");
                writer.Append(amount ?? 0);
                writer.Append(" HP.");
                break;
            case BattleEventMessageKind.Defended:
                AppendActor(ref writer, actorName, actorId);
                writer.Append(" is defending.");
                break;
            case BattleEventMessageKind.Defeated:
                AppendActor(ref writer, actorName, actorId);
                writer.Append(" was defeated.");
                break;
            case BattleEventMessageKind.Switched:
                AppendActor(ref writer, actorName, actorId);
                writer.Append(" switched to ");
                AppendTarget(ref writer, targetName, targetActorId);
                writer.Append('.');
                break;
            case BattleEventMessageKind.Moved:
                AppendActor(ref writer, actorName, actorId);
                writer.Append(" moved to row ");
                writer.Append(row ?? 0);
                writer.Append('.');
                break;
            case BattleEventMessageKind.ToughnessDamaged:
                AppendActor(ref writer, actorName, actorId);
                writer.Append(" reduced ");
                AppendTarget(ref writer, targetName, targetActorId);
                writer.Append("'s Toughness by ");
                writer.Append(amount ?? 0);
                writer.Append('.');
                break;
            case BattleEventMessageKind.Broken:
                AppendActor(ref writer, actorName, actorId);
                writer.Append(" is Broken.");
                break;
            case BattleEventMessageKind.EnergyChanged:
                AppendActor(ref writer, actorName, actorId);
                writer.Append("'s Energy changed by ");
                writer.Append(amount ?? 0);
                writer.Append('.');
                break;
            case BattleEventMessageKind.TeamResourceChanged:
                AppendSide(ref writer, side);
                writer.Append(" resource changed by ");
                writer.Append(amount ?? 0);
                writer.Append('.');
                break;
            case BattleEventMessageKind.FollowUpDamaged:
                AppendActor(ref writer, actorName, actorId);
                writer.Append(" followed up for ");
                writer.Append(amount ?? 0);
                writer.Append(" damage to ");
                AppendTarget(ref writer, targetName, targetActorId);
                writer.Append('.');
                break;
            case BattleEventMessageKind.StatusRefreshed:
                AppendTarget(ref writer, targetName, targetActorId);
                writer.Append("'s ");
                writer.Append(statusName ?? "status");
                writer.Append(" was refreshed.");
                break;
            case BattleEventMessageKind.StatusAfflicted:
                AppendTarget(ref writer, targetName, targetActorId);
                writer.Append(" was afflicted with ");
                writer.Append(statusName ?? "status");
                writer.Append('.');
                break;
            case BattleEventMessageKind.TurnStarted:
                AppendActor(ref writer, actorName, actorId);
                writer.Append("'s turn.");
                break;
            case BattleEventMessageKind.PoisonTicked:
                AppendActor(ref writer, actorName, actorId);
                writer.Append(" took ");
                writer.Append(amount ?? 0);
                writer.Append(" poison damage.");
                break;
            case BattleEventMessageKind.StatusExpired:
                AppendActor(ref writer, actorName, actorId);
                writer.Append("'s ");
                writer.Append(statusName ?? "status");
                writer.Append(" wore off.");
                break;
            case BattleEventMessageKind.EnteredBattle:
                AppendActor(ref writer, actorName, actorId);
                writer.Append(" entered battle.");
                break;
            case BattleEventMessageKind.AdvancedRow:
                AppendActor(ref writer, actorName, actorId);
                writer.Append(" advanced to row ");
                writer.Append(row ?? 0);
                writer.Append('.');
                break;
            default:
                AppendEventType(ref writer, type);
                break;
        }
    }

    private static void AppendActor(ref SpanMessageWriter writer, string? actorName, ActorId? actorId)
    {
        writer.Append(actorName ?? actorId?.Value ?? "Actor");
    }

    private static void AppendTarget(ref SpanMessageWriter writer, string? targetName, ActorId? targetActorId)
    {
        writer.Append(targetName ?? targetActorId?.Value ?? "target");
    }

    private static void AppendCommand(
        ref SpanMessageWriter writer,
        CommandType? commandType,
        ActorId? targetActorId,
        string? targetName,
        string? skillName)
    {
        var hasTarget = targetActorId is not null;
        switch (commandType)
        {
            case CommandType.Attack:
                writer.Append("Attack");
                AppendCommandTarget(ref writer, hasTarget, targetName, targetActorId);
                break;
            case CommandType.Defend:
                writer.Append("Defend");
                break;
            case CommandType.Skill:
                writer.Append(skillName ?? "Skill");
                AppendCommandTarget(ref writer, hasTarget, targetName, targetActorId);
                break;
            case CommandType.Switch:
                writer.Append("Switch");
                AppendCommandTarget(ref writer, hasTarget, targetName, targetActorId);
                break;
            case CommandType.Move:
                writer.Append("Move");
                break;
            case CommandType.Ultimate:
                writer.Append(skillName ?? "Ultimate");
                AppendCommandTarget(ref writer, hasTarget, targetName, targetActorId);
                break;
            case null:
                writer.Append("Command");
                break;
            default:
                AppendCommandType(ref writer, commandType.Value);
                break;
        }
    }

    private static void AppendCommandTarget(
        ref SpanMessageWriter writer,
        bool hasTarget,
        string? targetName,
        ActorId? targetActorId)
    {
        if (!hasTarget)
        {
            return;
        }

        writer.Append(" -> ");
        AppendTarget(ref writer, targetName, targetActorId);
    }

    private static void AppendSide(ref SpanMessageWriter writer, TeamSide? side)
    {
        if (side == TeamSide.Heroes)
        {
            writer.Append("Heroes");
        }
        else if (side == TeamSide.Enemies)
        {
            writer.Append("Enemies");
        }
    }

    private static void AppendCommandType(ref SpanMessageWriter writer, CommandType commandType)
    {
        switch (commandType)
        {
            case CommandType.Attack:
                writer.Append("Attack");
                break;
            case CommandType.Skill:
                writer.Append("Skill");
                break;
            case CommandType.Defend:
                writer.Append("Defend");
                break;
            case CommandType.Switch:
                writer.Append("Switch");
                break;
            case CommandType.Move:
                writer.Append("Move");
                break;
            case CommandType.Ultimate:
                writer.Append("Ultimate");
                break;
            default:
                writer.Append((int)commandType);
                break;
        }
    }

    private static void AppendEventType(ref SpanMessageWriter writer, BattleEventType type)
    {
        switch (type)
        {
            case BattleEventType.CommandAccepted:
                writer.Append("CommandAccepted");
                break;
            case BattleEventType.Damage:
                writer.Append("Damage");
                break;
            case BattleEventType.Heal:
                writer.Append("Heal");
                break;
            case BattleEventType.Defend:
                writer.Append("Defend");
                break;
            case BattleEventType.SpendMp:
                writer.Append("SpendMp");
                break;
            case BattleEventType.Defeated:
                writer.Append("Defeated");
                break;
            case BattleEventType.TurnStarted:
                writer.Append("TurnStarted");
                break;
            case BattleEventType.BattleEnded:
                writer.Append("BattleEnded");
                break;
            case BattleEventType.Rejected:
                writer.Append("Rejected");
                break;
            case BattleEventType.StatusApplied:
                writer.Append("StatusApplied");
                break;
            case BattleEventType.StatusTick:
                writer.Append("StatusTick");
                break;
            case BattleEventType.StatusExpired:
                writer.Append("StatusExpired");
                break;
            default:
                writer.Append((int)type);
                break;
        }
    }

    private ref struct SpanMessageWriter
    {
        private readonly Span<char> _destination;
        private int _written;
        private bool _failed;

        public SpanMessageWriter(Span<char> destination)
        {
            _destination = destination;
            _written = 0;
            _failed = false;
        }

        public void Append(char value)
        {
            if (!_failed && _written < _destination.Length)
            {
                _destination[_written] = value;
            }
            else
            {
                _failed = true;
            }

            _written++;
        }

        public void Append(string value)
        {
            Append(value.AsSpan());
        }

        public void Append(ReadOnlySpan<char> value)
        {
            if (!_failed && value.Length <= _destination.Length - _written)
            {
                value.CopyTo(_destination[_written..]);
            }
            else
            {
                _failed = true;
            }

            _written += value.Length;
        }

        public void Append(int value)
        {
            if (!_failed
                && value.TryFormat(_destination[_written..], out var charsWritten, provider: CultureInfo.InvariantCulture))
            {
                _written += charsWritten;
                return;
            }

            _failed = true;
            _written += CountIntChars(value);
        }

        public bool TryGetWritten(out int charsWritten)
        {
            charsWritten = _failed ? 0 : _written;
            return !_failed;
        }

        private static int CountIntChars(int value)
        {
            if (value == 0)
            {
                return 1;
            }

            var count = value < 0 ? 1 : 0;
            var remaining = value;
            while (remaining != 0)
            {
                remaining /= 10;
                count++;
            }

            return count;
        }
    }
}
