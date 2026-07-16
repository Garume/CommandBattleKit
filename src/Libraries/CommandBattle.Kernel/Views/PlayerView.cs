using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly record struct PlayerView(
    BattlePhase Phase,
    TeamSide? Winner,
    ActorId? CurrentActorId,
    IReadOnlyList<ActorView> Actors,
    IReadOnlyList<LegalCommand> LegalCommands,
    IReadOnlyList<ActorId> TimelinePreview,
    TeamResourceSnapshot TeamResources,
    IReadOnlyList<TeamRuleResourceState> RuleTeamResources);
