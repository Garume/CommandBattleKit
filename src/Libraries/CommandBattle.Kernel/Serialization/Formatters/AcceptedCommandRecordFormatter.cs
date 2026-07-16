using MessagePack;
using MessagePack.Formatters;

namespace CommandBattle.Kernel;

public sealed class AcceptedCommandRecordFormatter : IMessagePackFormatter<AcceptedCommandRecord>
{
    public void Serialize(ref MessagePackWriter writer, AcceptedCommandRecord value, MessagePackSerializerOptions options)
    {
        writer.WriteArrayHeader(4);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.CommandId, options);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.ActorId, options);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.Intent, options);
        writer.Write(value.AcceptedAtStateVersion);
    }

    public AcceptedCommandRecord Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return default;
        }

        options.Security.DepthStep(ref reader);
        try
        {
            var count = reader.ReadArrayHeader();
            var commandId = count > 0 ? KernelMessagePackFormatterHelpers.Deserialize<CommandId>(ref reader, options) : default;
            var actorId = count > 1 ? KernelMessagePackFormatterHelpers.Deserialize<ActorId>(ref reader, options) : default;
            var intent = count > 2 ? KernelMessagePackFormatterHelpers.Deserialize<CommandIntent>(ref reader, options) : default;
            var acceptedAtStateVersion = count > 3 ? reader.ReadInt64() : 0;
            for (var i = 4; i < count; i++)
            {
                reader.Skip();
            }

            return new AcceptedCommandRecord(commandId, actorId, intent, acceptedAtStateVersion);
        }
        finally
        {
            reader.Depth--;
        }
    }
}
