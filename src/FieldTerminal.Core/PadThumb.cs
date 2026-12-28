using System;

namespace FieldTerminal.Core;

/// <summary>
/// The right thumb on the pad. It has a place on the pad, a height above it and a push, and all three follow what is
/// wanted like a heavy thing on a spring: nothing starts or stops at once. Keys send it to a side of the pad, and the
/// mouse moves it around with the pointer.
/// </summary>
public sealed class PadThumb
{
    // How eagerly it follows. A spring like this is nine tenths there after 3.9 divided by the number, in seconds.
    private const float LiftRate = 19f, SettleRate = 9f, MoveRate = 20f, DownRate = 34f, UpRate = 25f, StrollRate = 6f;
    private const float Arrived = 0.94f, Near = 0.16f, HoldFor = 0.05f, Linger = 1.1f;

    /// <summary>The last part of the way down, where the pad moves with the thumb.</summary>
    private const float Touch = 0.80f;

    private float _x, _y, _lift, _push, _xs, _ys, _ls, _ps;
    private float _toX, _toY, _idle = Linger, _held;
    private float _mouseX, _mouseY, _slideX, _slideY;
    private bool _pressing, _down;
    private (float X, float Y)? _strolls;

    /// <summary>Where it is on the pad: 0, 0 is OK, 1 the right or upper arrow.</summary>
    public float X => _x;
    public float Y => _y;
    /// <summary>0: on its rest on the case, 1: over the pad.</summary>
    public float Lift => Math.Clamp(_lift, 0f, 1f);
    /// <summary>0: over the pad, 1: the pad is all the way down.</summary>
    public float Push => Math.Clamp(_push, 0f, 1f);
    /// <summary>How far the pad itself is down.</summary>
    public float Depth => Math.Clamp((Push - Touch) / (1f - Touch), 0f, 1f);

    public ThumbSpot Spot { get; private set; } = ThumbSpot.Ok;
    /// <summary>The pad is down and is kept down.</summary>
    public bool IsDown => _down;
    /// <summary>A press was asked for and has not arrived yet.</summary>
    public bool IsOnItsWay => _pressing && !_down;
    public bool IsIdle => !_pressing && _lift < 0.01f && _push < 0.01f;

    public void Start(ThumbSpot spot)
    {
        Spot = spot;
        (_toX, _toY) = spot switch
        {
            ThumbSpot.Up => (0f, 1f), ThumbSpot.Down => (0f, -1f), ThumbSpot.Left => (-1f, 0f), ThumbSpot.Right => (1f, 0f), _ => (0f, 0f),
        };
        _pressing = true;
        _down = false;
        _idle = 0f;
    }

    /// <summary>Presses where the thumb is, for a click of the mouse.</summary>
    public void StartHere()
    {
        Start(ThumbSpot.Ok);
        (_toX, _toY) = (_x, _y);
    }

    /// <summary>The pointer moved: the thumb leans the same way, and further the faster it goes. In pads per second.</summary>
    public void Steer(float x, float y)
    {
        _mouseX = x;
        _mouseY = y;
        if (x != 0f || y != 0f) _idle = 0f;
    }

    /// <summary>With nothing to do it goes here on the pad, slowly and without pressing. Null: it rests on the case.</summary>
    public void Stroll((float X, float Y)? to) => _strolls = to;

    /// <summary>Back to its rest. A press that has not arrived is not made.</summary>
    public void Cancel()
    {
        _pressing = _down = false;
        _idle = Linger;
        _mouseX = _mouseY = 0f;
    }

    public void Reset()
    {
        _x = _y = _lift = _push = _xs = _ys = _ls = _ps = _slideX = _slideY = 0f;
        _strolls = null;
        Cancel();
    }

    /// <param name="keep">The key or mouse button is still held, so the thumb stays down.</param>
    /// <returns>True in the one frame in which the pad arrives at the bottom.</returns>
    public bool Update(float seconds, bool keep = false)
    {
        bool arrived = false;
        // Small steps, so that a slow frame ends in the same place as several quick ones.
        for (float left = Math.Clamp(seconds, 0f, 0.25f); left > 0f; left -= 0.004f) arrived |= Step(Math.Min(left, 0.004f), keep);
        return arrived;
    }

    private bool Step(float dt, bool keep)
    {
        bool arrived = false;
        // How far the mouse has pushed it to one side. It comes back to the middle when the mouse rests.
        float ease = 1f - MathF.Exp(-10f * dt), speed = MathF.Sqrt(_mouseX * _mouseX + _mouseY * _mouseY), lean = speed < 0.001f ? 0f : 0.85f * MathF.Tanh(speed) / speed;
        _slideX += (_mouseX * lean - _slideX) * ease;
        _slideY += (_mouseY * lean - _slideY) * ease;
        bool steered = !_pressing && _slideX * _slideX + _slideY * _slideY > 0.0004f;

        float toX = _pressing ? _toX : _slideX, toY = _pressing ? _toY : _slideY;
        bool over = _pressing || _idle < Linger, strolls = !over && _strolls != null;
        if (!over) (toX, toY) = _strolls ?? (0f, 0f);
        Follow(ref _lift, ref _ls, over || strolls ? 1f : 0f, over ? LiftRate : SettleRate, dt);
        Follow(ref _x, ref _xs, toX, strolls ? StrollRate : MoveRate, dt);
        Follow(ref _y, ref _ys, toY, strolls ? StrollRate : MoveRate, dt);

        bool there = _lift > 0.86f && (_x - toX) * (_x - toX) + (_y - toY) * (_y - toY) < Near * Near;
        // Steering, it lies on the pad without pressing it in.
        float push = _pressing ? there || _down ? 1f : 0f : steered && _lift > 0.86f ? 0.72f : 0f;
        Follow(ref _push, ref _ps, push, push > _push ? DownRate : UpRate, dt);

        if (_pressing && !_down && _push >= Arrived)
        {
            _down = arrived = true;
            _held = 0f;
        }
        else if (_down)
        {
            _held += dt;
            if (!keep && _held >= HoldFor) _pressing = _down = false;
        }
        if (!_pressing) _idle += dt;
        return arrived;
    }

    /// <summary>A spring that never swings past its goal.</summary>
    private static void Follow(ref float value, ref float speed, float goal, float rate, float dt)
    {
        float off = value - goal, change = (speed + rate * off) * dt, left = MathF.Exp(-rate * dt);
        speed = (speed - rate * change) * left;
        value = goal + (off + change) * left;
    }
}
