using MessagePack;
using MessagePack.Formatters;

namespace CommandBattle.Kernel;

internal static class KernelMessagePackFormatterHelpers
{
    public static readonly TeamResourceSnapshot EmptyTeamResources = default;

    public static void Serialize<T>(ref MessagePackWriter writer, T value, MessagePackSerializerOptions options)
    {
        options.Resolver.GetFormatterWithVerify<T>().Serialize(ref writer, value, options);
    }

    public static T Deserialize<T>(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        return options.Resolver.GetFormatterWithVerify<T>().Deserialize(ref reader, options);
    }

    public static void SerializeNullable<T>(ref MessagePackWriter writer, T? value, MessagePackSerializerOptions options)
        where T : struct
    {
        options.Resolver.GetFormatterWithVerify<T?>().Serialize(ref writer, value, options);
    }

    public static T? DeserializeNullable<T>(ref MessagePackReader reader, MessagePackSerializerOptions options)
        where T : struct
    {
        return options.Resolver.GetFormatterWithVerify<T?>().Deserialize(ref reader, options);
    }

    public static void SerializeReference<T>(ref MessagePackWriter writer, T? value, MessagePackSerializerOptions options)
        where T : class
    {
        if (value is null)
        {
            writer.WriteNil();
            return;
        }

        options.Resolver.GetFormatterWithVerify<T>().Serialize(ref writer, value, options);
    }

    public static T? DeserializeReference<T>(ref MessagePackReader reader, MessagePackSerializerOptions options)
        where T : class
    {
        if (reader.TryReadNil())
        {
            return null;
        }

        return options.Resolver.GetFormatterWithVerify<T>().Deserialize(ref reader, options);
    }

    public static void SerializeList<T>(ref MessagePackWriter writer, IReadOnlyList<T>? values, MessagePackSerializerOptions options)
    {
        if (values is null)
        {
            writer.WriteNil();
            return;
        }

        writer.WriteArrayHeader(values.Count);
        var formatter = options.Resolver.GetFormatterWithVerify<T>();
        for (var i = 0; i < values.Count; i++)
        {
            formatter.Serialize(ref writer, values[i], options);
        }
    }

    public static IReadOnlyList<T> DeserializeList<T>(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return Array.Empty<T>();
        }

        var count = reader.ReadArrayHeader();
        if (count == 0)
        {
            return Array.Empty<T>();
        }

        var formatter = options.Resolver.GetFormatterWithVerify<T>();
        var values = new T[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = formatter.Deserialize(ref reader, options);
        }

        return values;
    }

    public static void SerializeTeamResources(
        ref MessagePackWriter writer,
        TeamResourceSnapshot resources,
        MessagePackSerializerOptions options)
    {
        var count = 0;
        var hasHeroes = resources.TryGetValue(TeamSide.Heroes, out var heroes);
        if (hasHeroes)
        {
            count++;
        }

        var hasEnemies = resources.TryGetValue(TeamSide.Enemies, out var enemies);
        if (hasEnemies)
        {
            count++;
        }

        SerializeTeamResourcesCore(ref writer, hasHeroes, heroes, hasEnemies, enemies, options);
    }

    public static void SerializeTeamResources(
        ref MessagePackWriter writer,
        IReadOnlyDictionary<TeamSide, int>? resources,
        MessagePackSerializerOptions options)
    {
        if (resources is null)
        {
            writer.WriteNil();
            return;
        }

        var count = 0;
        var hasHeroes = resources.TryGetValue(TeamSide.Heroes, out var heroes);
        if (hasHeroes)
        {
            count++;
        }

        var hasEnemies = resources.TryGetValue(TeamSide.Enemies, out var enemies);
        if (hasEnemies)
        {
            count++;
        }

        SerializeTeamResourcesCore(ref writer, hasHeroes, heroes, hasEnemies, enemies, options);
    }

    private static void SerializeTeamResourcesCore(
        ref MessagePackWriter writer,
        bool hasHeroes,
        int heroes,
        bool hasEnemies,
        int enemies,
        MessagePackSerializerOptions options)
    {
        var count = (hasHeroes ? 1 : 0) + (hasEnemies ? 1 : 0);
        writer.WriteMapHeader(count);
        if (hasHeroes)
        {
            Serialize(ref writer, TeamSide.Heroes, options);
            writer.Write(heroes);
        }

        if (hasEnemies)
        {
            Serialize(ref writer, TeamSide.Enemies, options);
            writer.Write(enemies);
        }
    }

    public static TeamResourceSnapshot DeserializeTeamResources(ref MessagePackReader reader, MessagePackSerializerOptions options)
    {
        if (reader.TryReadNil())
        {
            return EmptyTeamResources;
        }

        var count = reader.ReadMapHeader();
        if (count == 0)
        {
            return EmptyTeamResources;
        }

        var hasHeroes = false;
        var heroes = 0;
        var hasEnemies = false;
        var enemies = 0;
        for (var i = 0; i < count; i++)
        {
            var side = Deserialize<TeamSide>(ref reader, options);
            var value = reader.ReadInt32();
            switch (side)
            {
                case TeamSide.Heroes:
                    hasHeroes = true;
                    heroes = value;
                    break;
                case TeamSide.Enemies:
                    hasEnemies = true;
                    enemies = value;
                    break;
            }
        }

        return TeamResourceSnapshot.Create(hasHeroes, heroes, hasEnemies, enemies);
    }
}
