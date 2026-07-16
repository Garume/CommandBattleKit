using System.Globalization;

namespace CommandBattle.Kernel;

internal sealed class BattleReplayService
{
    private readonly IBattleRules _rules;
    private readonly BattleInitializer _initializer;
    private readonly BattleCommandExecutor _commands;
    private readonly BattleSnapshotFactory _snapshots;

    public BattleReplayService(
        IBattleRules rules,
        BattleInitializer initializer,
        BattleCommandExecutor commands,
        BattleSnapshotFactory snapshots)
    {
        _rules = rules;
        _initializer = initializer;
        _commands = commands;
        _snapshots = snapshots;
    }

    public ReplayPackage CreateReplayPackage(BattleSetup setup, BattleState state)
    {
        var finalSnapshot = _snapshots.CreateSnapshot(state);
        if (state.TryGetCachedReplayPackage(setup, _rules.RulesVersion, finalSnapshot, out var cached))
        {
            return cached;
        }

        var package = new ReplayPackage(
            BattleContractVersions.ReplaySchemaVersion,
            BattleContractVersions.KernelVersion,
            _rules.RulesVersion,
            BattleContractVersions.EventLogSchemaVersion,
            setup,
            SnapshotList<AcceptedCommandRecord>.From(state.CommandHistory),
            finalSnapshot,
            SnapshotList<BattleEvent>.From(state.EventLog));
        state.CacheReplayPackage(setup, _rules.RulesVersion, package);
        return package;
    }

    public ReplayPackageView CreateReplayPackageView(BattleSetup setup, BattleState state)
    {
        return new ReplayPackageView(
            BattleContractVersions.ReplaySchemaVersion,
            BattleContractVersions.KernelVersion,
            _rules.RulesVersion,
            BattleContractVersions.EventLogSchemaVersion,
            setup,
            state.CommandHistory,
            _snapshots.CreateSnapshotView(state),
            state.EventLog);
    }

    public ReplayResult Replay(ReplayPackage package)
    {
        if (package.ReplaySchemaVersion != BattleContractVersions.ReplaySchemaVersion)
        {
            throw new InvalidOperationException($"Unsupported replay schema '{package.ReplaySchemaVersion}'.");
        }

        if (package.KernelVersion != BattleContractVersions.KernelVersion)
        {
            throw new InvalidOperationException($"Unsupported kernel version '{package.KernelVersion}'.");
        }

        if (package.RulesVersion != _rules.RulesVersion)
        {
            throw new InvalidOperationException($"Replay rules version '{package.RulesVersion}' does not match current rules version '{_rules.RulesVersion}'.");
        }

        if (package.EventLogSchemaVersion != BattleContractVersions.EventLogSchemaVersion)
        {
            throw new InvalidOperationException($"Unsupported event log schema '{package.EventLogSchemaVersion}'.");
        }

        return ReplayCore(package.Setup, package.Commands, package.Commands.Count);
    }

    public ReplayResult Replay(BattleSetup setup, IReadOnlyList<AcceptedCommandRecord> commands)
    {
        return ReplayCore(setup, commands, commands.Count);
    }

    public ReplayResult Replay(BattleSetup setup, SnapshotList<AcceptedCommandRecord> commands)
    {
        return ReplayCore(setup, commands, commands.Count);
    }

    public ReplayResult ReplayTo(BattleSetup setup, IReadOnlyList<AcceptedCommandRecord> commands, int commandCount)
    {
        return ReplayCore(setup, commands, Math.Min(commandCount, commands.Count));
    }

    public ReplayResult ReplayTo(BattleSetup setup, SnapshotList<AcceptedCommandRecord> commands, int commandCount)
    {
        return ReplayCore(setup, commands, Math.Min(commandCount, commands.Count));
    }

    private ReplayResult ReplayCore(BattleSetup setup, IReadOnlyList<AcceptedCommandRecord> commands, int commandCount)
    {
        var replayState = _initializer.Initialize(setup);
        for (var i = 0; i < commandCount; i++)
        {
            var record = commands[i];
            if (replayState.Phase == BattlePhase.Completed)
            {
                break;
            }

            _commands.ApplyCommand(replayState, new CommandEnvelope(record.CommandId, record.ActorId, record.Intent));
        }

        return new ReplayResult(replayState, _snapshots.CreateSnapshot(replayState), replayState.EventLog);
    }

    private ReplayResult ReplayCore(BattleSetup setup, SnapshotList<AcceptedCommandRecord> commands, int commandCount)
    {
        var replayState = _initializer.Initialize(setup);
        for (var i = 0; i < commandCount; i++)
        {
            var record = commands[i];
            if (replayState.Phase == BattlePhase.Completed)
            {
                break;
            }

            _commands.ApplyCommand(replayState, new CommandEnvelope(record.CommandId, record.ActorId, record.Intent));
        }

        return new ReplayResult(replayState, _snapshots.CreateSnapshot(replayState), replayState.EventLog);
    }
}
