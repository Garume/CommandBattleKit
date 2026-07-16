using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

[MessagePackFormatter(typeof(SkillDefinitionFormatter))]
public sealed record SkillDefinition(
    SkillId SkillId,
    string Name,
    SkillKind Kind,
    TargetSide TargetSide,
    int MpCost,
    int Power,
    string Description,
    bool HitsAllTargets = false,
    int ToughnessDamage = 0,
    int EnergyGain = 0,
    int SkillPointDelta = 0,
    bool TriggersFollowUp = false,
    StatusDefinition? AppliedStatus = null);
