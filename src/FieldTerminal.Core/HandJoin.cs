using System;

namespace FieldTerminal.Core;

/// <summary>
/// The right hand on its way to the PDA. It comes to beside the case first, open, slides in around the edge and only
/// then closes, so it never goes through the case. Letting go is the same way back.
/// </summary>
public static class HandJoin
{
    /// <summary>How far the arm has left what it did before, 0 to 1.</summary>
    public static float Reach(float way) => Smooth(way / 0.55f);
    public static float Grip(float way) => Smooth((way - 0.58f) / 0.42f);
    /// <summary>How far beside its place on the case the hand is, in metres, as the player sees the PDA.</summary>
    public static (float X, float Y, float Z) Beside(float way)
    {
        float off = 1f - Smooth((way - 0.40f) / 0.60f);
        return (0.105f * off, -0.030f * off, 0.004f * off);
    }

    private static float Smooth(float t) { t = Math.Clamp(t, 0f, 1f); return t * t * (3f - 2f * t); }
}
