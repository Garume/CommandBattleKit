using CommandBattle.Kernel;

namespace CommandBattle.Tests;

public sealed class KernelResourceTests
{
    private static readonly ResourceId ActorGauge = new("actorGauge");
    private static readonly ResourceId TeamGauge = new("teamGauge");

    [Fact]
    public void NamedResources_AreChangedOnlyThroughKernelEffects_AndProjectedToViewsAndSnapshots()
    {
        var engine = new BattleEngine(new ResourceRules());
        var state = engine.Initialize(CreateSetup());
        var beforeHash = engine.ComputeStateHash(state);

        var command = engine.GetLegalCommands(state).Single();
        var result = engine.ApplyCommand(state, TestCommands.Envelope("resource-0001", command));

        Assert.True(result.Accepted);
        Assert.NotEqual(beforeHash, engine.ComputeStateHash(state));

        var actor = state.GetActor(new ActorId("hero"));
        Assert.True(actor.TryGetResource(ActorGauge, out var actorGauge));
        Assert.Equal(7, actorGauge.Current);
        Assert.Equal(10, actorGauge.Max);

        Assert.True(state.TryGetTeamResource(TeamSide.Heroes, TeamGauge, out var teamGauge));
        Assert.Equal(3, teamGauge.Current);
        Assert.Equal(5, teamGauge.Max);

        var view = engine.CreatePlayerView(state);
        var heroView = view.Actors.Single(actorView => actorView.ActorId == new ActorId("hero"));
        Assert.Contains(heroView.Resources, resource => resource.ResourceId == ActorGauge && resource.Current == 7 && resource.Max == 10);
        Assert.Contains(view.RuleTeamResources, resource => resource.Side == TeamSide.Heroes && resource.ResourceId == TeamGauge && resource.Current == 3 && resource.Max == 5);

        var snapshot = engine.CreateSnapshot(state);
        var heroSnapshot = snapshot.Actors.Single(actorSnapshot => actorSnapshot.ActorId == new ActorId("hero"));
        Assert.Contains(heroSnapshot.Resources, resource => resource.ResourceId == ActorGauge && resource.Current == 7 && resource.Max == 10);
        Assert.Contains(snapshot.RuleTeamResources, resource => resource.Side == TeamSide.Heroes && resource.ResourceId == TeamGauge && resource.Current == 3 && resource.Max == 5);
    }

    [Fact]
    public void Initialize_RejectsEmptyOrDuplicateActorIds()
    {
        var engine = new BattleEngine(new ResourceRules());

        var emptyActorId = CreateSetup() with
        {
            Actors = new[]
            {
                CreateActor(string.Empty, TeamSide.Heroes),
                CreateActor("enemy", TeamSide.Enemies)
            }
        };
        Assert.Throws<ArgumentException>(() => engine.Initialize(emptyActorId));

        var duplicateActorId = CreateSetup() with
        {
            Actors = new[]
            {
                CreateActor("same", TeamSide.Heroes),
                CreateActor("same", TeamSide.Enemies)
            }
        };
        Assert.Throws<ArgumentException>(() => engine.Initialize(duplicateActorId));
    }

    private static BattleSetup CreateSetup()
    {
        return new BattleSetup(
            "resource-test",
            new ActorSetup[]
            {
                new(
                    new ActorId("hero"),
                    "Hero",
                    TeamSide.Heroes,
                    MaxHp: 100,
                    MaxMp: 0,
                    Attack: 10,
                    Defense: 1,
                    Speed: 10,
                    Array.Empty<SkillDefinition>(),
                    Resources: new[]
                    {
                        new ResourceState(ActorGauge, Current: 3, Max: 10)
                    }),
                new(
                    new ActorId("enemy"),
                    "Enemy",
                    TeamSide.Enemies,
                    MaxHp: 100,
                    MaxMp: 0,
                    Attack: 1,
                    Defense: 1,
                    Speed: 1,
                    Array.Empty<SkillDefinition>())
            },
            InitialRuleTeamResources: new[]
            {
                new TeamRuleResourceState(TeamSide.Heroes, TeamGauge, Current: 1, Max: 5)
            });
    }

    private static ActorSetup CreateActor(string actorId, TeamSide side)
    {
        return new ActorSetup(
            new ActorId(actorId),
            actorId,
            side,
            MaxHp: 100,
            MaxMp: 0,
            Attack: 1,
            Defense: 1,
            Speed: 1,
            Array.Empty<SkillDefinition>());
    }

    private sealed class ResourceRules : IBattleRules
    {
        public IReadOnlyList<LegalCommand> GetLegalCommands(BattleState state, ActorId actorId)
        {
            var actor = state.GetActor(actorId);
            if (actor.Side != TeamSide.Heroes)
            {
                return Array.Empty<LegalCommand>();
            }

            var commands = state.ReuseLegalCommandBuffer();
            commands.Add(new LegalCommand(
                CommandType.Attack,
                actor.ActorId,
                null,
                new ActorId("enemy"),
                null,
                "Change named resources.",
                0));
            return commands;
        }

        public CommandValidationResult ValidateCommand(BattleState state, CommandEnvelope command)
        {
            return command.Intent.Type == CommandType.Attack
                ? new CommandValidationResult(true, null)
                : new CommandValidationResult(false, "Only attack is legal.");
        }

        public EffectPlan PlanEffects(BattleState state, CommandEnvelope command)
        {
            return EffectPlan.Two(
                EffectNode.ActorResourceChange(command.ActorId, ActorGauge, +4),
                EffectNode.TeamResourceChange(TeamSide.Heroes, TeamGauge, +2));
        }

        public CommandEnvelope ChooseAiCommand(BattleState state, ActorId actorId, CommandId commandId)
        {
            return TestCommands.Envelope(commandId.ToString(), GetLegalCommands(state, actorId).Single());
        }
    }
}
