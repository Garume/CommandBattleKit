using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

[MessagePackFormatter(typeof(BattleSnapshotViewFormatter))]
public readonly record struct BattleSnapshotView(
    string SnapshotSchemaVersion,
    string KernelVersion,
    string RulesVersion,
    string BattleId,
    BattlePhase Phase,
    int TurnIndex,
    long StateVersion,
    long EventSequence,
    TeamSide? Winner,
    IReadOnlyList<ActorSnapshot> Actors,
    IReadOnlyList<ActorId> TurnOrder,
    TeamResourceSnapshot TeamResources,
    ulong StateFingerprint,
    IReadOnlyList<TeamRuleResourceState> RuleTeamResources)
{
    public bool TryFormatStateHash(Span<char> destination, out int charsWritten)
    {
        return StateFingerprint.TryFormat(destination, out charsWritten, "X16", null);
    }
}
