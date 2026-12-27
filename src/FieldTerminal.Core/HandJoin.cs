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
    /// <param name="from">Where it comes in from, so that it misses this device's edges.</param>
    public static (float X, float Y, float Z) Beside(float way, (float X, float Y, float Z) from)
    {
        float off = 1f - Smooth((way - 0.40f) / 0.60f);
        return (from.X * off, from.Y * off, from.Z * off);
    }

    private static float Smooth(float t) { t = Math.Clamp(t, 0f, 1f); return t * t * (3f - 2f * t); }
}
