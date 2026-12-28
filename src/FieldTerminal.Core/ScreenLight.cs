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

    /// <summary>The exposure of an ordinary day outside, as eye adaptation sets it.</summary>
    public const float Usual = 0.9f;

    /// <summary>
    /// How strongly the game's picture effects brighten the view right now, or null when nobody can tell. The game keeps its exposure between two limits. A mod with its own
    /// eye adaptation, such as CloudSix, sets both to the same value, and that is then the exposure. That of the game itself cannot be asked, and a guess did more harm than good.
    /// </summary>
    public static float? Exposure(float lower, float upper) => lower > 0.01f && MathF.Abs(upper - lower) < 0.0005f ? lower : null;

    public static string Text(float now) => $"Brightness {MathF.Round(now * 100f):0}%";
}
