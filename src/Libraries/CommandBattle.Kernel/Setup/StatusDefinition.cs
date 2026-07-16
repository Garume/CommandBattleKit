using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

[MessagePackFormatter(typeof(StatusDefinitionFormatter))]
public sealed record StatusDefinition(
    string StatusId,
    string Name,
    StatusKind Kind,
    int Potency,
    int DurationTurns);
