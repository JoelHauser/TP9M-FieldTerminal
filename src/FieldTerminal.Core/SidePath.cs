using System;

namespace FieldTerminal.Core;

/// <summary>
/// From beside the handgun to the belt. The two-handed way there starts higher and in the middle, where the gun is,
/// so with one hand the tablet goes straight down on its own side and only moves in under the gun hand.
/// </summary>
public static class SidePath
{
    private const float MovesIn = 0.65f; // how far down it is before it may move sideways

    /// <param name="twoHands">Where the tablet would be now on the two-handed way.</param>
    /// <param name="hold">The start of that way.</param>
    /// <param name="belt">The end of it.</param>
    /// <param name="side">Where the tablet is held beside the gun.</param>
    public static Pose At(Pose twoHands, Pose hold, Pose belt, Pose side)
    {
        float down = Math.Clamp((hold.Y - twoHands.Y) / (hold.Y - belt.Y), 0f, 1f);
        float inward = Math.Clamp((down - MovesIn) / (1f - MovesIn), 0f, 1f);
        inward = inward * inward * (3f - 2f * inward);
        return Pose.Lerp(side, twoHands, down) with
        {
            X = side.X + (belt.X - side.X) * inward,
            Y = side.Y + (Math.Min(twoHands.Y, belt.Y + (side.Y - belt.Y) * (1f - down)) - side.Y) * down,
            Grip = twoHands.Grip, Weight = twoHands.Weight, Belt = twoHands.Belt,
        };
    }
}
