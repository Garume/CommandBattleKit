using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly struct TeamResourceSnapshot : IReadOnlyDictionary<TeamSide, int>
{
    private static readonly TeamSide[] EmptyKeys = [];
    private static readonly TeamSide[] HeroesOnlyKeys = [TeamSide.Heroes];
    private static readonly TeamSide[] EnemiesOnlyKeys = [TeamSide.Enemies];
    private static readonly TeamSide[] AllKeys = [TeamSide.Heroes, TeamSide.Enemies];

    private readonly bool _hasHeroes;
    private readonly int _heroes;
    private readonly bool _hasEnemies;
    private readonly int _enemies;

    private TeamResourceSnapshot(bool hasHeroes, int heroes, bool hasEnemies, int enemies)
    {
        _hasHeroes = hasHeroes;
        _heroes = heroes;
        _hasEnemies = hasEnemies;
        _enemies = enemies;
    }

    public int Count => (_hasHeroes ? 1 : 0) + (_hasEnemies ? 1 : 0);

    public IEnumerable<TeamSide> Keys
    {
        get
        {
            if (Count == 0)
            {
                return EmptyKeys;
            }

            return _hasHeroes && _hasEnemies
                ? AllKeys
                : _hasHeroes ? HeroesOnlyKeys : EnemiesOnlyKeys;
        }
    }

    public ValueEnumerable Values => new(_hasHeroes, _heroes, _hasEnemies, _enemies);

    IEnumerable<int> IReadOnlyDictionary<TeamSide, int>.Values => Values;

    public int this[TeamSide key] => TryGetValue(key, out var value)
        ? value
        : throw new KeyNotFoundException($"Team resource '{key}' was not found.");

    public bool ContainsKey(TeamSide key) => key switch
    {
        TeamSide.Heroes => _hasHeroes,
        TeamSide.Enemies => _hasEnemies,
        _ => false
    };

    public bool TryGetValue(TeamSide key, out int value)
    {
        switch (key)
        {
            case TeamSide.Heroes when _hasHeroes:
                value = _heroes;
                return true;
            case TeamSide.Enemies when _hasEnemies:
                value = _enemies;
                return true;
            default:
                value = 0;
                return false;
        }
    }

    public bool TryCopyKeysTo(Span<TeamSide> destination)
    {
        if (destination.Length < Count)
        {
            return false;
        }

        var index = 0;
        if (_hasHeroes)
        {
            destination[index++] = TeamSide.Heroes;
        }

        if (_hasEnemies)
        {
            destination[index] = TeamSide.Enemies;
        }

        return true;
    }

    public bool TryCopyValuesTo(Span<int> destination)
    {
        if (destination.Length < Count)
        {
            return false;
        }

        var index = 0;
        if (_hasHeroes)
        {
            destination[index++] = _heroes;
        }

        if (_hasEnemies)
        {
            destination[index] = _enemies;
        }

        return true;
    }

    public bool TryCopyTo(Span<KeyValuePair<TeamSide, int>> destination)
    {
        if (destination.Length < Count)
        {
            return false;
        }

        var index = 0;
        if (_hasHeroes)
        {
            destination[index++] = new KeyValuePair<TeamSide, int>(TeamSide.Heroes, _heroes);
        }

        if (_hasEnemies)
        {
            destination[index] = new KeyValuePair<TeamSide, int>(TeamSide.Enemies, _enemies);
        }

        return true;
    }

    public Enumerator GetEnumerator() => new(_hasHeroes, _heroes, _hasEnemies, _enemies);

    IEnumerator<KeyValuePair<TeamSide, int>> IEnumerable<KeyValuePair<TeamSide, int>>.GetEnumerator() => GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public static TeamResourceSnapshot From(IReadOnlyDictionary<TeamSide, int> resources)
    {
        if (resources.Count == 0)
        {
            return default;
        }

        var hasHeroes = resources.TryGetValue(TeamSide.Heroes, out var heroes);
        var hasEnemies = resources.TryGetValue(TeamSide.Enemies, out var enemies);
        return hasHeroes || hasEnemies
            ? new TeamResourceSnapshot(hasHeroes, heroes, hasEnemies, enemies)
            : default;
    }

    public static TeamResourceSnapshot Create(bool hasHeroes, int heroes, bool hasEnemies, int enemies)
    {
        return hasHeroes || hasEnemies
            ? new TeamResourceSnapshot(hasHeroes, heroes, hasEnemies, enemies)
            : default;
    }

    public readonly struct ValueEnumerable : IEnumerable<int>
    {
        private readonly bool _hasHeroes;
        private readonly int _heroes;
        private readonly bool _hasEnemies;
        private readonly int _enemies;

        internal ValueEnumerable(bool hasHeroes, int heroes, bool hasEnemies, int enemies)
        {
            _hasHeroes = hasHeroes;
            _heroes = heroes;
            _hasEnemies = hasEnemies;
            _enemies = enemies;
        }

        public ValueEnumerator GetEnumerator() => new(_hasHeroes, _heroes, _hasEnemies, _enemies);

        IEnumerator<int> IEnumerable<int>.GetEnumerator() => GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public struct ValueEnumerator : IEnumerator<int>
    {
        private readonly bool _hasHeroes;
        private readonly int _heroes;
        private readonly bool _hasEnemies;
        private readonly int _enemies;
        private int _index;

        internal ValueEnumerator(bool hasHeroes, int heroes, bool hasEnemies, int enemies)
        {
            _hasHeroes = hasHeroes;
            _heroes = heroes;
            _hasEnemies = hasEnemies;
            _enemies = enemies;
            _index = -1;
            Current = default;
        }

        public int Current { get; private set; }

        object System.Collections.IEnumerator.Current => Current;

        public bool MoveNext()
        {
            while (true)
            {
                _index++;
                switch (_index)
                {
                    case 0 when _hasHeroes:
                        Current = _heroes;
                        return true;
                    case 1 when _hasEnemies:
                        Current = _enemies;
                        return true;
                    case >= 2:
                        return false;
                }
            }
        }

        public void Reset()
        {
            _index = -1;
            Current = default;
        }

        public void Dispose()
        {
        }
    }

    public struct Enumerator : IEnumerator<KeyValuePair<TeamSide, int>>
    {
        private readonly bool _hasHeroes;
        private readonly int _heroes;
        private readonly bool _hasEnemies;
        private readonly int _enemies;
        private int _index;

        internal Enumerator(bool hasHeroes, int heroes, bool hasEnemies, int enemies)
        {
            _hasHeroes = hasHeroes;
            _heroes = heroes;
            _hasEnemies = hasEnemies;
            _enemies = enemies;
            _index = -1;
            Current = default;
        }

        public KeyValuePair<TeamSide, int> Current { get; private set; }

        object System.Collections.IEnumerator.Current => Current;

        public bool MoveNext()
        {
            while (true)
            {
                _index++;
                switch (_index)
                {
                    case 0 when _hasHeroes:
                        Current = new KeyValuePair<TeamSide, int>(TeamSide.Heroes, _heroes);
                        return true;
                    case 1 when _hasEnemies:
                        Current = new KeyValuePair<TeamSide, int>(TeamSide.Enemies, _enemies);
                        return true;
                    case >= 2:
                        return false;
                }
            }
        }

        public void Reset()
        {
            _index = -1;
            Current = default;
        }

        public void Dispose()
        {
        }
    }
}
