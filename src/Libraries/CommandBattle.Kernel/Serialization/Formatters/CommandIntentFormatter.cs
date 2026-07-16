using MessagePack;
using MessagePack.Formatters;

namespace CommandBattle.Kernel;

public sealed class CommandIntentFormatter : IMessagePackFormatter<CommandIntent>
{
    public void Serialize(ref MessagePackWriter writer, CommandIntent value, MessagePackSerializerOptions options)
    {
        writer.WriteArrayHeader(4);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.Type, options);
        KernelMessagePackFormatterHelpers.SerializeNullable(ref writer, value.SkillId, options);
        KernelMessagePackFormatterHelpers.SerializeNullable(ref writer, value.TargetActorId, options);
        KernelMessagePackFormatterHelpers.SerializeNullable(ref writer, value.SecondaryActorId, options);
    }

    public CommandIntent Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return default;
        }

        options.Security.DepthStep(ref reader);
        try
        {
            var count = reader.ReadArrayHeader();
            var type = count > 0 ? KernelMessagePackFormatterHelpers.Deserialize<CommandType>(ref reader, options) : default;
            var skillId = count > 1 ? KernelMessagePackFormatterHelpers.DeserializeNullable<SkillId>(ref reader, options) : null;
            var targetActorId = count > 2 ? KernelMessagePackFormatterHelpers.DeserializeNullable<ActorId>(ref reader, options) : null;
            var secondaryActorId = count > 3 ? KernelMessagePackFormatterHelpers.DeserializeNullable<ActorId>(ref reader, options) : null;
            for (var i = 4; i < count; i++)
            {
                reader.Skip();
            }

            return new CommandIntent(type, skillId, targetActorId, secondaryActorId);
        }
        finally
        {
            reader.Depth--;
        }
    }
}
