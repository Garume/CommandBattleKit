using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

internal sealed class TeamResourceState : IReadOnlyDictionary<TeamSide, int>
{
    private static readonly TeamSide[] EmptyKeys = [];
    private static readonly TeamSide[] HeroesOnlyKeys = [TeamSide.Heroes];
    private static readonly TeamSide[] EnemiesOnlyKeys = [TeamSide.Enemies];
    private static readonly TeamSide[] AllKeys = [TeamSide.Heroes, TeamSide.Enemies];

    private bool _hasHeroes;
    private int _heroes;
    private bool _hasEnemies;
    private int _enemies;

    public TeamResourceState(IReadOnlyDictionary<TeamSide, int> source)
    {
        _hasHeroes = source.TryGetValue(TeamSide.Heroes, out _heroes);
        _hasEnemies = source.TryGetValue(TeamSide.Enemies, out _enemies);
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

    public TeamResourceSnapshot.ValueEnumerable Values => new(_hasHeroes, _heroes, _hasEnemies, _enemies);

    IEnumerable<int> IReadOnlyDictionary<TeamSide, int>.Values => Values;

    public int this[TeamSide key]
    {
        get => TryGetValue(key, out var value)
            ? value
            : throw new KeyNotFoundException($"Team resource '{key}' was not found.");
        set
        {
            switch (key)
            {
                case TeamSide.Heroes:
                    _hasHeroes = true;
                    _heroes = value;
                    break;
                case TeamSide.Enemies:
                    _hasEnemies = true;
                    _enemies = value;
                    break;
                default:
                    throw new KeyNotFoundException($"Team resource '{key}' is not supported.");
            }
        }
    }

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

    public TeamResourceSnapshot ToSnapshot()
    {
        return TeamResourceSnapshot.From(this);
    }

    public Enumerator GetEnumerator() => new(_hasHeroes, _heroes, _hasEnemies, _enemies);

    IEnumerator<KeyValuePair<TeamSide, int>> IEnumerable<KeyValuePair<TeamSide, int>>.GetEnumerator() => GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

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
