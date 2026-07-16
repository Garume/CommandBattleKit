using MessagePack;
using MessagePack.Formatters;

namespace CommandBattle.Kernel;

public sealed class SkillDefinitionFormatter : IMessagePackFormatter<SkillDefinition?>
{
    public void Serialize(ref MessagePackWriter writer, SkillDefinition? value, MessagePackSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNil();
            return;
        }

        writer.WriteArrayHeader(13);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.SkillId, options);
        writer.Write(value.Name);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.Kind, options);
        KernelMessagePackFormatterHelpers.Serialize(ref writer, value.TargetSide, options);
        writer.Write(value.MpCost);
        writer.Write(value.Power);
        writer.Write(value.Description);
        writer.Write(value.HitsAllTargets);
        writer.Write(value.ToughnessDamage);
        writer.Write(value.EnergyGain);
        writer.Write(value.SkillPointDelta);
        writer.Write(value.TriggersFollowUp);
        KernelMessagePackFormatterHelpers.SerializeReference(ref writer, value.AppliedStatus, options);
    }

    public SkillDefinition? Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return new SkillDefinition(default, string.Empty, default, default, 0, 0, string.Empty);
        }

        options.Security.DepthStep(ref reader);
        try
        {
            var count = reader.ReadArrayHeader();
            var skillId = count > 0 ? KernelMessagePackFormatterHelpers.Deserialize<SkillId>(ref reader, options) : default;
            var name = count > 1 ? reader.ReadString() ?? string.Empty : string.Empty;
            var kind = count > 2 ? KernelMessagePackFormatterHelpers.Deserialize<SkillKind>(ref reader, options) : default;
            var targetSide = count > 3 ? KernelMessagePackFormatterHelpers.Deserialize<TargetSide>(ref reader, options) : default;
            var mpCost = count > 4 ? reader.ReadInt32() : 0;
            var power = count > 5 ? reader.ReadInt32() : 0;
            var description = count > 6 ? reader.ReadString() ?? string.Empty : string.Empty;
            var hitsAllTargets = count > 7 && reader.ReadBoolean();
            var toughnessDamage = count > 8 ? reader.ReadInt32() : 0;
            var energyGain = count > 9 ? reader.ReadInt32() : 0;
            var skillPointDelta = count > 10 ? reader.ReadInt32() : 0;
            var triggersFollowUp = count > 11 && reader.ReadBoolean();
            var appliedStatus = count > 12 ? KernelMessagePackFormatterHelpers.DeserializeReference<StatusDefinition>(ref reader, options) : null;
            for (var i = 13; i < count; i++)
            {
                reader.Skip();
            }

            return new SkillDefinition(skillId, name, kind, targetSide, mpCost, power, description, hitsAllTargets, toughnessDamage, energyGain, skillPointDelta, triggersFollowUp, appliedStatus);
        }
        finally
        {
            reader.Depth--;
        }
    }
}
