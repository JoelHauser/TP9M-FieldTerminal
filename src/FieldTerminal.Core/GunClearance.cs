using System;
using System.Collections.Generic;

namespace FieldTerminal.Core;

/// <summary>
/// Sprinting swings the handgun up in front of the body, through the place of the tablet. This finds how far left
/// the tablet has to be to stay clear of it, from where the gun really went in the last strides.
/// </summary>
public sealed class GunClearance
{
    public const float HalfWidth = 0.1175f, HalfHeight = 0.080f; // of the tablet
    const float Gap = 0.03f, MostShift = 0.05f, Forget = 0.015f; // metres; Forget is per second

    private float _reach = float.MaxValue;

    /// <summary>How far left the gun came lately, seen at the tablet's distance.</summary>
    public float Reach => _reach;

    /// <param name="gun">Points along the gun from the player's eyes: right, up, forward.</param>
    /// <returns>How far to move the tablet to the right, so 0 or less.</returns>
    public float Shift(IEnumerable<(float X, float Y, float Z)> gun, float tabletX, float tabletY, float tabletZ, float seconds)
    {
        if (_reach < float.MaxValue) _reach += Forget * seconds;
        foreach (var (x, y, z) in gun)
        {
            if (z < 0.08f) continue; // beside or behind the eyes: not in view
            // What counts is what the player sees, so a gun nearer to the eyes covers more.
            float seen = tabletZ / z, height = y * seen;
            if (Math.Abs(height - tabletY) > HalfHeight + Gap) continue;
            _reach = Math.Min(_reach, x * seen);
        }
        return _reach == float.MaxValue ? 0f : Math.Clamp(_reach - Gap - HalfWidth - tabletX, -MostShift, 0f);
    }

    public void Reset() => _reach = float.MaxValue;
}
