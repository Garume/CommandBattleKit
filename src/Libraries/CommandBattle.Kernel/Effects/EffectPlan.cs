using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public readonly struct EffectPlan
{
    private readonly IReadOnlyList<EffectNode>? _effects;
    private readonly EffectNode _first;
    private readonly EffectNode _second;
    private readonly EffectNode _third;
    private readonly EffectNode _fourth;
    private readonly EffectNode _fifth;

    public EffectPlan(IReadOnlyList<EffectNode> effects)
    {
        _effects = effects;
        _first = default;
        _second = default;
        _third = default;
        _fourth = default;
        _fifth = default;
        Count = effects.Count;
    }

    private EffectPlan(int count, EffectNode first, EffectNode second = default, EffectNode third = default, EffectNode fourth = default, EffectNode fifth = default)
    {
        _effects = null;
        _first = first;
        _second = second;
        _third = third;
        _fourth = fourth;
        _fifth = fifth;
        Count = count;
    }

    public int Count { get; }

    public EffectNode this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            if (_effects is not null)
            {
                return _effects[index];
            }

            return index switch
            {
                0 => _first,
                1 => _second,
                2 => _third,
                3 => _fourth,
                4 => _fifth,
                _ => throw new ArgumentOutOfRangeException(nameof(index))
            };
        }
    }

    public static EffectPlan One(EffectNode first) => new(1, first);

    public static EffectPlan Two(EffectNode first, EffectNode second) => new(2, first, second);

    public static EffectPlan Three(EffectNode first, EffectNode second, EffectNode third) => new(3, first, second, third);

    public static EffectPlan Four(EffectNode first, EffectNode second, EffectNode third, EffectNode fourth) => new(4, first, second, third, fourth);

    public static EffectPlan Five(EffectNode first, EffectNode second, EffectNode third, EffectNode fourth, EffectNode fifth) => new(5, first, second, third, fourth, fifth);
}
