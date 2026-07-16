using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public enum LegalCommandLabelKind
{
    Custom,
    Attack,
    Skill,
    SkillAllTargets,
    Defend,
    Switch,
    MoveToRow
}

public readonly record struct LegalCommand
{
    private const byte HasSkillIdFlag = 1 << 0;
    private const byte HasTargetActorIdFlag = 1 << 1;
    private const byte HasTargetSideFlag = 1 << 2;
    private const byte HasRowFlag = 1 << 3;
    private const byte HasLabelOverrideFlag = 1 << 4;

    private readonly byte _flags;
    private readonly byte _type;
    private readonly byte _labelKind;
    private readonly object? _labelText;
    private readonly ActorId _actorId;
    private readonly SkillId _skillId;
    private readonly ActorId _targetActorId;
    private readonly string? _actorName;
    private readonly string? _targetName;
    private readonly string? _skillName;
    private readonly int _mpCost;
    private readonly int _priority;
    private readonly byte _targetSide;
    private readonly int _row;

    public LegalCommand(
        CommandType Type,
        ActorId ActorId,
        SkillId? SkillId,
        ActorId? TargetActorId,
        string? LabelOverride,
        string Description,
        int MpCost,
        int Priority = 0,
        LegalCommandLabelKind LabelKind = LegalCommandLabelKind.Custom,
        string? ActorName = null,
        string? TargetName = null,
        string? SkillName = null,
        TeamSide? TargetSide = null,
        int? Row = null)
    {
        _type = (byte)Type;
        _actorId = ActorId;
        _mpCost = MpCost;
        _priority = Priority;
        _labelKind = (byte)LabelKind;
        _actorName = ActorName;
        _targetName = TargetName;
        _skillName = SkillName;

        _flags = 0;
        if (LabelOverride is not null)
        {
            _labelText = new LegalCommandText(LabelOverride, Description);
            _flags |= HasLabelOverrideFlag;
        }
        else
        {
            _labelText = Description;
        }

        if (SkillId is { } skillId)
        {
            _skillId = skillId;
            _flags |= HasSkillIdFlag;
        }
        else
        {
            _skillId = default;
        }

        if (TargetActorId is { } targetActorId)
        {
            _targetActorId = targetActorId;
            _flags |= HasTargetActorIdFlag;
        }
        else
        {
            _targetActorId = default;
        }

        if (TargetSide is { } targetSide)
        {
            _targetSide = (byte)targetSide;
            _flags |= HasTargetSideFlag;
        }
        else
        {
            _targetSide = default;
        }

        if (Row is { } row)
        {
            _row = row;
            _flags |= HasRowFlag;
        }
        else
        {
            _row = default;
        }
    }

    public CommandType Type => (CommandType)_type;

    public ActorId ActorId => _actorId;

    public SkillId? SkillId => HasFlag(HasSkillIdFlag) ? _skillId : null;

    public ActorId? TargetActorId => HasFlag(HasTargetActorIdFlag) ? _targetActorId : null;

    public string? LabelOverride => HasFlag(HasLabelOverrideFlag)
        ? ((LegalCommandText)_labelText!).LabelOverride
        : null;

    public string Description => HasFlag(HasLabelOverrideFlag)
        ? ((LegalCommandText)_labelText!).Description
        : (string)_labelText!;

    public int MpCost => _mpCost;

    public int Priority => _priority;

    public LegalCommandLabelKind LabelKind => (LegalCommandLabelKind)_labelKind;

    public string? ActorName => _actorName;

    public string? TargetName => _targetName;

    public string? SkillName => _skillName;

    public TeamSide? TargetSide => HasFlag(HasTargetSideFlag) ? (TeamSide)_targetSide : null;

    public int? Row => HasFlag(HasRowFlag) ? _row : null;

    public string Label => LabelOverride ?? FormatLabel();

    public bool TryFormatLabel(Span<char> destination, out int charsWritten)
    {
        return BattleCommandLabelFormatter.TryFormat(
            Type,
            LabelOverride,
            LabelKind,
            TargetActorId,
            TargetName,
            SkillName,
            TargetSide,
            Row,
            destination,
            out charsWritten);
    }

    private string FormatLabel()
    {
        var target = TargetName ?? TargetActorId?.Value ?? "target";
        return LabelKind switch
        {
            LegalCommandLabelKind.Attack => $"{SkillName ?? "Attack"} -> {target}",
            LegalCommandLabelKind.Skill => $"{SkillName ?? "Skill"} -> {target}",
            LegalCommandLabelKind.SkillAllTargets => $"{SkillName ?? "Skill"} -> All {TargetSide?.ToString().ToLowerInvariant() ?? "targets"}",
            LegalCommandLabelKind.Defend => "Defend",
            LegalCommandLabelKind.Switch => $"Switch -> {target}",
            LegalCommandLabelKind.MoveToRow => $"Move to {(Row == 0 ? "front" : "back")} row",
            _ => Type.ToString()
        };
    }

    private bool HasFlag(byte flag) => (_flags & flag) != 0;

    private sealed record LegalCommandText(string LabelOverride, string Description);
}
