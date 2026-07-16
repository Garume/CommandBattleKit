using CommandBattle.Kernel;

namespace CommandBattle.Rules.RowBattle;

public static class RowBattleScenario
{
    public static BattleSetup CreateDemoBattle()
    {
        var pierce = new SkillDefinition(
            new SkillId("pierce"),
            "Pierce Shot",
            SkillKind.Damage,
            TargetSide.Enemy,
            MpCost: 3,
            Power: 8,
            "Can target any visible enemy row.",
            HitsAllTargets: true);

        return new BattleSetup(
            "row-demo",
            new ActorSetup[]
            {
                new(
                    new ActorId("knight"),
                    "Knight",
                    TeamSide.Heroes,
                    MaxHp: 48,
                    MaxMp: 4,
                    Attack: 11,
                    Defense: 9,
                    Speed: 7,
                    Array.Empty<SkillDefinition>(),
                    new BattlePosition(PositionZone.Active, 0, 0)),
                new(
                    new ActorId("ranger"),
                    "Ranger",
                    TeamSide.Heroes,
                    MaxHp: 34,
                    MaxMp: 8,
                    Attack: 9,
                    Defense: 4,
                    Speed: 12,
                    new[] { pierce },
                    new BattlePosition(PositionZone.Active, 1, 0)),
                new(
                    new ActorId("guard"),
                    "Guard",
                    TeamSide.Enemies,
                    MaxHp: 26,
                    MaxMp: 0,
                    Attack: 8,
                    Defense: 7,
                    Speed: 6,
                    Array.Empty<SkillDefinition>(),
                    new BattlePosition(PositionZone.Active, 0, 0)),
                new(
                    new ActorId("archer"),
                    "Archer",
                    TeamSide.Enemies,
                    MaxHp: 22,
                    MaxMp: 0,
                    Attack: 9,
                    Defense: 3,
                    Speed: 10,
                    Array.Empty<SkillDefinition>(),
                    new BattlePosition(PositionZone.Active, 1, 0))
            });
    }
}
