using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

[MessagePackFormatter(typeof(AcceptedCommandRecordFormatter))]
public readonly record struct AcceptedCommandRecord(
    CommandId CommandId,
    ActorId ActorId,
    CommandIntent Intent,
    long AcceptedAtStateVersion);
