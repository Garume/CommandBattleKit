using MessagePack;
using MessagePack.Formatters;

namespace CommandBattle.Kernel;

public sealed class BattleSetupFormatter : IMessagePackFormatter<BattleSetup?>
{
    public void Serialize(ref MessagePackWriter writer, BattleSetup? value, MessagePackSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNil();
            return;
        }

        writer.WriteArrayHeader(4);
        writer.Write(value.BattleId);
        KernelMessagePackFormatterHelpers.SerializeList(ref writer, value.Actors, options);
        KernelMessagePackFormatterHelpers.SerializeTeamResources(ref writer, value.InitialTeamResources, options);
        KernelMessagePackFormatterHelpers.SerializeList(ref writer, value.InitialRuleTeamResources, options);
    }

    public BattleSetup? Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return new BattleSetup(string.Empty, Array.Empty<ActorSetup>());
        }

        options.Security.DepthStep(ref reader);
        try
        {
            var count = reader.ReadArrayHeader();
            var battleId = count > 0 ? reader.ReadString() ?? string.Empty : string.Empty;
            var actors = count > 1 ? KernelMessagePackFormatterHelpers.DeserializeList<ActorSetup>(ref reader, options) : Array.Empty<ActorSetup>();
            IReadOnlyDictionary<TeamSide, int>? resources = count > 2
                ? KernelMessagePackFormatterHelpers.DeserializeTeamResources(ref reader, options)
                : null;
            var ruleTeamResources = count > 3
                ? KernelMessagePackFormatterHelpers.DeserializeList<TeamRuleResourceState>(ref reader, options)
                : Array.Empty<TeamRuleResourceState>();
            for (var i = 4; i < count; i++)
            {
                reader.Skip();
            }

            return new BattleSetup(battleId, actors, resources, ruleTeamResources);
        }
        finally
        {
            reader.Depth--;
        }
    }
}
