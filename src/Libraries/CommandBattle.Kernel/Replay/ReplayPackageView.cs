using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

[MessagePackFormatter(typeof(ReplayPackageViewFormatter))]
public readonly record struct ReplayPackageView(
    string ReplaySchemaVersion,
    string KernelVersion,
    string RulesVersion,
    string EventLogSchemaVersion,
    BattleSetup Setup,
    IReadOnlyList<AcceptedCommandRecord> Commands,
    BattleSnapshotView FinalSnapshot,
    IReadOnlyList<BattleEvent> EventLog);
