using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly record struct ReplayPackage(
    string ReplaySchemaVersion,
    string KernelVersion,
    string RulesVersion,
    string EventLogSchemaVersion,
    BattleSetup Setup,
    SnapshotList<AcceptedCommandRecord> Commands,
    BattleSnapshot FinalSnapshot,
    SnapshotList<BattleEvent> EventLog);
