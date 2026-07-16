using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

[MessagePackObject(true)]
public readonly record struct StatusView(
    string StatusId,
    string Name,
    StatusKind Kind,
    int Potency,
    int RemainingTurns);
