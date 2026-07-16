using MessagePack;
using MessagePack.Formatters;

namespace CommandBattle.Kernel;

public sealed class StatusDefinitionFormatter : IMessagePackFormatter<StatusDefinition?>
{
    public void Serialize(ref MessagePackWriter writer, StatusDefinition? value, MessagePackSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNil();
            return;
        }

        writer.WriteArrayHeader(5);
        writer.Write(value.StatusId);
        writer.Write(value.Name);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.Kind, options);
        writer.Write(value.Potency);
        writer.Write(value.DurationTurns);
    }

    public StatusDefinition? Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return new StatusDefinition(string.Empty, string.Empty, default, 0, 0);
        }

        options.Security.DepthStep(ref reader);
        try
        {
            var count = reader.ReadArrayHeader();
            var statusId = count > 0 ? reader.ReadString() ?? string.Empty : string.Empty;
            var name = count > 1 ? reader.ReadString() ?? string.Empty : string.Empty;
            var kind = count > 2 ? KernelMessagePackFormatterHelpers.Deserialize<StatusKind>(ref reader, options) : default;
            var potency = count > 3 ? reader.ReadInt32() : 0;
            var durationTurns = count > 4 ? reader.ReadInt32() : 0;
            for (var i = 5; i < count; i++)
            {
                reader.Skip();
            }

            return new StatusDefinition(statusId, name, kind, potency, durationTurns);
        }
        finally
        {
            reader.Depth--;
        }
    }
}
