using System;
using System.Collections.Generic;

namespace FieldTerminal.Core;

/// <summary>
/// Sprinting swings the handgun up in front of the body, through the place of the PDA. This finds how far left
/// the PDA has to be to stay clear of it, from where the gun really went in the last strides.
/// </summary>
public sealed class GunClearance
{
    public const float HalfHeight = 0.080f;
    /// <summary>Of the device.</summary>
    public float HalfWidth { get; set; } = 0.1175f;
    const float Gap = 0.03f, MostShift = 0.05f, Forget = 0.015f; // metres; Forget is per second

    private float _reach = float.MaxValue;

    /// <summary>How far left the gun came lately, seen at the PDA's distance.</summary>
    public float Reach => _reach;

    /// <param name="gun">Points along the gun from the player's eyes: right, up, forward.</param>
    /// <returns>How far to move the PDA to the right, so 0 or less.</returns>
    public float Shift(IEnumerable<(float X, float Y, float Z)> gun, float deviceX, float deviceY, float deviceZ, float seconds)
    {
        if (_reach < float.MaxValue) _reach += Forget * seconds;
        foreach (var (x, y, z) in gun)
        {
            if (z < 0.08f) continue; // beside or behind the eyes: not in view
            // What counts is what the player sees, so a gun nearer to the eyes covers more.
            float seen = deviceZ / z, height = y * seen;
            if (Math.Abs(height - deviceY) > HalfHeight + Gap) continue;
            _reach = Math.Min(_reach, x * seen);
        }
        return _reach == float.MaxValue ? 0f : Math.Clamp(_reach - Gap - HalfWidth - deviceX, -MostShift, 0f);
    }

    public void Reset() => _reach = float.MaxValue;
}
