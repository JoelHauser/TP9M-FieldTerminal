using System;

namespace FieldTerminal.Core;

/// <summary>How close the PDA is held to the eyes: 0 is the usual hold, 1 as close as it goes. The arms follow the wheel without a jerk.</summary>
public sealed class HoldDistance
{
    private const float Rate = 11f; // nine tenths there after about a third of a second
    private float _speed;

    public float Now { get; private set; }

    /// <summary>For taking the PDA out: it comes straight to where it was held last.</summary>
    public void Set(float wanted) => (Now, _speed) = (Math.Clamp(wanted, 0f, 1f), 0f);

    public void Update(float wanted, float seconds)
    {
        if (seconds <= 0f) return;
        // A spring that never swings past its goal, and ends in the same place at any frame rate.
        float goal = Math.Clamp(wanted, 0f, 1f), off = Now - goal, change = (_speed + Rate * off) * seconds, left = MathF.Exp(-Rate * seconds);
        _speed = (_speed - Rate * change) * left;
        Now = Math.Clamp(goal + (off + change) * left, 0f, 1f);
    }

    /// <summary>Where the wheel wants it.</summary>
    public static float Turned(float wanted, float notches, float step) => MathF.Round(Math.Clamp(wanted + notches * step, 0f, 1f), 2);
}
