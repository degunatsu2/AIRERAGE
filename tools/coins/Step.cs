using System.Numerics;
using System.Text.RegularExpressions;
using Airerage.Core.Input;
using Airerage.Core.Simulation;

namespace CoinRoutes;

/// <summary>
/// 操作 1 つ。「押す物:ティック」か「押す物@条件」。押す物は L・R・U・D（方向）、J（ジャンプ）、N（何も押さない）、W(x,y)（その点へワイヤー）。
/// hop(x,y) は (x,y) の足場へ跳ぶ（上りが終わったところで、届かなければ空中ジャンプ）。to(x,y) は跳ばずに、空中の向きだけで (x,y) へ寄せる。
/// 条件は x12・y5（そこを通り過ぎるまで）、land（着地）、apex（上りが終わる）、air（足が離れる）、wall（壁に触れる）。
/// </summary>
public sealed class Step
{
    private static readonly Regex Form = new(@"^(?<keys>[LRUDJN]*)(W\((?<ax>[-\d.]+),(?<ay>[-\d.]+)\))?(?<keys2>[LRUDJ]*)(:(?<ticks>\d+)|@(?<cond>[a-z]+)(?<value>[-\d.]*))$");
    private static readonly Regex Goal = new(@"^(?<kind>hop|to)\((?<x>[-\d.]+),(?<y>[-\d.]+)\)$");
    private const int MaxTicks = 600;

    public bool Wire;
    public int Limit;
    private Vector2 _aim;
    private float _x;
    private float _y;
    private bool _jump;
    private string _condition;
    private float _value;
    private bool _pressed;
    private bool _goal;
    private bool _hop;
    private int _tick;
    private float _side;

    /// <summary>地形（hop が、足場の下に入らないように端を回り込むのに使う）。</summary>
    public Geometry Stage;

    public static Step Parse(string token)
    {
        Match goal = Goal.Match(token);
        if (goal.Success)
        {
            return new Step
            {
                _goal = true, _hop = goal.Groups["kind"].Value == "hop", Limit = 150,
                _aim = new Vector2(StagePlan.Number(goal.Groups["x"].Value), StagePlan.Number(goal.Groups["y"].Value)),
            };
        }
        Match m = Form.Match(token);
        if (!m.Success)
        {
            throw new FormatException($"操作の書き方が違う: {token}");
        }
        string keys = m.Groups["keys"].Value + m.Groups["keys2"].Value;
        var step = new Step
        {
            Wire = m.Groups["ax"].Success,
            _x = (keys.Contains('R') ? 1f : 0f) - (keys.Contains('L') ? 1f : 0f),
            _y = (keys.Contains('U') ? 1f : 0f) - (keys.Contains('D') ? 1f : 0f),
            _jump = keys.Contains('J'),
            Limit = m.Groups["ticks"].Success ? int.Parse(m.Groups["ticks"].Value) : MaxTicks,
            _condition = m.Groups["cond"].Success ? m.Groups["cond"].Value : null,
        };
        if (step.Wire)
        {
            step._aim = new Vector2(StagePlan.Number(m.Groups["ax"].Value), StagePlan.Number(m.Groups["ay"].Value));
        }
        if (m.Groups["value"].Length > 0)
        {
            step._value = StagePlan.Number(m.Groups["value"].Value);
        }
        return step;
    }

    public PlayerInput Input(in CharacterState state, float range)
    {
        if (_goal)
        {
            return Steer(state);
        }
        InputButtons buttons = InputButtons.None;
        if (_jump && !_pressed)
        {
            buttons |= InputButtons.Jump;
            _pressed = true;
        }
        if (Wire)
        {
            buttons |= InputButtons.Wire;
        }
        float length = MathF.Sqrt(_x * _x + _y * _y);
        PlayerInput input = PlayerInput.FromAxes(length > 0f ? _x / length : 0f, length > 0f ? _y / length : 0f, buttons);
        if (!Wire)
        {
            return input;
        }
        Vector2 to = _aim - new Vector2(state.Position.X, state.Position.Y);
        return input.WithAim(to, to.Length() / range);
    }

    // 足場へ跳ぶ・寄せる。止まるまでの距離を見て、早めに離す。
    private PlayerInput Steer(in CharacterState state)
    {
        float goal = _aim.X;
        if (_hop && state.Position.Y < _aim.Y - 0.02f)
        {
            // まだ足場の上の面より下: 足場の端の外で上る。
            foreach (var box in Stage.Terrain.Boxes)
            {
                if (MathF.Abs(box.Max.Y - (_aim.Y - 0.9f)) < 0.2f && box.Min.X <= _aim.X && box.Max.X >= _aim.X)
                {
                    float left = box.Min.X - 0.5f;
                    float right = box.Max.X + 0.5f;
                    if (_side == 0f)
                    {
                        _side = MathF.Abs(state.Position.X - left) < MathF.Abs(state.Position.X - right) ? -1f : 1f;
                    }
                    goal = _side < 0f ? MathF.Min(left, goal) : MathF.Max(right, goal);
                }
            }
        }
        float dx = goal - state.Position.X;
        float brake = state.Velocity.X * MathF.Abs(state.Velocity.X) / (2f * 36f);
        float wanted = dx - brake;
        float x = MathF.Abs(wanted) < 0.15f ? 0f : MathF.Sign(wanted);
        InputButtons buttons = InputButtons.None;
        if (_hop && (_tick == 0 || (!_pressed && state.Velocity.Y <= 0.5f && _tick > 4 && state.Position.Y < _aim.Y + 0.6f)))
        {
            buttons = InputButtons.Jump;
            _pressed = _tick > 0;
        }
        _tick++;
        return PlayerInput.FromAxes(x, 0f, buttons);
    }

    public bool Done(in CharacterState before, in CharacterState after)
    {
        if (_goal)
        {
            return (after.Grounded && !before.Grounded)
                || (!_hop && Vector2.Distance(new Vector2(after.Position.X, after.Position.Y), _aim) < 0.6f);
        }
        switch (_condition)
        {
            case null: return false;
            case "x": return (before.Position.X - _value) * (after.Position.X - _value) <= 0f;
            case "y": return (before.Position.Y - _value) * (after.Position.Y - _value) <= 0f;
            case "land": return after.Grounded && !before.Grounded;
            case "air": return !after.Grounded;
            case "apex": return before.Velocity.Y > 0f && after.Velocity.Y <= 0f;
            case "wall": return after.WallSide != 0;
            default: throw new FormatException($"条件が違う: {_condition}");
        }
    }
}
