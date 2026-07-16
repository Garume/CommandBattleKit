using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly record struct RejectedCommandRecord(
    CommandId CommandId,
    ActorId ActorId,
    CommandIntent Intent,
    long RejectedAtStateVersion,
    string Reason);
