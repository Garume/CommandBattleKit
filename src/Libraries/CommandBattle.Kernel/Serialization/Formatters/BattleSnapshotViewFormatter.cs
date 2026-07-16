using MessagePack;
using MessagePack.Formatters;

namespace CommandBattle.Kernel;

public sealed class BattleSnapshotViewFormatter : IMessagePackFormatter<BattleSnapshotView>
{
    public void Serialize(ref MessagePackWriter writer, BattleSnapshotView value, MessagePackSerializerOptions options)
    {
        writer.WriteArrayHeader(14);
        writer.Write(value.SnapshotSchemaVersion);
        writer.Write(value.KernelVersion);
        writer.Write(value.RulesVersion);
        writer.Write(value.BattleId);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.Phase, options);
        writer.Write(value.TurnIndex);
        writer.Write(value.StateVersion);
        writer.Write(value.EventSequence);
        KernelMessagePackFormatterHelpers.SerializeNullable(ref writer, value.Winner, options);
        KernelMessagePackFormatterHelpers.SerializeList(ref writer, value.Actors, options);
        KernelMessagePackFormatterHelpers.SerializeList(ref writer, value.TurnOrder, options);
        KernelMessagePackFormatterHelpers.SerializeTeamResources(ref writer, value.TeamResources, options);
        writer.Write(value.StateFingerprint);
        KernelMessagePackFormatterHelpers.SerializeList(ref writer, value.RuleTeamResources, options);
    }

    public BattleSnapshotView Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return default;
        }

        options.Security.DepthStep(ref reader);
        try
        {
            var count = reader.ReadArrayHeader();
            var snapshotSchemaVersion = count > 0 ? reader.ReadString() ?? string.Empty : string.Empty;
            var kernelVersion = count > 1 ? reader.ReadString() ?? string.Empty : string.Empty;
            var rulesVersion = count > 2 ? reader.ReadString() ?? string.Empty : string.Empty;
            var battleId = count > 3 ? reader.ReadString() ?? string.Empty : string.Empty;
            var phase = count > 4 ? KernelMessagePackFormatterHelpers.Deserialize<BattlePhase>(ref reader, options) : default;
            var turnIndex = count > 5 ? reader.ReadInt32() : 0;
            var stateVersion = count > 6 ? reader.ReadInt64() : 0;
            var eventSequence = count > 7 ? reader.ReadInt64() : 0;
            var winner = count > 8 ? KernelMessagePackFormatterHelpers.DeserializeNullable<TeamSide>(ref reader, options) : null;
            var actors = count > 9 ? KernelMessagePackFormatterHelpers.DeserializeList<ActorSnapshot>(ref reader, options) : Array.Empty<ActorSnapshot>();
            var turnOrder = count > 10 ? KernelMessagePackFormatterHelpers.DeserializeList<ActorId>(ref reader, options) : Array.Empty<ActorId>();
            var teamResources = count > 11 ? KernelMessagePackFormatterHelpers.DeserializeTeamResources(ref reader, options) : KernelMessagePackFormatterHelpers.EmptyTeamResources;
            var stateFingerprint = count > 12 ? reader.ReadUInt64() : 0;
            var ruleTeamResources = count > 13
                ? KernelMessagePackFormatterHelpers.DeserializeList<TeamRuleResourceState>(ref reader, options)
                : Array.Empty<TeamRuleResourceState>();
            for (var i = 14; i < count; i++)
            {
                reader.Skip();
            }

            return new BattleSnapshotView(
                snapshotSchemaVersion,
                kernelVersion,
                rulesVersion,
                battleId,
                phase,
                turnIndex,
                stateVersion,
                eventSequence,
                winner,
                actors,
                turnOrder,
                teamResources,
                stateFingerprint,
                ruleTeamResources);
        }
        finally
        {
            reader.Depth--;
        }
    }
}
