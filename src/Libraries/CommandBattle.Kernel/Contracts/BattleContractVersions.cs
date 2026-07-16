using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public static class BattleContractVersions
{
    public const string SnapshotSchemaVersion = "battle-snapshot.v1";
    public const string ReplaySchemaVersion = "battle-replay.v1";
    public const string EventLogSchemaVersion = "battle-event-log.v1";
    public const string KernelVersion = "command-battle-kernel.v1";
}
