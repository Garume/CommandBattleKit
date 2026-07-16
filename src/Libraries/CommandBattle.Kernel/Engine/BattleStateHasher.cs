using System.Globalization;

namespace CommandBattle.Kernel;

internal sealed class BattleStateHasher
{
    public const int StateHashCharLength = 16;

    public string ComputeStateHash(BattleState state)
    {
        if (state.TryGetCachedStateHash(out var cached))
        {
            return cached;
        }

        var stateHash = ComputeStateFingerprint(state).ToString("X16", CultureInfo.InvariantCulture);
        state.CacheStateHash(stateHash);
        return stateHash;
    }

    public bool TryFormatStateHash(BattleState state, Span<char> destination, out int charsWritten)
    {
        return ComputeStateFingerprint(state).TryFormat(destination, out charsWritten, "X16", CultureInfo.InvariantCulture);
    }

    public ulong ComputeStateFingerprint(BattleState state)
    {
        var hash = FnvOffsetBasis;
        AddString(ref hash, state.BattleId);
        AddSeparator(ref hash);
        AddInt(ref hash, (int)state.Phase);
        AddInt(ref hash, state.TurnIndex);
        AddLong(ref hash, state.StateVersion);
        AddLong(ref hash, state.EventSequence);
        AddInt(ref hash, state.Winner.HasValue ? (int)state.Winner.Value : -1);

        ActorId? previousActorId = null;
        for (var sortedIndex = 0; sortedIndex < state.Actors.Count; sortedIndex++)
        {
            ActorState? next = null;
            for (var i = 0; i < state.Actors.Count; i++)
            {
                var candidate = state.Actors[i];
                if (previousActorId.HasValue
                    && StringComparer.Ordinal.Compare(candidate.ActorId.Value, previousActorId.Value.Value) <= 0)
                {
                    continue;
                }

                if (next is null || StringComparer.Ordinal.Compare(candidate.ActorId.Value, next.ActorId.Value) < 0)
                {
                    next = candidate;
                }
            }

            if (next is null)
            {
                break;
            }

            previousActorId = next.ActorId;
            AddSeparator(ref hash);
            AddString(ref hash, next.ActorId.Value);
            AddInt(ref hash, next.Hp);
            AddInt(ref hash, next.Mp);
            AddBool(ref hash, next.IsDefending);
            AddBool(ref hash, next.IsActive);
            AddInt(ref hash, (int)next.Position.Zone);
            AddInt(ref hash, next.Position.Row);
            AddInt(ref hash, next.Position.Slot);
            AddInt(ref hash, next.Toughness);
            AddInt(ref hash, next.Energy);

            string? previousResourceId = null;
            for (var resourceIndex = 0; resourceIndex < next.Resources.Count; resourceIndex++)
            {
                var foundResourceIndex = -1;
                for (var i = 0; i < next.Resources.Count; i++)
                {
                    var candidate = next.Resources[i];
                    if (previousResourceId is not null
                        && StringComparer.Ordinal.Compare(candidate.ResourceId.Value, previousResourceId) <= 0)
                    {
                        continue;
                    }

                    if (foundResourceIndex < 0
                        || StringComparer.Ordinal.Compare(candidate.ResourceId.Value, next.Resources[foundResourceIndex].ResourceId.Value) < 0)
                    {
                        foundResourceIndex = i;
                    }
                }

                if (foundResourceIndex < 0)
                {
                    break;
                }

                var resource = next.Resources[foundResourceIndex];
                previousResourceId = resource.ResourceId.Value;
                AddSeparator(ref hash);
                AddString(ref hash, resource.ResourceId.Value);
                AddInt(ref hash, resource.Current);
                AddInt(ref hash, resource.Max);
            }

            string? previousStatusId = null;
            for (var statusIndex = 0; statusIndex < next.Statuses.Count; statusIndex++)
            {
                var foundStatusIndex = -1;
                for (var i = 0; i < next.Statuses.Count; i++)
                {
                    var candidate = next.Statuses[i];
                    if (previousStatusId is not null
                        && StringComparer.Ordinal.Compare(candidate.StatusId, previousStatusId) <= 0)
                    {
                        continue;
                    }

                    if (foundStatusIndex < 0
                        || StringComparer.Ordinal.Compare(candidate.StatusId, next.Statuses[foundStatusIndex].StatusId) < 0)
                    {
                        foundStatusIndex = i;
                    }
                }

                if (foundStatusIndex < 0)
                {
                    break;
                }

                var status = next.Statuses[foundStatusIndex];
                previousStatusId = status.StatusId;
                AddSeparator(ref hash);
                AddString(ref hash, status.StatusId);
                AddInt(ref hash, (int)status.Kind);
                AddInt(ref hash, status.Potency);
                AddInt(ref hash, status.RemainingTurns);
            }
        }

        AddTeamResource(ref hash, state, TeamSide.Heroes);
        AddTeamResource(ref hash, state, TeamSide.Enemies);
        AddRuleTeamResources(ref hash, state);

        for (var i = 0; i < state.TurnOrder.Count; i++)
        {
            AddSeparator(ref hash);
            AddString(ref hash, state.TurnOrder[i].Value);
        }

        return hash;
    }

    private const ulong FnvOffsetBasis = 14695981039346656037UL;

    private const ulong FnvPrime = 1099511628211UL;

    private static void AddTeamResource(ref ulong hash, BattleState state, TeamSide side)
    {
        state.TryGetTeamResource(side, out var value);
        AddSeparator(ref hash);
        AddInt(ref hash, (int)side);
        AddInt(ref hash, value);
    }

    private static void AddRuleTeamResources(ref ulong hash, BattleState state)
    {
        TeamRuleResourceState? previous = null;
        for (var sortedIndex = 0; sortedIndex < state.RuleTeamResources.Count; sortedIndex++)
        {
            var foundIndex = -1;
            for (var i = 0; i < state.RuleTeamResources.Count; i++)
            {
                var candidate = state.RuleTeamResources[i];
                if (previous is { } previousValue && CompareTeamResource(candidate, previousValue) <= 0)
                {
                    continue;
                }

                if (foundIndex < 0 || CompareTeamResource(candidate, state.RuleTeamResources[foundIndex]) < 0)
                {
                    foundIndex = i;
                }
            }

            if (foundIndex < 0)
            {
                break;
            }

            var resource = state.RuleTeamResources[foundIndex];
            previous = resource;
            AddSeparator(ref hash);
            AddInt(ref hash, (int)resource.Side);
            AddString(ref hash, resource.ResourceId.Value);
            AddInt(ref hash, resource.Current);
            AddInt(ref hash, resource.Max);
        }
    }

    private static int CompareTeamResource(TeamRuleResourceState left, TeamRuleResourceState right)
    {
        var side = left.Side.CompareTo(right.Side);
        return side != 0 ? side : StringComparer.Ordinal.Compare(left.ResourceId.Value, right.ResourceId.Value);
    }

    private static void AddSeparator(ref ulong hash)
    {
        AddByte(ref hash, 0xff);
    }

    private static void AddString(ref ulong hash, string value)
    {
        AddInt(ref hash, value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            AddInt(ref hash, value[i]);
        }
    }

    private static void AddBool(ref ulong hash, bool value)
    {
        AddByte(ref hash, value ? (byte)1 : (byte)0);
    }

    private static void AddInt(ref ulong hash, int value)
    {
        unchecked
        {
            AddByte(ref hash, (byte)value);
            AddByte(ref hash, (byte)(value >> 8));
            AddByte(ref hash, (byte)(value >> 16));
            AddByte(ref hash, (byte)(value >> 24));
        }
    }

    private static void AddLong(ref ulong hash, long value)
    {
        unchecked
        {
            AddByte(ref hash, (byte)value);
            AddByte(ref hash, (byte)(value >> 8));
            AddByte(ref hash, (byte)(value >> 16));
            AddByte(ref hash, (byte)(value >> 24));
            AddByte(ref hash, (byte)(value >> 32));
            AddByte(ref hash, (byte)(value >> 40));
            AddByte(ref hash, (byte)(value >> 48));
            AddByte(ref hash, (byte)(value >> 56));
        }
    }

    private static void AddByte(ref ulong hash, byte value)
    {
        unchecked
        {
            hash ^= value;
            hash *= FnvPrime;
        }
    }
}
