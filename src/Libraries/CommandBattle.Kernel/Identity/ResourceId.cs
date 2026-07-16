using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

[MessagePackObject(true)]
public readonly record struct ResourceId(string Value)
{
    public override string ToString() => Value;

    public bool TryFormat(Span<char> destination, out int charsWritten)
    {
        var value = Value ?? string.Empty;
        if (value.AsSpan().TryCopyTo(destination))
        {
            charsWritten = value.Length;
            return true;
        }

        charsWritten = 0;
        return false;
    }
}
