using System.Globalization;

namespace CommandBattle.Kernel;

public sealed class BattleEngine
{
    public const int StateHashCharLength = BattleStateHasher.StateHashCharLength;

    private readonly BattleInitializer _initializer;
    private readonly BattleCommandExecutor _commands;
    private readonly BattleViewFactory _views;
    private readonly BattleSnapshotFactory _snapshots;
    private readonly BattleStateHasher _hasher;
    private readonly BattleReplayService _replay;

    public BattleEngine(IBattleRules rules)
    {
        var events = new BattleEventSink();
        var resolver = new BattleEffectResolver(rules, events);

        _hasher = new BattleStateHasher();
        _initializer = new BattleInitializer(rules, resolver);
        _commands = new BattleCommandExecutor(rules, resolver, events);
        _views = new BattleViewFactory(rules);
        _snapshots = new BattleSnapshotFactory(rules, _hasher);
        _replay = new BattleReplayService(rules, _initializer, _commands, _snapshots);
    }

    public BattleState Initialize(BattleSetup setup) => _initializer.Initialize(setup);

    public PlayerView CreatePlayerView(BattleState state) => _views.CreatePlayerView(state);

    public IReadOnlyList<LegalCommand> GetLegalCommands(BattleState state) => _commands.GetLegalCommands(state);

    public CommandEnvelope ChooseAiCommand(BattleState state, CommandId commandId) => _commands.ChooseAiCommand(state, commandId);

    public ApplyCommandResult ApplyCommand(BattleState state, CommandEnvelope command) => _commands.ApplyCommand(state, command);

    public ApplyCommandResult ApplySimultaneousCommands(BattleState state, IReadOnlyList<CommandEnvelope> commands) => _commands.ApplySimultaneousCommands(state, commands);

    public BattleSnapshot CreateSnapshot(BattleState state) => _snapshots.CreateSnapshot(state);

    public BattleSnapshotView CreateSnapshotView(BattleState state) => _snapshots.CreateSnapshotView(state);

    public string ComputeStateHash(BattleState state) => _hasher.ComputeStateHash(state);

    public bool TryFormatStateHash(BattleState state, Span<char> destination, out int charsWritten) => _hasher.TryFormatStateHash(state, destination, out charsWritten);

    public ulong ComputeStateFingerprint(BattleState state) => _hasher.ComputeStateFingerprint(state);

    public ReplayPackage CreateReplayPackage(BattleSetup setup, BattleState state) => _replay.CreateReplayPackage(setup, state);

    public ReplayPackageView CreateReplayPackageView(BattleSetup setup, BattleState state) => _replay.CreateReplayPackageView(setup, state);

    public ReplayResult Replay(ReplayPackage package) => _replay.Replay(package);

    public ReplayResult Replay(BattleSetup setup, IReadOnlyList<AcceptedCommandRecord> commands) => _replay.Replay(setup, commands);

    public ReplayResult Replay(BattleSetup setup, SnapshotList<AcceptedCommandRecord> commands) => _replay.Replay(setup, commands);

    public ReplayResult ReplayTo(BattleSetup setup, IReadOnlyList<AcceptedCommandRecord> commands, int commandCount) => _replay.ReplayTo(setup, commands, commandCount);

    public ReplayResult ReplayTo(BattleSetup setup, SnapshotList<AcceptedCommandRecord> commands, int commandCount) => _replay.ReplayTo(setup, commands, commandCount);
}
