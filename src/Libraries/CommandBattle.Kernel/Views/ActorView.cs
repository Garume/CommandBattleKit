using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly record struct ActorView(
    ActorId ActorId,
    string Name,
    TeamSide Side,
    int Hp,
    int MaxHp,
    int Mp,
    int MaxMp,
    bool IsDefending,
    bool IsAlive,
    bool IsActive,
    BattlePosition Position,
    int Toughness,
    int MaxToughness,
    int Energy,
    int MaxEnergy,
    IReadOnlyList<StatusView> Statuses,
    IReadOnlyList<ResourceState> Resources);
