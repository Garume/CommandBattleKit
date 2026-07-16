using CommandBattle.Kernel;

namespace CommandBattle.Rules.MonsterDuel;

public static class MonsterDuelScenario
{
    public static BattleSetup CreateDemoBattle()
    {
        var spark = new SkillDefinition(
            new SkillId("spark"),
            "Spark",
            SkillKind.Damage,
            TargetSide.Enemy,
            MpCost: 2,
            Power: 7,
            "An elemental strike.");

        var bite = new SkillDefinition(
            new SkillId("bite"),
            "Bite",
            SkillKind.Damage,
            TargetSide.Enemy,
            MpCost: 1,
            Power: 5,
            "A quick bite.");

        return new BattleSetup(
            "monster-demo",
            new ActorSetup[]
            {
                new(
                    new ActorId("fox"),
                    "Foxling",
                    TeamSide.Heroes,
                    MaxHp: 32,
                    MaxMp: 6,
                    Attack: 10,
                    Defense: 4,
                    Speed: 12,
                    new[] { spark },
                    new BattlePosition(PositionZone.Active, 0, 0),
                    IsActive: true),
                new(
                    new ActorId("turtle"),
                    "Turtle Cub",
                    TeamSide.Heroes,
                    MaxHp: 42,
                    MaxMp: 4,
                    Attack: 8,
                    Defense: 8,
                    Speed: 4,
                    Array.Empty<SkillDefinition>(),
                    new BattlePosition(PositionZone.Reserve, 0, 1),
                    IsActive: false),
                new(
                    new ActorId("imp"),
                    "Imp",
                    TeamSide.Enemies,
                    MaxHp: 30,
                    MaxMp: 4,
                    Attack: 9,
                    Defense: 3,
                    Speed: 10,
                    new[] { bite },
                    new BattlePosition(PositionZone.Active, 0, 0),
                    IsActive: true),
                new(
                    new ActorId("moth"),
                    "Moth",
                    TeamSide.Enemies,
                    MaxHp: 24,
                    MaxMp: 5,
                    Attack: 7,
                    Defense: 2,
                    Speed: 14,
                    Array.Empty<SkillDefinition>(),
                    new BattlePosition(PositionZone.Reserve, 0, 1),
                    IsActive: false)
            });
    }
}
