using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

[MessagePackObject(true)]
public readonly record struct ResourceState(
    ResourceId ResourceId,
    int Current,
    int Max)
{
    public bool HasMax => Max > 0;
}
