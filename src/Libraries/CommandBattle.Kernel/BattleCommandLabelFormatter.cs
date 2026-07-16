using System.Globalization;

namespace CommandBattle.Kernel;

public static class BattleCommandLabelFormatter
{
    public const int DefaultBufferLength = 128;

    public static bool TryFormat(
        CommandType type,
        string? labelOverride,
        LegalCommandLabelKind labelKind,
        ActorId? targetActorId,
        string? targetName,
        string? skillName,
        TeamSide? targetSide,
        int? row,
        Span<char> destination,
        out int charsWritten)
    {
        var writer = new SpanLabelWriter(destination);
        if (labelOverride is not null)
        {
            writer.Append(labelOverride);
            return writer.TryGetWritten(out charsWritten);
        }

        switch (labelKind)
        {
            case LegalCommandLabelKind.Attack:
                writer.Append(skillName ?? "Attack");
                writer.Append(" -> ");
                AppendTarget(ref writer, targetName, targetActorId);
                break;
            case LegalCommandLabelKind.Skill:
                writer.Append(skillName ?? "Skill");
                writer.Append(" -> ");
                AppendTarget(ref writer, targetName, targetActorId);
                break;
            case LegalCommandLabelKind.SkillAllTargets:
                writer.Append(skillName ?? "Skill");
                writer.Append(" -> All ");
                AppendTargetSide(ref writer, targetSide);
                break;
            case LegalCommandLabelKind.Defend:
                writer.Append("Defend");
                break;
            case LegalCommandLabelKind.Switch:
                writer.Append("Switch -> ");
                AppendTarget(ref writer, targetName, targetActorId);
                break;
            case LegalCommandLabelKind.MoveToRow:
                writer.Append("Move to ");
                writer.Append(row == 0 ? "front" : "back");
                writer.Append(" row");
                break;
            default:
                AppendCommandType(ref writer, type);
                break;
        }

        return writer.TryGetWritten(out charsWritten);
    }

    private static void AppendTarget(ref SpanLabelWriter writer, string? targetName, ActorId? targetActorId)
    {
        writer.Append(targetName ?? targetActorId?.Value ?? "target");
    }

    private static void AppendTargetSide(ref SpanLabelWriter writer, TeamSide? targetSide)
    {
        if (targetSide == TeamSide.Heroes)
        {
            writer.Append("heroes");
        }
        else if (targetSide == TeamSide.Enemies)
        {
            writer.Append("enemies");
        }
        else
        {
            writer.Append("targets");
        }
    }

    private static void AppendCommandType(ref SpanLabelWriter writer, CommandType type)
    {
        switch (type)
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
                writer.Append((int)type);
                break;
        }
    }

    private ref struct SpanLabelWriter
    {
        private readonly Span<char> _destination;
        private int _written;
        private bool _failed;

        public SpanLabelWriter(Span<char> destination)
        {
            _destination = destination;
            _written = 0;
            _failed = false;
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
