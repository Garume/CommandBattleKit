using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

[MessagePackObject(true)]
public readonly record struct CommandId
{
    private readonly string? _value;

    public CommandId(string value)
    {
        _value = value;
        NumericValue = 0;
    }

    public CommandId(long numericValue)
    {
        _value = null;
        NumericValue = numericValue;
    }

    [JsonConstructor]
    [SerializationConstructor]
    public CommandId(string value, long numericValue, bool isNumeric)
    {
        _value = isNumeric ? null : value;
        NumericValue = numericValue;
    }

    public string Value => _value ?? string.Empty;
    public long NumericValue { get; }
    public bool IsNumeric => _value is null;

    public override string ToString() => IsNumeric ? NumericValue.ToString() : Value;

    public bool TryFormat(Span<char> destination, out int charsWritten)
    {
        if (IsNumeric)
        {
            return NumericValue.TryFormat(destination, out charsWritten, provider: CultureInfo.InvariantCulture);
        }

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
