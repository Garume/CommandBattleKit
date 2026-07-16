using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

[MessagePackFormatter(typeof(ActorSnapshotFormatter))]
public readonly record struct ActorSnapshot(
    ActorId ActorId,
    int Hp,
    int Mp,
    bool IsDefending,
    bool IsActive,
    BattlePosition Position,
    int Toughness,
    int Energy,
    SnapshotList<StatusView> Statuses,
    SnapshotList<ResourceState> Resources);
