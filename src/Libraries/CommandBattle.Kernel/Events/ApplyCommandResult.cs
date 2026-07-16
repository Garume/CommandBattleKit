using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly record struct ApplyCommandResult(
    bool Accepted,
    BattleState State,
    EventLogBatch Events,
    string? RejectionReason);
