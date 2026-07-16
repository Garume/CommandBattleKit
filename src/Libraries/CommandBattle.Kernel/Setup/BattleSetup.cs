using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

[MessagePackFormatter(typeof(BattleSetupFormatter))]
public sealed record BattleSetup(
    string BattleId,
    IReadOnlyList<ActorSetup> Actors,
    IReadOnlyDictionary<TeamSide, int>? InitialTeamResources = null,
    IReadOnlyList<TeamRuleResourceState>? InitialRuleTeamResources = null);
