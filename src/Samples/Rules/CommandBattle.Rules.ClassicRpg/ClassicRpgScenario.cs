using CommandBattle.Kernel;

namespace CommandBattle.Rules.ClassicRpg;

public static class ClassicRpgScenario
{
    public static BattleSetup CreateDemoBattle()
    {
        var fireball = new SkillDefinition(
            new SkillId("fireball"),
            "Fireball",
            SkillKind.Damage,
            TargetSide.Enemy,
            MpCost: 4,
            Power: 10,
            "A reliable fire spell.");

        var sparkstorm = new SkillDefinition(
            new SkillId("sparkstorm"),
            "Sparkstorm",
            SkillKind.Damage,
            TargetSide.Enemy,
            MpCost: 7,
            Power: 5,
            "A spell that hits all enemies.",
            HitsAllTargets: true);

        var heal = new SkillDefinition(
            new SkillId("heal"),
            "Heal",
            SkillKind.Heal,
            TargetSide.Ally,
            MpCost: 5,
            Power: 16,
            "Restore an ally's HP.");

        var venom = new SkillDefinition(
            new SkillId("venom"),
            "Venom Bite",
            SkillKind.Damage,
            TargetSide.Enemy,
            MpCost: 3,
            Power: 7,
            "A stronger enemy attack that poisons the target.",
            AppliedStatus: new StatusDefinition("poison", "Poison", StatusKind.Poison, Potency: 3, DurationTurns: 3));

        return new BattleSetup(
            "classic-demo",
            new ActorSetup[]
            {
                new(
                    new ActorId("hero"),
                    "Aria",
                    TeamSide.Heroes,
                    MaxHp: 46,
                    MaxMp: 12,
                    Attack: 12,
                    Defense: 6,
                    Speed: 10,
                    new[] { fireball, sparkstorm }),
                new(
                    new ActorId("cleric"),
                    "Theo",
                    TeamSide.Heroes,
                    MaxHp: 38,
                    MaxMp: 16,
                    Attack: 8,
                    Defense: 5,
                    Speed: 8,
                    new[] { heal }),
                new(
                    new ActorId("slime-a"),
                    "Slime A",
                    TeamSide.Enemies,
                    MaxHp: 24,
                    MaxMp: 0,
                    Attack: 8,
                    Defense: 2,
                    Speed: 7,
                    Array.Empty<SkillDefinition>()),
                new(
                    new ActorId("fang"),
                    "Fang Bat",
                    TeamSide.Enemies,
                    MaxHp: 30,
                    MaxMp: 6,
                    Attack: 10,
                    Defense: 3,
                    Speed: 11,
                    new[] { venom })
            });
    }
}
