using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public enum BattleEventType
{
    CommandAccepted,
    Damage,
    Heal,
    Defend,
    SpendMp,
    Defeated,
    TurnStarted,
    BattleEnded,
    Rejected,
    StatusApplied,
    StatusTick,
    StatusExpired
}

public enum BattleEventMessageKind
{
    Custom,
    CommandAccepted,
    BattleEnded,
    MpSpent,
    DamageDealt,
    Healed,
    Defended,
    Defeated,
    Switched,
    Moved,
    ToughnessDamaged,
    Broken,
    EnergyChanged,
    TeamResourceChanged,
    FollowUpDamaged,
    StatusRefreshed,
    StatusAfflicted,
    TurnStarted,
    PoisonTicked,
    StatusExpired,
    EnteredBattle,
    AdvancedRow
}

[MessagePackFormatter(typeof(BattleEventFormatter))]
public readonly record struct BattleEvent
{
    private const byte HasActorIdFlag = 1 << 0;
    private const byte HasTargetActorIdFlag = 1 << 1;
    private const byte HasAmountFlag = 1 << 2;
    private const byte HasCommandTypeFlag = 1 << 3;
    private const byte HasSideFlag = 1 << 4;
    private const byte HasRowFlag = 1 << 5;
    private const byte TextKindNone = 0;
    private const byte TextKindMessageOverride = 1;
    private const byte TextKindSkillName = 2;
    private const byte TextKindStatusName = 3;
    private const byte TextKindCombined = 4;

    private readonly byte _flags;
    private readonly byte _type;
    private readonly byte _messageKind;
    private readonly byte _textKind;
    private readonly object? _text;
    private readonly ActorId _actorId;
    private readonly ActorId _targetActorId;
    private readonly int _amount;
    private readonly byte _commandType;
    private readonly byte _side;
    private readonly int _row;

    public BattleEvent(
        long Sequence,
        BattleEventType Type,
        string? MessageOverride,
        ActorId? ActorId = null,
        ActorId? TargetActorId = null,
        int? Amount = null,
        BattleEventMessageKind MessageKind = BattleEventMessageKind.Custom,
        string? ActorName = null,
        string? TargetName = null,
        string? SkillName = null,
        string? StatusName = null,
        global::CommandBattle.Kernel.CommandType? CommandType = null,
        TeamSide? Side = null,
        int? Row = null)
    {
        this.Sequence = Sequence;
        _type = (byte)Type;
        _messageKind = (byte)MessageKind;
        this.ActorName = ActorName;
        this.TargetName = TargetName;

        _flags = 0;
        var textCount = (MessageOverride is null ? 0 : 1)
            + (SkillName is null ? 0 : 1)
            + (StatusName is null ? 0 : 1);
        if (textCount > 1)
        {
            _text = new BattleEventText(MessageOverride, SkillName, StatusName);
            _textKind = TextKindCombined;
        }
        else if (MessageOverride is not null)
        {
            _text = MessageOverride;
            _textKind = TextKindMessageOverride;
        }
        else if (SkillName is not null)
        {
            _text = SkillName;
            _textKind = TextKindSkillName;
        }
        else if (StatusName is not null)
        {
            _text = StatusName;
            _textKind = TextKindStatusName;
        }
        else
        {
            _text = null;
            _textKind = TextKindNone;
        }

        if (ActorId is { } actorId)
        {
            _actorId = actorId;
            _flags |= HasActorIdFlag;
        }
        else
        {
            _actorId = default;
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

        if (Amount is { } amount)
        {
            _amount = amount;
            _flags |= HasAmountFlag;
        }
        else
        {
            _amount = default;
        }

        if (CommandType is { } commandType)
        {
            _commandType = (byte)commandType;
            _flags |= HasCommandTypeFlag;
        }
        else
        {
            _commandType = default;
        }

        if (Side is { } side)
        {
            _side = (byte)side;
            _flags |= HasSideFlag;
        }
        else
        {
            _side = default;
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

    public long Sequence { get; }

    public BattleEventType Type => (BattleEventType)_type;

    public string? MessageOverride => _textKind == TextKindCombined
        ? ((BattleEventText)_text!).MessageOverride
        : _textKind == TextKindMessageOverride ? (string?)_text : null;

    public ActorId? ActorId => HasFlag(HasActorIdFlag) ? _actorId : null;

    public ActorId? TargetActorId => HasFlag(HasTargetActorIdFlag) ? _targetActorId : null;

    public int? Amount => HasFlag(HasAmountFlag) ? _amount : null;

    public BattleEventMessageKind MessageKind => (BattleEventMessageKind)_messageKind;

    public string? ActorName { get; }

    public string? TargetName { get; }

    public string? SkillName => _textKind == TextKindCombined
        ? ((BattleEventText)_text!).SkillName
        : _textKind == TextKindSkillName ? (string?)_text : null;

    public string? StatusName => _textKind == TextKindCombined
        ? ((BattleEventText)_text!).StatusName
        : _textKind == TextKindStatusName ? (string?)_text : null;

    public global::CommandBattle.Kernel.CommandType? CommandType => HasFlag(HasCommandTypeFlag) ? (global::CommandBattle.Kernel.CommandType)_commandType : null;

    public TeamSide? Side => HasFlag(HasSideFlag) ? (TeamSide)_side : null;

    public int? Row => HasFlag(HasRowFlag) ? _row : null;

    public string SchemaVersion => BattleContractVersions.EventLogSchemaVersion;

    public string Message => MessageOverride ?? FormatMessage();

    public bool TryFormatMessage(Span<char> destination, out int charsWritten)
    {
        return BattleEventMessageFormatter.TryFormat(
            Type,
            MessageKind,
            MessageOverride,
            ActorId,
            TargetActorId,
            Amount,
            CommandType,
            Side,
            Row,
            ActorName,
            TargetName,
            SkillName,
            StatusName,
            destination,
            out charsWritten);
    }

    private string FormatMessage()
    {
        var actor = ActorName ?? ActorId?.Value ?? "Actor";
        var target = TargetName ?? TargetActorId?.Value ?? "target";
        return MessageKind switch
        {
            BattleEventMessageKind.CommandAccepted => $"{actor} chose {FormatCommand(target)}.",
            BattleEventMessageKind.BattleEnded => Side switch
            {
                TeamSide.Heroes => "Battle ended. Heroes win.",
                TeamSide.Enemies => "Battle ended. Enemies win.",
                _ => "Battle ended in a draw."
            },
            BattleEventMessageKind.MpSpent => $"{actor} spent {Amount ?? 0} MP.",
            BattleEventMessageKind.DamageDealt => $"{actor} dealt {Amount ?? 0} damage to {target}.",
            BattleEventMessageKind.Healed => $"{actor} healed {target} for {Amount ?? 0} HP.",
            BattleEventMessageKind.Defended => $"{actor} is defending.",
            BattleEventMessageKind.Defeated => $"{actor} was defeated.",
            BattleEventMessageKind.Switched => $"{actor} switched to {target}.",
            BattleEventMessageKind.Moved => $"{actor} moved to row {Row ?? 0}.",
            BattleEventMessageKind.ToughnessDamaged => $"{actor} reduced {target}'s Toughness by {Amount ?? 0}.",
            BattleEventMessageKind.Broken => $"{actor} is Broken.",
            BattleEventMessageKind.EnergyChanged => $"{actor}'s Energy changed by {Amount ?? 0}.",
            BattleEventMessageKind.TeamResourceChanged => $"{Side} resource changed by {Amount ?? 0}.",
            BattleEventMessageKind.FollowUpDamaged => $"{actor} followed up for {Amount ?? 0} damage to {target}.",
            BattleEventMessageKind.StatusRefreshed => $"{target}'s {StatusName ?? "status"} was refreshed.",
            BattleEventMessageKind.StatusAfflicted => $"{target} was afflicted with {StatusName ?? "status"}.",
            BattleEventMessageKind.TurnStarted => $"{actor}'s turn.",
            BattleEventMessageKind.PoisonTicked => $"{actor} took {Amount ?? 0} poison damage.",
            BattleEventMessageKind.StatusExpired => $"{actor}'s {StatusName ?? "status"} wore off.",
            BattleEventMessageKind.EnteredBattle => $"{actor} entered battle.",
            BattleEventMessageKind.AdvancedRow => $"{actor} advanced to row {Row ?? 0}.",
            _ => Type.ToString()
        };
    }

    private string FormatCommand(string target)
    {
        return CommandType switch
        {
            global::CommandBattle.Kernel.CommandType.Attack => TargetActorId is null ? "Attack" : $"Attack -> {target}",
            global::CommandBattle.Kernel.CommandType.Defend => "Defend",
            global::CommandBattle.Kernel.CommandType.Skill => TargetActorId is null ? SkillName ?? "Skill" : $"{SkillName ?? "Skill"} -> {target}",
            global::CommandBattle.Kernel.CommandType.Switch => TargetActorId is null ? "Switch" : $"Switch -> {target}",
            global::CommandBattle.Kernel.CommandType.Move => "Move",
            global::CommandBattle.Kernel.CommandType.Ultimate => TargetActorId is null ? SkillName ?? "Ultimate" : $"{SkillName ?? "Ultimate"} -> {target}",
            _ => CommandType?.ToString() ?? "Command"
        };
    }

    private bool HasFlag(byte flag) => (_flags & flag) != 0;

    private sealed record BattleEventText(string? MessageOverride, string? SkillName, string? StatusName);
}
