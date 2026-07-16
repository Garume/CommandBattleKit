using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using MessagePack;

namespace CommandBattle.Kernel;

public struct EffectPlanBuilder
{
    private readonly BattleState _state;
    private List<EffectNode>? _overflow;
    private EffectNode _first;
    private EffectNode _second;
    private EffectNode _third;
    private EffectNode _fourth;
    private EffectNode _fifth;

    public EffectPlanBuilder(BattleState state)
    {
        _state = state;
        _overflow = null;
        _first = default;
        _second = default;
        _third = default;
        _fourth = default;
        _fifth = default;
        Count = 0;
    }

    public int Count { get; private set; }

    public void Add(EffectNode effect)
    {
        if (_overflow is not null)
        {
            _overflow.Add(effect);
            Count++;
            return;
        }

        switch (Count)
        {
            case 0:
                _first = effect;
                break;
            case 1:
                _second = effect;
                break;
            case 2:
                _third = effect;
                break;
            case 3:
                _fourth = effect;
                break;
            case 4:
                _fifth = effect;
                break;
            default:
                _overflow = _state.ReuseEffectBuffer(6);
                _overflow.Add(_first);
                _overflow.Add(_second);
                _overflow.Add(_third);
                _overflow.Add(_fourth);
                _overflow.Add(_fifth);
                _overflow.Add(effect);
                Count++;
                return;
        }

        Count++;
    }

    public readonly EffectPlan ToPlan()
    {
        if (_overflow is not null)
        {
            return new EffectPlan(_overflow);
        }

        return Count switch
        {
            0 => default,
            1 => EffectPlan.One(_first),
            2 => EffectPlan.Two(_first, _second),
            3 => EffectPlan.Three(_first, _second, _third),
            4 => EffectPlan.Four(_first, _second, _third, _fourth),
            5 => EffectPlan.Five(_first, _second, _third, _fourth, _fifth),
            _ => throw new InvalidOperationException("Effect plan overflow storage is missing.")
        };
    }
}
