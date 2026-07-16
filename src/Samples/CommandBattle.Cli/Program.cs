using CommandBattle.Kernel;
using CommandBattle.Online;
using CommandBattle.Scenarios;

const int MaximumCommands = 1_000;

if (HasOption(args, "--help") || HasOption(args, "-h"))
{
    PrintHelp();
    return;
}

var scenarioName = ReadOption(args, "--scenario") ?? "classic";
var scenarioJsonPath = ReadOption(args, "--scenario-json");

try
{
    var scenario = scenarioJsonPath is null
        ? BattleScenarioCatalog.Create(scenarioName)
        : BattleScenarioCatalog.CreateFromJsonFile(scenarioJsonPath);

    if (HasOption(args, "--online-demo"))
    {
        RunOnlineDemo(scenario);
        return;
    }

    RunOffline(scenario, HasOption(args, "--demo"));
}
catch (Exception ex) when (ex is ArgumentException or IOException or InvalidOperationException)
{
    Console.Error.WriteLine($"CommandBattleKit CLI error: {ex.Message}");
    Environment.ExitCode = 1;
}

static void RunOffline(BattleScenario scenario, bool demo)
{
    var engine = new BattleEngine(scenario.Rules);
    var state = engine.Initialize(scenario.Setup);
    var commandSequence = 1;

    Console.WriteLine($"CommandBattleKit CLI - {scenario.Title}");
    Console.WriteLine(demo ? "Running deterministic AI choices." : "Choose a command, or q to quit.");
    Console.WriteLine();
    PrintBattleState(engine.CreatePlayerView(state));

    while (state.Phase != BattlePhase.Completed && commandSequence <= MaximumCommands)
    {
        var actor = state.CurrentActor;
        CommandEnvelope? command;

        if (demo || actor.Side == TeamSide.Enemies)
        {
            command = engine.ChooseAiCommand(state, NextCommandId(ref commandSequence));
            Console.WriteLine($"> {actor.Name}: {DescribeIntent(command.Value.Intent)}");
        }
        else
        {
            command = PromptForCommand(engine, state, actor, NextCommandId(ref commandSequence));
            if (command is null)
            {
                Console.WriteLine("CLI session ended.");
                return;
            }
        }

        var result = engine.ApplyCommand(state, command.Value);
        if (!result.Accepted)
        {
            throw new InvalidOperationException(result.RejectionReason ?? "The Kernel rejected the command.");
        }

        PrintEvents(result.Events);
        Console.WriteLine();
        PrintBattleState(engine.CreatePlayerView(state));
    }

    if (state.Phase != BattlePhase.Completed)
    {
        throw new InvalidOperationException($"The sample exceeded the safety limit of {MaximumCommands} commands.");
    }

    Console.WriteLine(state.Winner is null ? "Battle ended in a draw." : $"Winner: {state.Winner}");
}

static CommandEnvelope? PromptForCommand(
    BattleEngine engine,
    BattleState state,
    ActorState actor,
    CommandId commandId)
{
    while (true)
    {
        var legalCommands = engine.GetLegalCommands(state);
        Console.WriteLine($"{actor.Name}'s legal commands:");
        for (var i = 0; i < legalCommands.Count; i++)
        {
            var legal = legalCommands[i];
            var cost = legal.MpCost > 0 ? $" (MP {legal.MpCost})" : string.Empty;
            Console.WriteLine($"  {i + 1}. {legal.Label}{cost} - {legal.Description}");
        }

        Console.Write("> ");
        var input = Console.ReadLine();
        if (input is null || input.Equals("q", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!int.TryParse(input, out var selectedIndex)
            || selectedIndex < 1
            || selectedIndex > legalCommands.Count)
        {
            Console.WriteLine("Enter one of the listed numbers.");
            continue;
        }

        var selected = legalCommands[selectedIndex - 1];
        return new CommandEnvelope(
            commandId,
            selected.ActorId,
            new CommandIntent(
                selected.Type,
                selected.SkillId,
                selected.TargetActorId));
    }
}

static void RunOnlineDemo(BattleScenario scenario)
{
    var heroes = new PlayerId("cli-heroes");
    var enemies = new PlayerId("cli-enemies");
    var app = new OnlineBattleApplication();
    app.CreateBattle(new OnlineBattleDefinition(
        scenario.Setup.BattleId,
        scenario.Setup,
        scenario.Rules,
        new Dictionary<PlayerId, TeamSide>
        {
            [heroes] = TeamSide.Heroes,
            [enemies] = TeamSide.Enemies
        },
        scenario.RulesetId,
        scenario.Rules.RulesVersion));

    Console.WriteLine($"CommandBattleKit in-process online demo - {scenario.Title}");
    Console.WriteLine("No network transport or server is used by this sample.");
    Console.WriteLine();

    for (var sequence = 1; sequence <= MaximumCommands; sequence++)
    {
        var heroView = app.GetPlayerView(
            new GetPlayerViewRequest(scenario.Setup.BattleId),
            new AuthenticatedPlayer(heroes));
        var enemyView = app.GetPlayerView(
            new GetPlayerViewRequest(scenario.Setup.BattleId),
            new AuthenticatedPlayer(enemies));

        var actingPlayer = heroView.LegalCommands.Count > 0 ? heroes : enemies;
        var actingView = heroView.LegalCommands.Count > 0 ? heroView : enemyView;
        PrintOnlineBattleState(actingView);

        if (actingView.Phase == BattlePhase.Completed)
        {
            Console.WriteLine(actingView.Winner is null
                ? "Battle ended in a draw."
                : $"Winner: {actingView.Winner}");
            return;
        }

        if (actingView.LegalCommands.Count == 0 || actingView.InputToken is null)
        {
            throw new InvalidOperationException("No player received a legal command proposal.");
        }

        var selected = actingView.LegalCommands[0];
        Console.WriteLine($"> {actingPlayer}: {selected.Label}");
        var response = app.SubmitCommand(
            new CommandSubmitDto(
                scenario.Setup.BattleId,
                new RequestId($"online-{sequence:0000}"),
                actingView.InputToken,
                selected.Token,
                new CommandId($"client-{sequence:0000}"),
                sequence),
            new AuthenticatedPlayer(actingPlayer));

        if (response.Status is SubmitCommandStatus.Rejected or SubmitCommandStatus.ResyncRequired)
        {
            throw new InvalidOperationException(response.Reason ?? $"Online command failed with {response.Status}.");
        }

        PrintVisibleEvents(response.Events);
        Console.WriteLine();
    }

    throw new InvalidOperationException($"The online sample exceeded the safety limit of {MaximumCommands} commands.");
}

static CommandId NextCommandId(ref int sequence)
{
    return new CommandId($"cli-{sequence++:0000}");
}

static string DescribeIntent(CommandIntent intent)
{
    var skill = intent.SkillId is { } skillId ? $" {skillId}" : string.Empty;
    var target = intent.TargetActorId is { } targetId ? $" -> {targetId}" : string.Empty;
    return $"{intent.Type}{skill}{target}";
}

static void PrintBattleState(PlayerView view)
{
    Console.WriteLine($"Phase: {view.Phase}; turn: {view.CurrentActorId?.ToString() ?? "-"}");
    PrintSide("Heroes", view.Actors, TeamSide.Heroes);
    PrintSide("Enemies", view.Actors, TeamSide.Enemies);
}

static void PrintSide(string title, IReadOnlyList<ActorView> actors, TeamSide side)
{
    Console.WriteLine($"{title}:");
    foreach (var actor in actors.Where(actor => actor.Side == side))
    {
        var active = actor.IsActive ? " active" : string.Empty;
        Console.WriteLine(
            $"  {actor.Name,-18} HP {actor.Hp,4}/{actor.MaxHp,-4} MP {actor.Mp,3}/{actor.MaxMp,-3} row {actor.Position.Row}{active}");
    }
}

static void PrintEvents(EventLogBatch events)
{
    foreach (var battleEvent in events)
    {
        Console.WriteLine($"  [{battleEvent.Sequence}] {battleEvent.Message}");
    }
}

static void PrintOnlineBattleState(OnlinePlayerView view)
{
    Console.WriteLine($"Viewer: {view.ViewerPlayerId}; cursor: {view.Cursor}; phase: {view.Phase}");
    PrintOnlineSide("Heroes", view.Actors, TeamSide.Heroes);
    PrintOnlineSide("Enemies", view.Actors, TeamSide.Enemies);
}

static void PrintOnlineSide(string title, IReadOnlyList<VisibleActorView> actors, TeamSide side)
{
    Console.WriteLine($"{title}:");
    foreach (var actor in actors.Where(actor => actor.Side == side))
    {
        var hp = actor.Hp is { } current && actor.MaxHp is { } maximum
            ? $"{current}/{maximum}"
            : "hidden";
        var active = actor.IsActive ? " active" : string.Empty;
        Console.WriteLine($"  {actor.Name,-18} HP {hp,-9} row {actor.Position.Row}{active}");
    }
}

static void PrintVisibleEvents(VisibleEventLogBatch events)
{
    foreach (var battleEvent in events)
    {
        Console.WriteLine($"  [{battleEvent.ViewerSequence}] {battleEvent.Message}");
    }
}

static string? ReadOption(string[] values, string name)
{
    for (var i = 0; i < values.Length - 1; i++)
    {
        if (values[i].Equals(name, StringComparison.OrdinalIgnoreCase))
        {
            return values[i + 1];
        }
    }

    return null;
}

static bool HasOption(string[] values, string name)
{
    return values.Any(value => value.Equals(name, StringComparison.OrdinalIgnoreCase));
}

static void PrintHelp()
{
    Console.WriteLine("CommandBattleKit CLI sample");
    Console.WriteLine();
    Console.WriteLine("Usage:");
    Console.WriteLine("  dotnet run --project src/Samples/CommandBattle.Cli -- --demo --scenario classic");
    Console.WriteLine("  dotnet run --project src/Samples/CommandBattle.Cli -- --online-demo --scenario monster");
    Console.WriteLine("  dotnet run --project src/Samples/CommandBattle.Cli -- --demo --scenario-json <path>");
    Console.WriteLine();
    Console.WriteLine("Scenarios: classic, monster, row");
    Console.WriteLine("Without --demo, the Heroes side accepts interactive input.");
}
