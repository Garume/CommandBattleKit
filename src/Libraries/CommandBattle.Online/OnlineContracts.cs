using System.Globalization;
using CommandBattle.Kernel;
using MessagePack;
using MessagePack.Formatters;

namespace CommandBattle.Online;

[MessagePackObject(true)]
public readonly record struct PlayerId(string Value)
{
    public override string ToString() => Value;

    public bool TryFormat(Span<char> destination, out int charsWritten)
    {
        var value = Value ?? string.Empty;
        if (value.AsSpan().TryCopyTo(destination))
        {
            charsWritten = value.Length;
            return true;
        }

        charsWritten = 0;
        return false;
    }
}

[MessagePackObject(true)]
public readonly record struct RequestId(string Value)
{
    public override string ToString() => Value;

    public bool TryFormat(Span<char> destination, out int charsWritten)
    {
        var value = Value ?? string.Empty;
        if (value.AsSpan().TryCopyTo(destination))
        {
            charsWritten = value.Length;
            return true;
        }

        charsWritten = 0;
        return false;
    }
}

[MessagePackObject(true)]
public readonly record struct ViewerInputRequestToken(long Value)
{
    public override string ToString() => Value.ToString();

    public bool TryFormat(Span<char> destination, out int charsWritten)
    {
        return Value.TryFormat(destination, out charsWritten, provider: CultureInfo.InvariantCulture);
    }
}

[MessagePackObject(true)]
public readonly record struct ViewerLegalCommandToken(long Value)
{
    public override string ToString() => Value.ToString();

    public bool TryFormat(Span<char> destination, out int charsWritten)
    {
        return Value.TryFormat(destination, out charsWritten, provider: CultureInfo.InvariantCulture);
    }
}

[MessagePackObject(true)]
public readonly record struct ViewerStateCursor(long StateVersion, long EventSequence)
{
    public override string ToString() => $"{StateVersion}:{EventSequence}";

    public bool TryFormat(Span<char> destination, out int charsWritten)
    {
        charsWritten = 0;
        if (!StateVersion.TryFormat(destination, out var stateChars, provider: CultureInfo.InvariantCulture))
        {
            return false;
        }

        if (stateChars >= destination.Length)
        {
            return false;
        }

        destination[stateChars] = ':';
        if (!EventSequence.TryFormat(destination[(stateChars + 1)..], out var eventChars, provider: CultureInfo.InvariantCulture))
        {
            return false;
        }

        charsWritten = stateChars + 1 + eventChars;
        return true;
    }
}

[MessagePackObject(true)]
public readonly record struct ViewerEventCursor(long ViewerSequence, bool IsTransient = false)
{
    public override string ToString() => IsTransient ? $"transient:{ViewerSequence}" : ViewerSequence.ToString();

    public bool TryFormat(Span<char> destination, out int charsWritten)
    {
        const string transientPrefix = "transient:";
        charsWritten = 0;
        if (!IsTransient)
        {
            return ViewerSequence.TryFormat(destination, out charsWritten, provider: CultureInfo.InvariantCulture);
        }

        if (!transientPrefix.AsSpan().TryCopyTo(destination))
        {
            return false;
        }

        if (!ViewerSequence.TryFormat(destination[transientPrefix.Length..], out var sequenceChars, provider: CultureInfo.InvariantCulture))
        {
            return false;
        }

        charsWritten = transientPrefix.Length + sequenceChars;
        return true;
    }
}

[MessagePackObject(true)]
public readonly record struct AuthenticatedPlayer(PlayerId PlayerId);

[MessagePackObject(true)]
public sealed record OnlineBattleDefinition(
    string BattleId,
    BattleSetup Setup,
    IBattleRules Rules,
    IReadOnlyDictionary<PlayerId, TeamSide> PlayerSides,
    string RulesetId = "custom",
    string RulesVersion = "1.0.0");

[MessagePackObject(true)]
public readonly record struct CreateOnlineBattleResult(
    string BattleId,
    IReadOnlyList<PlayerId> Players);

[MessagePackObject(true)]
public readonly record struct GetPlayerViewRequest(string BattleId);

[MessagePackObject(true)]
public readonly record struct GetBattleUpdatesRequest(
    string BattleId,
    long AfterViewerSequence = 0);

[MessagePackObject(true)]
public readonly record struct GetReconnectSnapshotRequest(
    string BattleId,
    long AfterViewerSequence = 0);

[MessagePackObject(true)]
public readonly record struct CommandSubmitDto(
    string BattleId,
    RequestId RequestId,
    ViewerInputRequestToken? InputToken = null,
    ViewerLegalCommandToken? LegalCommandToken = null,
    CommandId? ClientCommandId = null,
    long? ClientSequence = null,
    CommandIntent? Intent = null);

public enum SubmitCommandStatus
{
    Accepted,
    Rejected,
    ResyncRequired,
    BattleCompleted
}

[MessagePackObject(true)]
[MessagePackFormatter(typeof(VisibleActorViewFormatter))]
public readonly record struct VisibleActorView(
    ActorId? ActorId,
    string Name,
    TeamSide Side,
    bool IsKnown,
    bool IsActive,
    BattlePosition Position,
    int? Hp,
    int? MaxHp,
    int? Mp,
    int? MaxMp,
    bool? IsDefending,
    bool? IsAlive,
    int? Toughness,
    int? MaxToughness,
    int? Energy,
    int? MaxEnergy,
    IReadOnlyList<StatusView> Statuses);

[MessagePackObject(true)]
public readonly record struct VisibleLegalCommand
{
    public VisibleLegalCommand(
        ViewerLegalCommandToken token,
        CommandType type,
        ActorId actorId,
        SkillId? skillId,
        ActorId? targetActorId,
        string label,
        string description,
        int mpCost,
        int priority)
        : this(
            token,
            type,
            actorId,
            skillId,
            targetActorId,
            label,
            description,
            mpCost,
            priority,
            LegalCommandLabelKind.Custom,
            null,
            null,
            null,
            null,
            null)
    {
    }

    [SerializationConstructor]
    public VisibleLegalCommand(
        ViewerLegalCommandToken token,
        CommandType type,
        ActorId actorId,
        SkillId? skillId,
        ActorId? targetActorId,
        string? labelOverride,
        string description,
        int mpCost,
        int priority,
        LegalCommandLabelKind labelKind,
        string? actorName,
        string? targetName,
        string? skillName,
        TeamSide? targetSide,
        int? row)
    {
        Token = token;
        Type = type;
        ActorId = actorId;
        SkillId = skillId;
        TargetActorId = targetActorId;
        LabelOverride = labelOverride;
        Description = description;
        MpCost = mpCost;
        Priority = priority;
        LabelKind = labelKind;
        ActorName = actorName;
        TargetName = targetName;
        SkillName = skillName;
        TargetSide = targetSide;
        Row = row;
    }

    public ViewerLegalCommandToken Token { get; }
    public CommandType Type { get; }
    public ActorId ActorId { get; }
    public SkillId? SkillId { get; }
    public ActorId? TargetActorId { get; }
    public string? LabelOverride { get; }
    public string Description { get; }
    public int MpCost { get; }
    public int Priority { get; }
    public LegalCommandLabelKind LabelKind { get; }
    public string? ActorName { get; }
    public string? TargetName { get; }
    public string? SkillName { get; }
    public TeamSide? TargetSide { get; }
    public int? Row { get; }

    [IgnoreMember]
    public string Label
    {
        get
        {
            if (LabelOverride is not null)
            {
                return LabelOverride;
            }

            Span<char> buffer = stackalloc char[BattleCommandLabelFormatter.DefaultBufferLength];
            return TryFormatLabel(buffer, out var written)
                ? new string(buffer[..written])
                : Type.ToString();
        }
    }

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
}

[MessagePackObject(true)]
[MessagePackFormatter(typeof(OnlinePlayerViewFormatter))]
public readonly record struct OnlinePlayerView(
    string BattleId,
    PlayerId ViewerPlayerId,
    ViewerStateCursor Cursor,
    BattlePhase Phase,
    TeamSide? Winner,
    ActorId? CurrentActorId,
    ViewerInputRequestToken? InputToken,
    IReadOnlyList<VisibleActorView> Actors,
    IReadOnlyList<VisibleLegalCommand> LegalCommands,
    IReadOnlyList<ActorId> TimelinePreview,
    IReadOnlyDictionary<TeamSide, int> TeamResources);

public sealed class VisibleActorViewFormatter : IMessagePackFormatter<VisibleActorView>
{
    public void Serialize(ref MessagePackWriter writer, VisibleActorView value, MessagePackSerializerOptions options)
    {
        writer.WriteArrayHeader(17);
        OnlineMessagePackFormatterHelpers.SerializeNullable(ref writer, value.ActorId, options);
        writer.Write(value.Name);
        OnlineMessagePackFormatterHelpers.Serialize(ref writer, value.Side, options);
        writer.Write(value.IsKnown);
        writer.Write(value.IsActive);
        OnlineMessagePackFormatterHelpers.Serialize(ref writer, value.Position, options);
        OnlineMessagePackFormatterHelpers.SerializeNullable(ref writer, value.Hp, options);
        OnlineMessagePackFormatterHelpers.SerializeNullable(ref writer, value.MaxHp, options);
        OnlineMessagePackFormatterHelpers.SerializeNullable(ref writer, value.Mp, options);
        OnlineMessagePackFormatterHelpers.SerializeNullable(ref writer, value.MaxMp, options);
        OnlineMessagePackFormatterHelpers.SerializeNullable(ref writer, value.IsDefending, options);
        OnlineMessagePackFormatterHelpers.SerializeNullable(ref writer, value.IsAlive, options);
        OnlineMessagePackFormatterHelpers.SerializeNullable(ref writer, value.Toughness, options);
        OnlineMessagePackFormatterHelpers.SerializeNullable(ref writer, value.MaxToughness, options);
        OnlineMessagePackFormatterHelpers.SerializeNullable(ref writer, value.Energy, options);
        OnlineMessagePackFormatterHelpers.SerializeNullable(ref writer, value.MaxEnergy, options);
        OnlineMessagePackFormatterHelpers.SerializeList(ref writer, value.Statuses, options);
    }

    public VisibleActorView Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return default;
        }

        options.Security.DepthStep(ref reader);
        try
        {
            var count = reader.ReadArrayHeader();
            var actorId = count > 0 ? OnlineMessagePackFormatterHelpers.DeserializeNullable<ActorId>(ref reader, options) : null;
            var name = count > 1 ? reader.ReadString() ?? string.Empty : string.Empty;
            var side = count > 2 ? OnlineMessagePackFormatterHelpers.Deserialize<TeamSide>(ref reader, options) : default;
            var isKnown = count > 3 && reader.ReadBoolean();
            var isActive = count > 4 && reader.ReadBoolean();
            var position = count > 5 ? OnlineMessagePackFormatterHelpers.Deserialize<BattlePosition>(ref reader, options) : default;
            var hp = count > 6 ? OnlineMessagePackFormatterHelpers.DeserializeNullable<int>(ref reader, options) : null;
            var maxHp = count > 7 ? OnlineMessagePackFormatterHelpers.DeserializeNullable<int>(ref reader, options) : null;
            var mp = count > 8 ? OnlineMessagePackFormatterHelpers.DeserializeNullable<int>(ref reader, options) : null;
            var maxMp = count > 9 ? OnlineMessagePackFormatterHelpers.DeserializeNullable<int>(ref reader, options) : null;
            var isDefending = count > 10 ? OnlineMessagePackFormatterHelpers.DeserializeNullable<bool>(ref reader, options) : null;
            var isAlive = count > 11 ? OnlineMessagePackFormatterHelpers.DeserializeNullable<bool>(ref reader, options) : null;
            var toughness = count > 12 ? OnlineMessagePackFormatterHelpers.DeserializeNullable<int>(ref reader, options) : null;
            var maxToughness = count > 13 ? OnlineMessagePackFormatterHelpers.DeserializeNullable<int>(ref reader, options) : null;
            var energy = count > 14 ? OnlineMessagePackFormatterHelpers.DeserializeNullable<int>(ref reader, options) : null;
            var maxEnergy = count > 15 ? OnlineMessagePackFormatterHelpers.DeserializeNullable<int>(ref reader, options) : null;
            var statuses = count > 16 ? OnlineMessagePackFormatterHelpers.DeserializeList<StatusView>(ref reader, options) : Array.Empty<StatusView>();
            for (var i = 17; i < count; i++)
            {
                reader.Skip();
            }

            return new VisibleActorView(
                actorId,
                name,
                side,
                isKnown,
                isActive,
                position,
                hp,
                maxHp,
                mp,
                maxMp,
                isDefending,
                isAlive,
                toughness,
                maxToughness,
                energy,
                maxEnergy,
                statuses);
        }
        finally
        {
            reader.Depth--;
        }
    }
}

public sealed class OnlinePlayerViewFormatter : IMessagePackFormatter<OnlinePlayerView>
{
    public void Serialize(ref MessagePackWriter writer, OnlinePlayerView value, MessagePackSerializerOptions options)
    {
        writer.WriteArrayHeader(11);
        writer.Write(value.BattleId);
        OnlineMessagePackFormatterHelpers.Serialize(ref writer, value.ViewerPlayerId, options);
        OnlineMessagePackFormatterHelpers.Serialize(ref writer, value.Cursor, options);
        OnlineMessagePackFormatterHelpers.Serialize(ref writer, value.Phase, options);
        OnlineMessagePackFormatterHelpers.SerializeNullable(ref writer, value.Winner, options);
        OnlineMessagePackFormatterHelpers.SerializeNullable(ref writer, value.CurrentActorId, options);
        OnlineMessagePackFormatterHelpers.SerializeNullable(ref writer, value.InputToken, options);
        OnlineMessagePackFormatterHelpers.SerializeList(ref writer, value.Actors, options);
        OnlineMessagePackFormatterHelpers.SerializeList(ref writer, value.LegalCommands, options);
        OnlineMessagePackFormatterHelpers.SerializeList(ref writer, value.TimelinePreview, options);
        OnlineMessagePackFormatterHelpers.SerializeTeamResources(ref writer, value.TeamResources, options);
    }

    public OnlinePlayerView Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return default;
        }

        options.Security.DepthStep(ref reader);
        try
        {
            var count = reader.ReadArrayHeader();
            var battleId = count > 0 ? reader.ReadString() ?? string.Empty : string.Empty;
            var viewerPlayerId = count > 1 ? OnlineMessagePackFormatterHelpers.Deserialize<PlayerId>(ref reader, options) : default;
            var cursor = count > 2 ? OnlineMessagePackFormatterHelpers.Deserialize<ViewerStateCursor>(ref reader, options) : default;
            var phase = count > 3 ? OnlineMessagePackFormatterHelpers.Deserialize<BattlePhase>(ref reader, options) : default;
            var winner = count > 4 ? OnlineMessagePackFormatterHelpers.DeserializeNullable<TeamSide>(ref reader, options) : null;
            var currentActorId = count > 5 ? OnlineMessagePackFormatterHelpers.DeserializeNullable<ActorId>(ref reader, options) : null;
            var inputToken = count > 6 ? OnlineMessagePackFormatterHelpers.DeserializeNullable<ViewerInputRequestToken>(ref reader, options) : null;
            var actors = count > 7 ? OnlineMessagePackFormatterHelpers.DeserializeList<VisibleActorView>(ref reader, options) : Array.Empty<VisibleActorView>();
            var legalCommands = count > 8 ? OnlineMessagePackFormatterHelpers.DeserializeList<VisibleLegalCommand>(ref reader, options) : Array.Empty<VisibleLegalCommand>();
            var timelinePreview = count > 9 ? OnlineMessagePackFormatterHelpers.DeserializeList<ActorId>(ref reader, options) : Array.Empty<ActorId>();
            var teamResources = count > 10 ? OnlineMessagePackFormatterHelpers.DeserializeTeamResources(ref reader, options) : OnlineMessagePackFormatterHelpers.EmptyTeamResources;
            for (var i = 11; i < count; i++)
            {
                reader.Skip();
            }

            return new OnlinePlayerView(
                battleId,
                viewerPlayerId,
                cursor,
                phase,
                winner,
                currentActorId,
                inputToken,
                actors,
                legalCommands,
                timelinePreview,
                teamResources);
        }
        finally
        {
            reader.Depth--;
        }
    }
}

internal static class OnlineMessagePackFormatterHelpers
{
    public static readonly TeamResourceSnapshot EmptyTeamResources = default;

    public static void Serialize<T>(ref MessagePackWriter writer, T value, MessagePackSerializerOptions options)
    {
        options.Resolver.GetFormatterWithVerify<T>().Serialize(ref writer, value, options);
    }

    public static T Deserialize<T>(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        return options.Resolver.GetFormatterWithVerify<T>().Deserialize(ref reader, options);
    }

    public static void SerializeNullable<T>(ref MessagePackWriter writer, T? value, MessagePackSerializerOptions options)
        where T : struct
    {
        options.Resolver.GetFormatterWithVerify<T?>().Serialize(ref writer, value, options);
    }

    public static T? DeserializeNullable<T>(ref MessagePackReader reader, MessagePackSerializerOptions options)
        where T : struct
    {
        return options.Resolver.GetFormatterWithVerify<T?>().Deserialize(ref reader, options);
    }

    public static void SerializeList<T>(ref MessagePackWriter writer, IReadOnlyList<T>? values, MessagePackSerializerOptions options)
    {
        if (values is null)
        {
            writer.WriteNil();
            return;
        }

        writer.WriteArrayHeader(values.Count);
        var formatter = options.Resolver.GetFormatterWithVerify<T>();
        for (var i = 0; i < values.Count; i++)
        {
            formatter.Serialize(ref writer, values[i], options);
        }
    }

    public static IReadOnlyList<T> DeserializeList<T>(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return Array.Empty<T>();
        }

        var count = reader.ReadArrayHeader();
        if (count == 0)
        {
            return Array.Empty<T>();
        }

        var formatter = options.Resolver.GetFormatterWithVerify<T>();
        var values = new T[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = formatter.Deserialize(ref reader, options);
        }

        return values;
    }

    public static void SerializeTeamResources(
        ref MessagePackWriter writer,
        TeamResourceSnapshot resources,
        MessagePackSerializerOptions options)
    {
        var count = 0;
        var hasHeroes = resources.TryGetValue(TeamSide.Heroes, out var heroes);
        if (hasHeroes)
        {
            count++;
        }

        var hasEnemies = resources.TryGetValue(TeamSide.Enemies, out var enemies);
        if (hasEnemies)
        {
            count++;
        }

        SerializeTeamResourcesCore(ref writer, hasHeroes, heroes, hasEnemies, enemies, options);
    }

    public static void SerializeTeamResources(
        ref MessagePackWriter writer,
        IReadOnlyDictionary<TeamSide, int>? resources,
        MessagePackSerializerOptions options)
    {
        if (resources is null)
        {
            writer.WriteNil();
            return;
        }

        var count = 0;
        var hasHeroes = resources.TryGetValue(TeamSide.Heroes, out var heroes);
        if (hasHeroes)
        {
            count++;
        }

        var hasEnemies = resources.TryGetValue(TeamSide.Enemies, out var enemies);
        if (hasEnemies)
        {
            count++;
        }

        SerializeTeamResourcesCore(ref writer, hasHeroes, heroes, hasEnemies, enemies, options);
    }

    private static void SerializeTeamResourcesCore(
        ref MessagePackWriter writer,
        bool hasHeroes,
        int heroes,
        bool hasEnemies,
        int enemies,
        MessagePackSerializerOptions options)
    {
        var count = (hasHeroes ? 1 : 0) + (hasEnemies ? 1 : 0);
        writer.WriteMapHeader(count);
        if (hasHeroes)
        {
            Serialize(ref writer, TeamSide.Heroes, options);
            writer.Write(heroes);
        }

        if (hasEnemies)
        {
            Serialize(ref writer, TeamSide.Enemies, options);
            writer.Write(enemies);
        }
    }

    public static TeamResourceSnapshot DeserializeTeamResources(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return EmptyTeamResources;
        }

        var count = reader.ReadMapHeader();
        if (count == 0)
        {
            return EmptyTeamResources;
        }

        var hasHeroes = false;
        var heroes = 0;
        var hasEnemies = false;
        var enemies = 0;
        for (var i = 0; i < count; i++)
        {
            var side = Deserialize<TeamSide>(ref reader, options);
            var value = reader.ReadInt32();
            switch (side)
            {
                case TeamSide.Heroes:
                    hasHeroes = true;
                    heroes = value;
                    break;
                case TeamSide.Enemies:
                    hasEnemies = true;
                    enemies = value;
                    break;
            }
        }

        return TeamResourceSnapshot.Create(hasHeroes, heroes, hasEnemies, enemies);
    }
}

[MessagePackObject(true)]
public readonly record struct VisibleBattleEvent(
    long ViewerSequence,
    ViewerEventCursor Cursor,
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
    CommandType? CommandType = null,
    TeamSide? Side = null,
    int? Row = null)
{
    [IgnoreMember]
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
}

[MessagePackObject]
[MessagePackFormatter(typeof(VisibleEventLogBatchFormatter))]
public readonly struct VisibleEventLogBatch
{
    private readonly IReadOnlyList<VisibleBattleEvent>? _source;
    private readonly int _startIndex;
    private readonly VisibleBattleEvent _singleEvent;

    [SerializationConstructor]
    public VisibleEventLogBatch(IReadOnlyList<VisibleBattleEvent> events)
    {
        _source = events;
        _startIndex = 0;
        _singleEvent = default;
        Count = events.Count;
    }

    private VisibleEventLogBatch(IReadOnlyList<VisibleBattleEvent> source, int startIndex, int count)
    {
        _source = source;
        _startIndex = startIndex;
        _singleEvent = default;
        Count = count;
    }

    private VisibleEventLogBatch(VisibleBattleEvent singleEvent)
    {
        _source = null;
        _startIndex = 0;
        _singleEvent = singleEvent;
        Count = 1;
    }

    [IgnoreMember]
    public int Count { get; }

    [IgnoreMember]
    public long LastViewerSequence => Count == 0 ? 0 : this[Count - 1].ViewerSequence;

    [IgnoreMember]
    public VisibleBattleEvent this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return _source is null ? _singleEvent : _source[_startIndex + index];
        }
    }

    [Key(0)]
    public IReadOnlyList<VisibleBattleEvent> Events
    {
        get
        {
            if (Count == 0)
            {
                return Array.Empty<VisibleBattleEvent>();
            }

            if (_source is not null && _startIndex == 0 && Count == _source.Count)
            {
                return _source;
            }

            var events = new List<VisibleBattleEvent>(Count);
            for (var i = 0; i < Count; i++)
            {
                events.Add(this[i]);
            }

            return events;
        }
    }

    public bool TryCopyTo(Span<VisibleBattleEvent> destination)
    {
        if (destination.Length < Count)
        {
            return false;
        }

        for (var i = 0; i < Count; i++)
        {
            destination[i] = this[i];
        }

        return true;
    }

    public Enumerator GetEnumerator() => new(this);

    public struct Enumerator
    {
        private readonly VisibleEventLogBatch _batch;
        private int _index;

        internal Enumerator(VisibleEventLogBatch batch)
        {
            _batch = batch;
            _index = -1;
            Current = default;
        }

        public VisibleBattleEvent Current { get; private set; }

        public bool MoveNext()
        {
            var nextIndex = _index + 1;
            if (nextIndex >= _batch.Count)
            {
                return false;
            }

            Current = _batch[nextIndex];
            _index = nextIndex;
            return true;
        }
    }

    public static VisibleEventLogBatch Empty { get; } = new(Array.Empty<VisibleBattleEvent>());

    public static VisibleEventLogBatch One(VisibleBattleEvent singleEvent) => new(singleEvent);

    public static VisibleEventLogBatch FromSource(IReadOnlyList<VisibleBattleEvent> source, int startIndex, int count)
    {
        return count == 0 ? Empty : new VisibleEventLogBatch(source, startIndex, count);
    }
}

public sealed class VisibleEventLogBatchFormatter : IMessagePackFormatter<VisibleEventLogBatch>
{
    public void Serialize(ref MessagePackWriter writer, VisibleEventLogBatch value, MessagePackSerializerOptions options)
    {
        writer.WriteArrayHeader(1);
        writer.WriteArrayHeader(value.Count);
        var eventFormatter = options.Resolver.GetFormatterWithVerify<VisibleBattleEvent>();
        for (var i = 0; i < value.Count; i++)
        {
            eventFormatter.Serialize(ref writer, value[i], options);
        }
    }

    public VisibleEventLogBatch Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return VisibleEventLogBatch.Empty;
        }

        options.Security.DepthStep(ref reader);
        try
        {
            var memberCount = reader.ReadArrayHeader();
            if (memberCount == 0)
            {
                return VisibleEventLogBatch.Empty;
            }

            var eventsFormatter = options.Resolver.GetFormatterWithVerify<IReadOnlyList<VisibleBattleEvent>>();
            var events = eventsFormatter.Deserialize(ref reader, options) ?? Array.Empty<VisibleBattleEvent>();
            for (var i = 1; i < memberCount; i++)
            {
                reader.Skip();
            }

            return new VisibleEventLogBatch(events);
        }
        finally
        {
            reader.Depth--;
        }
    }
}

[MessagePackObject(true)]
public readonly record struct SubmitCommandResponse(
    string BattleId,
    RequestId RequestId,
    SubmitCommandStatus Status,
    CommandId? ServerCommandId,
    VisibleEventLogBatch Events,
    OnlinePlayerView? PlayerView,
    string? Reason,
    bool FromIdempotencyCache = false,
    bool ProposalMismatch = false);

[MessagePackObject(true)]
public readonly record struct OnlineBattleUpdate(
    string BattleId,
    VisibleEventLogBatch Events,
    OnlinePlayerView PlayerView);

[MessagePackObject(true)]
public readonly record struct OnlineReconnectSnapshot(
    string BattleId,
    string Scope,
    ViewerStateCursor Cursor,
    VisibleEventLogBatch Events,
    OnlinePlayerView PlayerView);
