using MessagePack;
using MessagePack.Formatters;

namespace CommandBattle.Kernel;

public sealed class ReplayPackageViewFormatter : IMessagePackFormatter<ReplayPackageView>
{
    public void Serialize(ref MessagePackWriter writer, ReplayPackageView value, MessagePackSerializerOptions options)
    {
        writer.WriteArrayHeader(8);
        writer.Write(value.ReplaySchemaVersion);
        writer.Write(value.KernelVersion);
        writer.Write(value.RulesVersion);
        writer.Write(value.EventLogSchemaVersion);
        KernelMessagePackFormatterHelpers.SerializeReference(ref writer, value.Setup, options);
        KernelMessagePackFormatterHelpers.SerializeList(ref writer, value.Commands, options);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.FinalSnapshot, options);
        KernelMessagePackFormatterHelpers.SerializeList(ref writer, value.EventLog, options);
    }

    public ReplayPackageView Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return default;
        }

        options.Security.DepthStep(ref reader);
        try
        {
            var count = reader.ReadArrayHeader();
            var replaySchemaVersion = count > 0 ? reader.ReadString() ?? string.Empty : string.Empty;
            var kernelVersion = count > 1 ? reader.ReadString() ?? string.Empty : string.Empty;
            var rulesVersion = count > 2 ? reader.ReadString() ?? string.Empty : string.Empty;
            var eventLogSchemaVersion = count > 3 ? reader.ReadString() ?? string.Empty : string.Empty;
            var setup = count > 4 ? KernelMessagePackFormatterHelpers.DeserializeReference<BattleSetup>(ref reader, options) ?? new BattleSetup(string.Empty, Array.Empty<ActorSetup>()) : new BattleSetup(string.Empty, Array.Empty<ActorSetup>());
            var commands = count > 5 ? KernelMessagePackFormatterHelpers.DeserializeList<AcceptedCommandRecord>(ref reader, options) : Array.Empty<AcceptedCommandRecord>();
            var finalSnapshot = count > 6 ? KernelMessagePackFormatterHelpers.Deserialize<BattleSnapshotView>(ref reader, options) : default;
            var eventLog = count > 7 ? KernelMessagePackFormatterHelpers.DeserializeList<BattleEvent>(ref reader, options) : Array.Empty<BattleEvent>();
            for (var i = 8; i < count; i++)
            {
                reader.Skip();
            }

            return new ReplayPackageView(replaySchemaVersion, kernelVersion, rulesVersion, eventLogSchemaVersion, setup, commands, finalSnapshot, eventLog);
        }
        finally
        {
            reader.Depth--;
        }
    }
}
