using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

[MessagePackObject(true)]
[MessagePackFormatter(typeof(CommandIntentFormatter))]
public readonly record struct CommandIntent
{
    private const byte HasSkillIdFlag = 1 << 0;
    private const byte HasTargetActorIdFlag = 1 << 1;
    private const byte HasSecondaryActorIdFlag = 1 << 2;

    private readonly byte _flags;
    private readonly byte _type;
    private readonly SkillId _skillId;
    private readonly ActorId _targetActorId;
    private readonly ActorId _secondaryActorId;

    [JsonConstructor]
    [SerializationConstructor]
    public CommandIntent(
        CommandType Type,
        SkillId? SkillId,
        ActorId? TargetActorId,
        ActorId? SecondaryActorId = null)
    {
        _type = (byte)Type;

        _flags = 0;
        if (SkillId is { } skillId)
        {
            _skillId = skillId;
            _flags |= HasSkillIdFlag;
        }
        else
        {
            _skillId = default;
        }

        if (TargetActorId is { } targetActorId)
        {
            _targetActorId = targetActorId;
            _flags |= HasTargetActorIdFlag;
        }
        else
        {
            _targetActorId = default;
        }

        if (SecondaryActorId is { } secondaryActorId)
        {
            _secondaryActorId = secondaryActorId;
            _flags |= HasSecondaryActorIdFlag;
        }
        else
        {
            _secondaryActorId = default;
        }
    }

    public CommandType Type => (CommandType)_type;

    public SkillId? SkillId => HasFlag(HasSkillIdFlag) ? _skillId : null;

    public ActorId? TargetActorId => HasFlag(HasTargetActorIdFlag) ? _targetActorId : null;

    public ActorId? SecondaryActorId => HasFlag(HasSecondaryActorIdFlag) ? _secondaryActorId : null;

    private bool HasFlag(byte flag) => (_flags & flag) != 0;
}
