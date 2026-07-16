using CommandBattle.Kernel;
using CommandBattle.Online;
using CommandBattle.Rules.ClassicRpg;
using CommandBattle.Rules.MonsterDuel;
using CommandBattle.Rules.RowBattle;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CommandBattle.Scenarios;

public sealed record BattleScenario(
    string Name,
    string Title,
    IBattleRules Rules,
    BattleSetup Setup)
{
    public string RulesetId { get; init; } = Name;
}

public static class BattleScenarioCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    public static IReadOnlyList<string> ScenarioNames { get; } = new[]
    {
        "classic",
        "monster",
        "row"
    };

    public static BattleScenario Create(string name, string? jsonDirectory = null)
    {
        if (TryResolveJsonPath(name, jsonDirectory, out var jsonPath))
        {
            return CreateFromJsonFile(jsonPath);
        }

        return CreateBuiltin(name);
    }

    public static BattleScenario CreateFromJsonFile(string path)
    {
        using var stream = File.OpenRead(path);
        var definition = JsonSerializer.Deserialize<JsonBattleScenarioDefinition>(stream, JsonOptions)
            ?? throw new InvalidOperationException($"Scenario JSON '{path}' is empty.");
        return definition.ToScenario(path);
    }

    private static BattleScenario CreateBuiltin(string name)
    {
        return name.ToLowerInvariant() switch
        {
            "classic" => new BattleScenario("classic", "Classic RPG Demo", new ClassicRpgRules(), ClassicRpgScenario.CreateDemoBattle()),
            "monster" => new BattleScenario("monster", "Monster Duel Demo", new MonsterDuelRules(), MonsterDuelScenario.CreateDemoBattle()),
            "row" => new BattleScenario("row", "Row Battle Demo", new RowBattleRules(), RowBattleScenario.CreateDemoBattle()),
            _ => throw new ArgumentException($"Unknown scenario '{name}'. Use classic, monster, or row.", nameof(name))
        };
    }

    public static IOnlineRulesRegistry CreateRulesRegistry()
    {
        return new DelegateOnlineRulesRegistry(name =>
        {
            return TryCreateRules(name, out var rules, out _) ? rules : null;
        });
    }

    internal static bool TryCreateRules(string rulesetId, out IBattleRules rules, out string canonicalRulesetId)
    {
        switch (rulesetId.ToLowerInvariant())
        {
            case "classic":
                rules = new ClassicRpgRules();
                canonicalRulesetId = "classic";
                return true;
            case "monster":
                rules = new MonsterDuelRules();
                canonicalRulesetId = "monster";
                return true;
            case "row":
                rules = new RowBattleRules();
                canonicalRulesetId = "row";
                return true;
            default:
                rules = default!;
                canonicalRulesetId = string.Empty;
                return false;
        }
    }

    private static bool TryResolveJsonPath(string name, string? jsonDirectory, out string path)
    {
        if (File.Exists(name))
        {
            path = name;
            return true;
        }

        if (!string.IsNullOrWhiteSpace(jsonDirectory))
        {
            var direct = Path.Combine(jsonDirectory, name);
            if (File.Exists(direct))
            {
                path = direct;
                return true;
            }

            var withExtension = Path.HasExtension(name)
                ? direct
                : Path.Combine(jsonDirectory, $"{name}.json");
            if (File.Exists(withExtension))
            {
                path = withExtension;
                return true;
            }
        }

        path = string.Empty;
        return false;
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            WriteIndented = true
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}

public sealed class BattleScenarioSource
{
    private readonly string? _jsonDirectory;

    public BattleScenarioSource(string? jsonDirectory = null)
    {
        _jsonDirectory = string.IsNullOrWhiteSpace(jsonDirectory) ? null : jsonDirectory;
    }

    public BattleScenario Create(string name)
    {
        return BattleScenarioCatalog.Create(name, _jsonDirectory);
    }

    public IOnlineRulesRegistry CreateRulesRegistry()
    {
        return BattleScenarioCatalog.CreateRulesRegistry();
    }
}

public sealed class ScenarioOnlineBattleDefinitionFactory : IOnlineBattleDefinitionFactory
{
    private readonly BattleScenarioSource _scenarioSource;

    public ScenarioOnlineBattleDefinitionFactory(BattleScenarioSource? scenarioSource = null)
    {
        _scenarioSource = scenarioSource ?? new BattleScenarioSource();
    }

    public bool TryCreateBattleDefinition(
        string scenarioName,
        string battleId,
        IReadOnlyList<OnlineBattleParticipant> participants,
        out OnlineBattleDefinition definition,
        out string? reason)
    {
        definition = default!;
        reason = null;

        if (participants.Count < 2)
        {
            reason = "At least two participants are required.";
            return false;
        }

        BattleScenario scenario;
        try
        {
            scenario = _scenarioSource.Create(scenarioName);
        }
        catch (ArgumentException ex)
        {
            reason = ex.Message;
            return false;
        }

        var playerSides = new Dictionary<PlayerId, TeamSide>(participants.Count);
        for (var i = 0; i < participants.Count; i++)
        {
            playerSides[participants[i].PlayerId] = participants[i].Side;
        }

        var setup = scenario.Setup with { BattleId = battleId };
        definition = new OnlineBattleDefinition(
            battleId,
            setup,
            scenario.Rules,
            playerSides,
            scenario.RulesetId,
            scenario.Rules.RulesVersion);
        return true;
    }
}

internal sealed class JsonBattleScenarioDefinition
{
    public string? Name { get; init; }
    public string? Title { get; init; }
    public string? Ruleset { get; init; }
    public string? BattleId { get; init; }
    public IReadOnlyList<JsonActorSetup>? Actors { get; init; }
    public Dictionary<TeamSide, int>? TeamResources { get; init; }
    public IReadOnlyList<JsonTeamResourceState>? RuleTeamResources { get; init; }

    public BattleScenario ToScenario(string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(Ruleset))
        {
            throw new InvalidOperationException($"Scenario JSON '{sourcePath}' must define 'ruleset'.");
        }

        if (!BattleScenarioCatalog.TryCreateRules(Ruleset, out var rules, out var canonicalRulesetId))
        {
            throw new InvalidOperationException($"Scenario JSON '{sourcePath}' has unknown ruleset '{Ruleset}'.");
        }

        if (Actors is null || Actors.Count == 0)
        {
            throw new InvalidOperationException($"Scenario JSON '{sourcePath}' must define at least one actor.");
        }

        var actors = new ActorSetup[Actors.Count];
        for (var i = 0; i < Actors.Count; i++)
        {
            actors[i] = Actors[i].ToActorSetup(sourcePath, i);
        }

        var scenarioName = string.IsNullOrWhiteSpace(Name)
            ? Path.GetFileNameWithoutExtension(sourcePath)
            : Name;
        var battleId = string.IsNullOrWhiteSpace(BattleId)
            ? $"{scenarioName}-battle"
            : BattleId;
        var title = string.IsNullOrWhiteSpace(Title)
            ? scenarioName
            : Title;

        return new BattleScenario(
            scenarioName,
            title,
            rules,
            new BattleSetup(battleId, actors, TeamResources, CopyTeamResources(RuleTeamResources)))
        {
            RulesetId = canonicalRulesetId
        };
    }

    private static IReadOnlyList<TeamRuleResourceState> CopyTeamResources(IReadOnlyList<JsonTeamResourceState>? resources)
    {
        if (resources is null || resources.Count == 0)
        {
            return Array.Empty<TeamRuleResourceState>();
        }

        var result = new TeamRuleResourceState[resources.Count];
        for (var i = 0; i < resources.Count; i++)
        {
            result[i] = resources[i].ToTeamResourceState();
        }

        return result;
    }
}

internal sealed class JsonTeamResourceState
{
    public TeamSide Side { get; init; }
    public string? ResourceId { get; init; }
    public int Current { get; init; }
    public int Max { get; init; }

    public TeamRuleResourceState ToTeamResourceState()
    {
        if (string.IsNullOrWhiteSpace(ResourceId))
        {
            throw new InvalidOperationException("Scenario JSON team resource must define 'resourceId'.");
        }

        return new TeamRuleResourceState(Side, new ResourceId(ResourceId), Current, Max);
    }
}

internal sealed class JsonActorSetup
{
    public string? ActorId { get; init; }
    public string? Name { get; init; }
    public TeamSide Side { get; init; }
    public int MaxHp { get; init; }
    public int MaxMp { get; init; }
    public int Attack { get; init; }
    public int Defense { get; init; }
    public int Speed { get; init; }
    public IReadOnlyList<JsonSkillDefinition>? Skills { get; init; }
    public BattlePosition? Position { get; init; }
    public bool IsActive { get; init; } = true;
    public int MaxToughness { get; init; }
    public int MaxEnergy { get; init; }
    public int InitialEnergy { get; init; }
    public IReadOnlyList<JsonResourceState>? Resources { get; init; }

    public ActorSetup ToActorSetup(string sourcePath, int index)
    {
        if (string.IsNullOrWhiteSpace(ActorId))
        {
            throw new InvalidOperationException($"Scenario JSON '{sourcePath}' actor[{index}] must define 'actorId'.");
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new InvalidOperationException($"Scenario JSON '{sourcePath}' actor[{index}] must define 'name'.");
        }

        if (MaxHp <= 0)
        {
            throw new InvalidOperationException($"Scenario JSON '{sourcePath}' actor[{index}] must define positive 'maxHp'.");
        }

        var skills = Skills is null || Skills.Count == 0
            ? Array.Empty<SkillDefinition>()
            : CopySkills(sourcePath, index, Skills);

        return new ActorSetup(
            new ActorId(ActorId),
            Name,
            Side,
            MaxHp,
            MaxMp,
            Attack,
            Defense,
            Speed,
            skills,
            Position,
            IsActive,
            MaxToughness,
            MaxEnergy,
            InitialEnergy,
            CopyResources(Resources));
    }

    private static IReadOnlyList<ResourceState> CopyResources(IReadOnlyList<JsonResourceState>? resources)
    {
        if (resources is null || resources.Count == 0)
        {
            return Array.Empty<ResourceState>();
        }

        var result = new ResourceState[resources.Count];
        for (var i = 0; i < resources.Count; i++)
        {
            result[i] = resources[i].ToResourceState();
        }

        return result;
    }

    private static SkillDefinition[] CopySkills(string sourcePath, int actorIndex, IReadOnlyList<JsonSkillDefinition> skills)
    {
        var result = new SkillDefinition[skills.Count];
        for (var i = 0; i < skills.Count; i++)
        {
            result[i] = skills[i].ToSkillDefinition(sourcePath, actorIndex, i);
        }

        return result;
    }
}

internal sealed class JsonResourceState
{
    public string? ResourceId { get; init; }
    public int Current { get; init; }
    public int Max { get; init; }

    public ResourceState ToResourceState()
    {
        if (string.IsNullOrWhiteSpace(ResourceId))
        {
            throw new InvalidOperationException("Scenario JSON actor resource must define 'resourceId'.");
        }

        return new ResourceState(new ResourceId(ResourceId), Current, Max);
    }
}

internal sealed class JsonSkillDefinition
{
    public string? SkillId { get; init; }
    public string? Name { get; init; }
    public SkillKind Kind { get; init; }
    public TargetSide TargetSide { get; init; }
    public int MpCost { get; init; }
    public int Power { get; init; }
    public string? Description { get; init; }
    public bool HitsAllTargets { get; init; }
    public int ToughnessDamage { get; init; }
    public int EnergyGain { get; init; }
    public int SkillPointDelta { get; init; }
    public bool TriggersFollowUp { get; init; }
    public JsonStatusDefinition? AppliedStatus { get; init; }

    public SkillDefinition ToSkillDefinition(string sourcePath, int actorIndex, int skillIndex)
    {
        if (string.IsNullOrWhiteSpace(SkillId))
        {
            throw new InvalidOperationException($"Scenario JSON '{sourcePath}' actor[{actorIndex}].skills[{skillIndex}] must define 'skillId'.");
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new InvalidOperationException($"Scenario JSON '{sourcePath}' actor[{actorIndex}].skills[{skillIndex}] must define 'name'.");
        }

        return new SkillDefinition(
            new SkillId(SkillId),
            Name,
            Kind,
            TargetSide,
            MpCost,
            Power,
            Description ?? string.Empty,
            HitsAllTargets,
            ToughnessDamage,
            EnergyGain,
            SkillPointDelta,
            TriggersFollowUp,
            AppliedStatus?.ToStatusDefinition(sourcePath, actorIndex, skillIndex));
    }
}

internal sealed class JsonStatusDefinition
{
    public string? StatusId { get; init; }
    public string? Name { get; init; }
    public StatusKind Kind { get; init; }
    public int Potency { get; init; }
    public int DurationTurns { get; init; }

    public StatusDefinition ToStatusDefinition(string sourcePath, int actorIndex, int skillIndex)
    {
        if (string.IsNullOrWhiteSpace(StatusId))
        {
            throw new InvalidOperationException($"Scenario JSON '{sourcePath}' actor[{actorIndex}].skills[{skillIndex}].appliedStatus must define 'statusId'.");
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new InvalidOperationException($"Scenario JSON '{sourcePath}' actor[{actorIndex}].skills[{skillIndex}].appliedStatus must define 'name'.");
        }

        if (DurationTurns <= 0)
        {
            throw new InvalidOperationException($"Scenario JSON '{sourcePath}' actor[{actorIndex}].skills[{skillIndex}].appliedStatus must define positive 'durationTurns'.");
        }

        return new StatusDefinition(StatusId, Name, Kind, Potency, DurationTurns);
    }
}
