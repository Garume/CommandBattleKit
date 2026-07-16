using System.Text.Json;
using System.Text.Json.Serialization;
using CommandBattle.Kernel;

namespace CommandBattle.Online;

public interface IOnlineRulesRegistry
{
    bool TryCreateRules(string rulesetId, out IBattleRules rules);
}

public sealed class DelegateOnlineRulesRegistry : IOnlineRulesRegistry
{
    private readonly Func<string, IBattleRules?> _factory;

    public DelegateOnlineRulesRegistry(Func<string, IBattleRules?> factory)
    {
        _factory = factory;
    }

    public bool TryCreateRules(string rulesetId, out IBattleRules rules)
    {
        rules = _factory(rulesetId)!;
        return rules is not null;
    }
}

public sealed class FileBackedOnlineBattleRepository : IOnlineBattleRepository
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private readonly string _directoryPath;
    private readonly IOnlineRulesRegistry _rulesRegistry;
    private readonly Dictionary<string, OnlineBattleSession> _cache = new(StringComparer.Ordinal);

    public FileBackedOnlineBattleRepository(string directoryPath, IOnlineRulesRegistry rulesRegistry)
    {
        _directoryPath = directoryPath;
        _rulesRegistry = rulesRegistry;
        Directory.CreateDirectory(_directoryPath);
    }

    public void Add(OnlineBattleSession session)
    {
        _cache[session.BattleId] = session;
        Save(session);
    }

    public void Save(OnlineBattleSession session)
    {
        _cache[session.BattleId] = session;
        var record = DurableOnlineBattleSession.FromSession(session);
        var path = GetBattlePath(session.BattleId);
        WriteJsonAtomically(path, record);
    }

    public bool TryGet(string battleId, out OnlineBattleSession session)
    {
        if (_cache.TryGetValue(battleId, out session!))
        {
            return true;
        }

        var path = GetBattlePath(battleId);
        if (!File.Exists(path))
        {
            session = default!;
            return false;
        }

        using var stream = File.OpenRead(path);
        var record = JsonSerializer.Deserialize<DurableOnlineBattleSession>(stream, JsonOptions)
            ?? throw new InvalidOperationException($"Battle persistence file '{path}' is empty.");
        session = Restore(record);
        _cache[battleId] = session;
        return true;
    }

    private OnlineBattleSession Restore(DurableOnlineBattleSession record)
    {
        if (!_rulesRegistry.TryCreateRules(record.RulesetId, out var rules))
        {
            throw new InvalidOperationException($"Ruleset '{record.RulesetId}' is not registered.");
        }

        var engine = new BattleEngine(rules);
        var state = engine.Initialize(record.Setup);
        var acceptedCommands = SortAcceptedCommandsForReplay(record.AcceptedCommands);
        for (var i = 0; i < acceptedCommands.Count; i++)
        {
            var command = acceptedCommands[i];
            if (state.Phase == BattlePhase.Completed)
            {
                break;
            }

            var result = engine.ApplyCommand(state, new CommandEnvelope(command.CommandId, command.ActorId, command.Intent));
            if (!result.Accepted)
            {
                throw new InvalidOperationException($"Persisted command '{command.CommandId}' failed to replay: {result.RejectionReason}");
            }
        }

        var session = new OnlineBattleSession(
            record.BattleId,
            record.RulesetId,
            record.RulesVersion,
            record.Setup,
            rules,
            engine,
            state,
            CopyPlayerSides(record.PlayerSides));

        session.NextCommandSequence = record.NextCommandSequence;
        foreach (var item in record.LastClientSequences)
        {
            session.LastClientSequence[new PlayerId(item.PlayerId)] = item.Sequence;
        }

        foreach (var item in record.ViewerEventSequences)
        {
            session.ViewerEventSequences[new PlayerId(item.PlayerId)] = item.Sequence;
        }

        foreach (var item in record.ViewerEventLogs)
        {
            session.ViewerEventLogs[new PlayerId(item.PlayerId)] = CopyVisibleEventsToMutableList(item.Events);
        }

        return session;
    }

    private string GetBattlePath(string battleId)
    {
        return Path.Combine(_directoryPath, $"{SanitizeFileName(battleId)}.battle.json");
    }

    private static string SanitizeFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Create(
            value.Length,
            (value, invalid),
            static (destination, state) =>
            {
                var (source, invalidChars) = state;
                for (var i = 0; i < source.Length; i++)
                {
                    var ch = source[i];
                    destination[i] = Array.IndexOf(invalidChars, ch) >= 0 ? '_' : ch;
                }
            });
    }

    private static IReadOnlyList<AcceptedCommandRecord> SortAcceptedCommandsForReplay(IReadOnlyList<AcceptedCommandRecord> commands)
    {
        if (commands.Count <= 1)
        {
            return commands;
        }

        var sorted = new AcceptedCommandRecord[commands.Count];
        for (var i = 0; i < commands.Count; i++)
        {
            sorted[i] = commands[i];
        }

        Array.Sort(sorted, static (left, right) =>
        {
            var stateVersion = left.AcceptedAtStateVersion.CompareTo(right.AcceptedAtStateVersion);
            return stateVersion != 0
                ? stateVersion
                : StringComparer.Ordinal.Compare(left.CommandId.Value, right.CommandId.Value);
        });
        return sorted;
    }

    private static Dictionary<PlayerId, TeamSide> CopyPlayerSides(IReadOnlyList<DurablePlayerSide> playerSides)
    {
        var result = new Dictionary<PlayerId, TeamSide>(playerSides.Count);
        for (var i = 0; i < playerSides.Count; i++)
        {
            var item = playerSides[i];
            result[new PlayerId(item.PlayerId)] = item.Side;
        }

        return result;
    }

    private static List<VisibleBattleEvent> CopyVisibleEventsToMutableList(IReadOnlyList<VisibleBattleEvent> source)
    {
        var result = new List<VisibleBattleEvent>(source.Count);
        for (var i = 0; i < source.Count; i++)
        {
            result.Add(source[i]);
        }

        return result;
    }

    internal static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    internal static void WriteJsonAtomically<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tempPath = $"{path}.{Guid.NewGuid():N}.tmp";
        using (var stream = File.Create(tempPath))
        {
            JsonSerializer.Serialize(stream, value, JsonOptions);
        }

        if (File.Exists(path))
        {
            File.Delete(path);
        }

        File.Move(tempPath, path);
    }
}

public sealed class FileBackedIdempotencyStore : IIdempotencyStore
{
    private static readonly JsonSerializerOptions JsonOptions = FileBackedOnlineBattleRepository.CreateJsonOptions();
    private readonly string _path;
    private readonly object _syncRoot = new();
    private readonly Dictionary<IdempotencyKey, DurableIdempotencyEntry> _entries = new();

    public FileBackedIdempotencyStore(string path)
    {
        _path = path;
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        if (!File.Exists(_path))
        {
            return;
        }

        using var stream = File.OpenRead(_path);
        var entries = JsonSerializer.Deserialize<List<DurableIdempotencyEntry>>(stream, JsonOptions) ?? new List<DurableIdempotencyEntry>();
        foreach (var entry in entries)
        {
            _entries[new IdempotencyKey(entry.BattleId, new PlayerId(entry.PlayerId), new RequestId(entry.RequestId))] = entry;
        }
    }

    public bool TryGet(
        IdempotencyKey key,
        ulong payloadFingerprint,
        out SubmitCommandResponse response,
        out bool proposalMismatch)
    {
        lock (_syncRoot)
        {
            if (_entries.TryGetValue(key, out var entry))
            {
                response = entry.Response;
                proposalMismatch = entry.PayloadFingerprint != payloadFingerprint;
                return true;
            }
        }

        response = default!;
        proposalMismatch = false;
        return false;
    }

    public void Save(IdempotencyKey key, ulong payloadFingerprint, SubmitCommandResponse response)
    {
        lock (_syncRoot)
        {
            _entries[key] = new DurableIdempotencyEntry(
                key.BattleId,
                key.PlayerId.Value,
                key.RequestId.Value,
                payloadFingerprint,
                response);
            Persist();
        }
    }

    private void Persist()
    {
        var entries = new DurableIdempotencyEntry[_entries.Count];
        var index = 0;
        foreach (var entry in _entries.Values)
        {
            entries[index++] = entry;
        }

        Array.Sort(entries, static (left, right) =>
        {
            var battle = StringComparer.Ordinal.Compare(left.BattleId, right.BattleId);
            if (battle != 0)
            {
                return battle;
            }

            var player = StringComparer.Ordinal.Compare(left.PlayerId, right.PlayerId);
            return player != 0
                ? player
                : StringComparer.Ordinal.Compare(left.RequestId, right.RequestId);
        });
        FileBackedOnlineBattleRepository.WriteJsonAtomically(_path, entries);
    }
}

public sealed record DurableOnlineBattleSession(
    string BattleId,
    string RulesetId,
    string RulesVersion,
    BattleSetup Setup,
    IReadOnlyList<DurablePlayerSide> PlayerSides,
    IReadOnlyList<AcceptedCommandRecord> AcceptedCommands,
    IReadOnlyList<DurablePlayerSequence> LastClientSequences,
    IReadOnlyList<DurablePlayerSequence> ViewerEventSequences,
    IReadOnlyList<DurableViewerEventLog> ViewerEventLogs,
    long NextCommandSequence)
{
    public static DurableOnlineBattleSession FromSession(OnlineBattleSession session)
    {
        return new DurableOnlineBattleSession(
            session.BattleId,
            session.RulesetId,
            session.RulesVersion,
            session.Setup,
            CopyPlayerSides(session.PlayerSides),
            CopyAcceptedCommands(session.State.CommandHistory),
            CopyPlayerSequences(session.LastClientSequence),
            CopyPlayerSequences(session.ViewerEventSequences),
            CopyViewerEventLogs(session.ViewerEventLogs),
            session.NextCommandSequence);
    }

    private static DurablePlayerSide[] CopyPlayerSides(IReadOnlyDictionary<PlayerId, TeamSide> source)
    {
        var result = new DurablePlayerSide[source.Count];
        var index = 0;
        foreach (var pair in source)
        {
            result[index++] = new DurablePlayerSide(pair.Key.Value, pair.Value);
        }

        Array.Sort(result, static (left, right) => StringComparer.Ordinal.Compare(left.PlayerId, right.PlayerId));
        return result;
    }

    private static AcceptedCommandRecord[] CopyAcceptedCommands(IReadOnlyList<AcceptedCommandRecord> source)
    {
        if (source.Count == 0)
        {
            return Array.Empty<AcceptedCommandRecord>();
        }

        var result = new AcceptedCommandRecord[source.Count];
        for (var i = 0; i < source.Count; i++)
        {
            result[i] = source[i];
        }

        return result;
    }

    private static DurablePlayerSequence[] CopyPlayerSequences(IReadOnlyDictionary<PlayerId, long> source)
    {
        var result = new DurablePlayerSequence[source.Count];
        var index = 0;
        foreach (var pair in source)
        {
            result[index++] = new DurablePlayerSequence(pair.Key.Value, pair.Value);
        }

        Array.Sort(result, static (left, right) => StringComparer.Ordinal.Compare(left.PlayerId, right.PlayerId));
        return result;
    }

    private static DurableViewerEventLog[] CopyViewerEventLogs(IReadOnlyDictionary<PlayerId, List<VisibleBattleEvent>> source)
    {
        var result = new DurableViewerEventLog[source.Count];
        var index = 0;
        foreach (var pair in source)
        {
            result[index++] = new DurableViewerEventLog(pair.Key.Value, CopyVisibleEvents(pair.Value));
        }

        Array.Sort(result, static (left, right) => StringComparer.Ordinal.Compare(left.PlayerId, right.PlayerId));
        return result;
    }

    private static VisibleBattleEvent[] CopyVisibleEvents(IReadOnlyList<VisibleBattleEvent> source)
    {
        if (source.Count == 0)
        {
            return Array.Empty<VisibleBattleEvent>();
        }

        var result = new VisibleBattleEvent[source.Count];
        for (var i = 0; i < source.Count; i++)
        {
            result[i] = source[i];
        }

        return result;
    }
}

public sealed record DurablePlayerSide(string PlayerId, TeamSide Side);

public sealed record DurablePlayerSequence(string PlayerId, long Sequence);

public sealed record DurableViewerEventLog(string PlayerId, IReadOnlyList<VisibleBattleEvent> Events);

public sealed record DurableIdempotencyEntry(
    string BattleId,
    string PlayerId,
    string RequestId,
    ulong PayloadFingerprint,
    SubmitCommandResponse Response);
