using CommandBattle.Kernel;
using CommandBattle.Scenarios;

namespace CommandBattle.Tests;

public sealed class ScenarioAndReplayTests
{
    [Theory]
    [InlineData("classic")]
    [InlineData("monster")]
    [InlineData("row")]
    public void ScenarioCatalog_CreatesRunnablePublicSample(string scenarioName)
    {
        var scenario = BattleScenarioCatalog.Create(scenarioName);
        var engine = new BattleEngine(scenario.Rules);
        var state = engine.Initialize(scenario.Setup);
        var command = engine.GetLegalCommands(state).First();

        var result = engine.ApplyCommand(state, TestCommands.Envelope($"sample-{scenarioName}-0001", command));

        Assert.Equal(scenarioName, scenario.Name);
        Assert.Equal(scenarioName, scenario.RulesetId);
        Assert.True(result.Accepted);
    }

    [Fact]
    public void JsonScenario_LoadsAndRunsMonsterSample()
    {
        var path = Path.Combine(
            FindRepositoryRoot(),
            "src",
            "Samples",
            "CommandBattle.Scenarios",
            "Examples",
            "monster-json-demo.json");
        var scenario = BattleScenarioCatalog.CreateFromJsonFile(path);

        Assert.Equal("monster-json-demo", scenario.Name);
        Assert.Equal("monster", scenario.RulesetId);
        Assert.Equal(4, scenario.Setup.Actors.Count);
        Assert.Contains(scenario.Setup.Actors, actor => !actor.IsActive && actor.Position?.Zone == PositionZone.Reserve);

        var engine = new BattleEngine(scenario.Rules);
        var state = engine.Initialize(scenario.Setup);
        var command = engine.GetLegalCommands(state).First();
        var result = engine.ApplyCommand(state, TestCommands.Envelope("json-monster-0001", command));

        Assert.True(result.Accepted);
    }

    [Fact]
    public void Replay_ReproducesFinalHashAndEvents_ForClassicSample()
    {
        var scenario = BattleScenarioCatalog.Create("classic");
        var engine = new BattleEngine(scenario.Rules);
        var state = engine.Initialize(scenario.Setup);

        for (var i = 0; i < 8 && state.Phase != BattlePhase.Completed; i++)
        {
            var command = engine.GetLegalCommands(state).First();
            var result = engine.ApplyCommand(state, TestCommands.Envelope($"replay-classic-{i:000}", command));
            Assert.True(result.Accepted);
        }

        var package = engine.CreateReplayPackage(scenario.Setup, state);
        var replay = new BattleEngine(BattleScenarioCatalog.Create("classic").Rules).Replay(package);

        Assert.Equal(package.FinalSnapshot.StateFingerprint, replay.FinalSnapshot.StateFingerprint);
        Assert.Equal(package.EventLog.Select(ev => ev.Message), replay.EventLog.Select(ev => ev.Message));
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CommandBattleKit.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find CommandBattleKit.sln from the test output directory.");
    }
}
