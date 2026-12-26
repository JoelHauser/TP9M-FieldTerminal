using System;

namespace FieldTerminal.Core;

/// <summary>The brightness the player picks with the keys: 1 is normal.</summary>
public static class ScreenLight
{
    public const float Least = 0.4f, Most = 3f;

    /// <summary>One press: a tenth up or down, on whole tenths.</summary>
    public static float Step(float now, int direction)
    {
        float tenths = now * 10f;
        // A value typed into the settings, such as 1.25, first goes to the next whole tenth.
        float next = direction > 0 ? MathF.Floor(tenths + 0.01f) + 1f : MathF.Ceiling(tenths - 0.01f) - 1f;
        return Math.Clamp(next / 10f, Least, Most);
    }

    public static string Text(float now) => $"Brightness {MathF.Round(now * 100f):0}%";
}
