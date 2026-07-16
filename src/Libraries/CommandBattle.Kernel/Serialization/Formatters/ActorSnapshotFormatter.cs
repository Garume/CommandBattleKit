using MessagePack;
using MessagePack.Formatters;

namespace CommandBattle.Kernel;

public sealed class ActorSnapshotFormatter : IMessagePackFormatter<ActorSnapshot>
{
    public void Serialize(ref MessagePackWriter writer, ActorSnapshot value, MessagePackSerializerOptions options)
    {
        writer.WriteArrayHeader(10);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.ActorId, options);
        writer.Write(value.Hp);
        writer.Write(value.Mp);
        writer.Write(value.IsDefending);
        writer.Write(value.IsActive);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.Position, options);
        writer.Write(value.Toughness);
        writer.Write(value.Energy);
        writer.WriteArrayHeader(value.Statuses.Count);
        var statusFormatter = options.Resolver.GetFormatterWithVerify<StatusView>();
        for (var i = 0; i < value.Statuses.Count; i++)
        {
            statusFormatter.Serialize(ref writer, value.Statuses[i], options);
        }

        writer.WriteArrayHeader(value.Resources.Count);
        var resourceFormatter = options.Resolver.GetFormatterWithVerify<ResourceState>();
        for (var i = 0; i < value.Resources.Count; i++)
        {
            resourceFormatter.Serialize(ref writer, value.Resources[i], options);
        }
    }

    public ActorSnapshot Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return default;
        }

        options.Security.DepthStep(ref reader);
        try
        {
            var count = reader.ReadArrayHeader();
            var actorId = count > 0 ? KernelMessagePackFormatterHelpers.Deserialize<ActorId>(ref reader, options) : default;
            var hp = count > 1 ? reader.ReadInt32() : 0;
            var mp = count > 2 ? reader.ReadInt32() : 0;
            var isDefending = count > 3 && reader.ReadBoolean();
            var isActive = count > 4 && reader.ReadBoolean();
            var position = count > 5 ? KernelMessagePackFormatterHelpers.Deserialize<BattlePosition>(ref reader, options) : default;
            var toughness = count > 6 ? reader.ReadInt32() : 0;
            var energy = count > 7 ? reader.ReadInt32() : 0;
            var statuses = count > 8
                ? SnapshotList<StatusView>.From(KernelMessagePackFormatterHelpers.DeserializeList<StatusView>(ref reader, options))
                : default;
            var resources = count > 9
                ? SnapshotList<ResourceState>.From(KernelMessagePackFormatterHelpers.DeserializeList<ResourceState>(ref reader, options))
                : default;
            for (var i = 10; i < count; i++)
            {
                reader.Skip();
            }

            return new ActorSnapshot(actorId, hp, mp, isDefending, isActive, position, toughness, energy, statuses, resources);
        }
        finally
        {
            reader.Depth--;
        }
    }
}
