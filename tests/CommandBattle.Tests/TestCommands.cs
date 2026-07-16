using CommandBattle.Kernel;

namespace CommandBattle.Tests;

internal static class TestCommands
{
    public static CommandEnvelope Envelope(string id, LegalCommand command)
    {
        return new CommandEnvelope(
            new CommandId(id),
            command.ActorId,
            new CommandIntent(command.Type, command.SkillId, command.TargetActorId));
    }
}
