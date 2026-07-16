using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly struct BattleStateBufferProfile
{
    public const int DefaultStatusCapacity = 4;
    public const int DefaultCommandHistoryCapacity = 64;
    public const int DefaultEventLogCapacity = 256;
    public const int DefaultRejectedCommandCapacity = 1;
    public const int DefaultLegalCommandCapacity = 32;

    public BattleStateBufferProfile(
        int statusCapacity,
        int commandHistoryCapacity,
        int eventLogCapacity,
        int rejectedCommandCapacity,
        int legalCommandCapacity)
    {
        StatusCapacity = Math.Max(0, statusCapacity);
        CommandHistoryCapacity = Math.Max(0, commandHistoryCapacity);
        EventLogCapacity = Math.Max(0, eventLogCapacity);
        RejectedCommandCapacity = Math.Max(1, rejectedCommandCapacity);
        LegalCommandCapacity = Math.Max(0, legalCommandCapacity);
    }

    public int StatusCapacity { get; }
    public int CommandHistoryCapacity { get; }
    public int EventLogCapacity { get; }
    public int RejectedCommandCapacity { get; }
    public int LegalCommandCapacity { get; }

    public static BattleStateBufferProfile Default { get; } = new(
        DefaultStatusCapacity,
        DefaultCommandHistoryCapacity,
        DefaultEventLogCapacity,
        DefaultRejectedCommandCapacity,
        DefaultLegalCommandCapacity);
}
