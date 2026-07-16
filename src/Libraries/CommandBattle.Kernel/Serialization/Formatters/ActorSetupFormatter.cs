using MessagePack;
using MessagePack.Formatters;

namespace CommandBattle.Kernel;

public sealed class ActorSetupFormatter : IMessagePackFormatter<ActorSetup?>
{
    public void Serialize(ref MessagePackWriter writer, ActorSetup? value, MessagePackSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNil();
            return;
        }

        writer.WriteArrayHeader(15);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.ActorId, options);
        writer.Write(value.Name);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.Side, options);
        writer.Write(value.MaxHp);
        writer.Write(value.MaxMp);
        writer.Write(value.Attack);
        writer.Write(value.Defense);
        writer.Write(value.Speed);
        KernelMessagePackFormatterHelpers.SerializeList(ref writer, value.Skills, options);
        KernelMessagePackFormatterHelpers.SerializeNullable(ref writer, value.Position, options);
        writer.Write(value.IsActive);
        writer.Write(value.MaxToughness);
        writer.Write(value.MaxEnergy);
        writer.Write(value.InitialEnergy);
        KernelMessagePackFormatterHelpers.SerializeList(ref writer, value.Resources, options);
    }

    public ActorSetup? Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return new ActorSetup(default, string.Empty, default, 0, 0, 0, 0, 0, Array.Empty<SkillDefinition>());
        }

        options.Security.DepthStep(ref reader);
        try
        {
            var count = reader.ReadArrayHeader();
            var actorId = count > 0 ? KernelMessagePackFormatterHelpers.Deserialize<ActorId>(ref reader, options) : default;
            var name = count > 1 ? reader.ReadString() ?? string.Empty : string.Empty;
            var side = count > 2 ? KernelMessagePackFormatterHelpers.Deserialize<TeamSide>(ref reader, options) : default;
            var maxHp = count > 3 ? reader.ReadInt32() : 0;
            var maxMp = count > 4 ? reader.ReadInt32() : 0;
            var attack = count > 5 ? reader.ReadInt32() : 0;
            var defense = count > 6 ? reader.ReadInt32() : 0;
            var speed = count > 7 ? reader.ReadInt32() : 0;
            var skills = count > 8 ? KernelMessagePackFormatterHelpers.DeserializeList<SkillDefinition>(ref reader, options) : Array.Empty<SkillDefinition>();
            var position = count > 9 ? KernelMessagePackFormatterHelpers.DeserializeNullable<BattlePosition>(ref reader, options) : null;
            var isActive = count <= 10 || reader.ReadBoolean();
            var maxToughness = count > 11 ? reader.ReadInt32() : 0;
            var maxEnergy = count > 12 ? reader.ReadInt32() : 0;
            var initialEnergy = count > 13 ? reader.ReadInt32() : 0;
            var resources = count > 14
                ? KernelMessagePackFormatterHelpers.DeserializeList<ResourceState>(ref reader, options)
                : Array.Empty<ResourceState>();
            for (var i = 15; i < count; i++)
            {
                reader.Skip();
            }

            return new ActorSetup(actorId, name, side, maxHp, maxMp, attack, defense, speed, skills, position, isActive, maxToughness, maxEnergy, initialEnergy, resources);
        }
        finally
        {
            reader.Depth--;
        }
    }
}
