using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public sealed record ReplayResult(
    BattleState FinalState,
    BattleSnapshot FinalSnapshot,
    IReadOnlyList<BattleEvent> EventLog);
