using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public enum BattlePhase
{
    AwaitingCommand,
    Completed
}

public enum TeamSide
{
    Heroes,
    Enemies
}

public enum CommandType
{
    Attack,
    Skill,
    Defend,
    Switch,
    Move,
    Ultimate
}

public enum SkillKind
{
    Damage,
    Heal
}

public enum StatusKind
{
    Poison
}

public enum TargetSide
{
    Enemy,
    Ally,
    Self
}

public enum PositionZone
{
    Active,
    Reserve,
    Removed
}
