using System.Globalization;

namespace CommandBattle.Kernel;

public interface IBattleRules
{
    string RulesVersion => "1.0.0";
    IReadOnlyList<LegalCommand> GetLegalCommands(BattleState state, ActorId actorId);
    CommandValidationResult ValidateCommand(BattleState state, CommandEnvelope command);
    EffectPlan PlanEffects(BattleState state, CommandEnvelope command);
    EffectPlan OnTurnStart(BattleState state, ActorId actorId) => default;
    CommandEnvelope ChooseAiCommand(BattleState state, ActorId actorId, CommandId commandId);
    int GetCommandPriority(BattleState state, CommandEnvelope command) => 0;
    int GetLegalCommandCapacityHint(BattleSetup setup) => 0;
}
