using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public struct StatusState
{
    private readonly StatusDefinition? _definition;
    private int _remainingTurns;

    public StatusState(StatusDefinition definition)
    {
        _definition = definition;
        _remainingTurns = definition.DurationTurns;
    }

    public readonly string StatusId => _definition?.StatusId ?? string.Empty;
    public readonly string Name => _definition?.Name ?? string.Empty;
    public readonly StatusKind Kind => _definition?.Kind ?? default;
    public readonly int Potency => _definition?.Potency ?? 0;
    public int RemainingTurns
    {
        readonly get => _remainingTurns;
        internal set => _remainingTurns = value;
    }
}
