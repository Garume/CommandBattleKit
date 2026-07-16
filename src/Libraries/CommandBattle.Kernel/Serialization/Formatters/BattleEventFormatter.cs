using MessagePack;
using MessagePack.Formatters;

namespace CommandBattle.Kernel;

public sealed class BattleEventFormatter : IMessagePackFormatter<BattleEvent>
{
    public void Serialize(ref MessagePackWriter writer, BattleEvent value, MessagePackSerializerOptions options)
    {
        writer.WriteArrayHeader(15);
        writer.Write(value.Sequence);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.Type, options);
        writer.Write(value.MessageOverride);
        KernelMessagePackFormatterHelpers.SerializeNullable(ref writer, value.ActorId, options);
        KernelMessagePackFormatterHelpers.SerializeNullable(ref writer, value.TargetActorId, options);
        KernelMessagePackFormatterHelpers.SerializeNullable(ref writer, value.Amount, options);
        writer.Write(value.SchemaVersion);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.MessageKind, options);
        writer.Write(value.ActorName);
        writer.Write(value.TargetName);
        writer.Write(value.SkillName);
        writer.Write(value.StatusName);
        KernelMessagePackFormatterHelpers.SerializeNullable(ref writer, value.CommandType, options);
        KernelMessagePackFormatterHelpers.SerializeNullable(ref writer, value.Side, options);
        KernelMessagePackFormatterHelpers.SerializeNullable(ref writer, value.Row, options);
    }

    public BattleEvent Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return default;
        }

        options.Security.DepthStep(ref reader);
        try
        {
            var count = reader.ReadArrayHeader();
            var sequence = count > 0 ? reader.ReadInt64() : 0;
            var type = count > 1 ? KernelMessagePackFormatterHelpers.Deserialize<BattleEventType>(ref reader, options) : default;
            var messageOverride = count > 2 ? reader.ReadString() : null;
            var actorId = count > 3 ? KernelMessagePackFormatterHelpers.DeserializeNullable<ActorId>(ref reader, options) : null;
            var targetActorId = count > 4 ? KernelMessagePackFormatterHelpers.DeserializeNullable<ActorId>(ref reader, options) : null;
            var amount = count > 5 ? KernelMessagePackFormatterHelpers.DeserializeNullable<int>(ref reader, options) : null;
            if (count > 6)
            {
                reader.ReadString();
            }

            var messageKind = count > 7 ? KernelMessagePackFormatterHelpers.Deserialize<BattleEventMessageKind>(ref reader, options) : default;
            var actorName = count > 8 ? reader.ReadString() : null;
            var targetName = count > 9 ? reader.ReadString() : null;
            var skillName = count > 10 ? reader.ReadString() : null;
            var statusName = count > 11 ? reader.ReadString() : null;
            var commandType = count > 12 ? KernelMessagePackFormatterHelpers.DeserializeNullable<CommandType>(ref reader, options) : null;
            var side = count > 13 ? KernelMessagePackFormatterHelpers.DeserializeNullable<TeamSide>(ref reader, options) : null;
            var row = count > 14 ? KernelMessagePackFormatterHelpers.DeserializeNullable<int>(ref reader, options) : null;
            for (var i = 15; i < count; i++)
            {
                reader.Skip();
            }

            return new BattleEvent(sequence, type, messageOverride, actorId, targetActorId, amount, messageKind, actorName, targetName, skillName, statusName, commandType, side, row);
        }
        finally
        {
            reader.Depth--;
        }
    }
}
