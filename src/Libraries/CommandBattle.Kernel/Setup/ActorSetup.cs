using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

[MessagePackFormatter(typeof(ActorSetupFormatter))]
public sealed record ActorSetup(
    ActorId ActorId,
    string Name,
    TeamSide Side,
    int MaxHp,
    int MaxMp,
    int Attack,
    int Defense,
    int Speed,
    IReadOnlyList<SkillDefinition> Skills,
    BattlePosition? Position = null,
    bool IsActive = true,
    int MaxToughness = 0,
    int MaxEnergy = 0,
    int InitialEnergy = 0,
    IReadOnlyList<ResourceState>? Resources = null);
