using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly record struct BattleSnapshot(
    string SnapshotSchemaVersion,
    string KernelVersion,
    string RulesVersion,
    string BattleId,
    BattlePhase Phase,
    int TurnIndex,
    long StateVersion,
    long EventSequence,
    TeamSide? Winner,
    ActorSnapshotList Actors,
    ActorIdSnapshotList TurnOrder,
    TeamResourceSnapshot TeamResources,
    ulong StateFingerprint,
    SnapshotList<TeamRuleResourceState> RuleTeamResources = default)
{
    internal bool UsesHeapStorage => Actors.HasOverflow || TurnOrder.HasOverflow || RuleTeamResources.HasOverflow;

    public string StateHash => StateFingerprint.ToString("X16", CultureInfo.InvariantCulture);

    public bool TryFormatStateHash(Span<char> destination, out int charsWritten)
    {
        return StateFingerprint.TryFormat(destination, out charsWritten, "X16", CultureInfo.InvariantCulture);
    }
}
