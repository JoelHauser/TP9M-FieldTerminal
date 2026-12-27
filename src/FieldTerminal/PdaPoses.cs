using FieldTerminal.Core;

namespace FieldTerminal;

/// <summary>
/// Key poses of the PDA's middle, in metres and degrees from the player's view. Poses out of view follow the body
/// instead of the head, so looking down does not bring the PDA back into view. The left hand always keeps the same grip.
/// </summary>
internal static class PdaPoses
{
    // Where the right wrist is while aiming a pistol (measured in raid). The real wrist moves Aim with it.
    public const float AimWristX = 0.045f, AimWristY = -0.119f, AimWristZ = 0.274f;

    public static readonly Pose Hold = At(0f, -0.032f, 0.245f, 7f, 0f, 0f);
    // As close as it comes: the screen fills the view. How far that is depends on the game's field of view.
    private const float NearZ = 0.137f, NearTan = 0.6371f; // at 65 degrees
    private static readonly Pose Near = At(0f, -0.014f, NearZ, 5f, 0f, 0f);

    /// <summary>The same pose, closer to the eyes. Out of view nothing changes, so the way in and out stays one movement.</summary>
    /// <param name="near">0: as it is, 1: as close as it goes.</param>
    /// <param name="high">Where the player wants it: 0 low, 0.5 as it comes, 1 high. It keeps facing the eyes.</param>
    /// <param name="fov">The camera's vertical field of view in degrees.</param>
    public static Pose Closer(Pose pose, float near, float fov, float high = 0.5f)
    {
        float up = (high - 0.5f) * (1f - 0.5f * near) * (1f - pose.Away);
        pose = pose with { Y = pose.Y + 0.09f * up, Pitch = pose.Pitch - 17f * up };
        if (near <= 0f) return pose;
        float z = Math.Clamp(NearZ * NearTan / MathF.Tan(fov * MathF.PI / 360f), 0.11f, 0.23f);
        return Pose.Add(pose, Pose.Add(Near with { Z = z }, Hold, -1f), near * (1f - pose.Away));
    }

    public static readonly Pose OneHand = At(-0.087f, -0.125f, 0.328f, 18f, -12f, 6f);
    public static readonly Pose Aim = At(0.180f, -0.145f, 0.36f, 16f, 10f, -14f);

    /// <summary>Added to OneHand while sprinting: lower and further left, out of the gun's way.</summary>
    public static readonly UnityEngine.Vector3 Sprint = new(-0.070f, -0.045f, 0f);

    // Out of view the screen looks up and a little inwards, as it does with a loose arm. The way up and down was fitted to
    // what a forearm and a wrist can do.
    public static readonly Pose Away = At(-0.06f, -0.44f, 0.24f, 71f, -14f, 10f) with { Away = 1f };

    // Not places it goes through, but what the way up and the way down bend towards: away from the body and tilted.
    private static readonly Pose Up = At(-0.020f, -0.210f, 0.310f, 16f, -21f, 31f) with { Away = 0.10f };
    private static readonly Pose Down = At(-0.020f, -0.205f, 0.305f, 16f, -20f, 30f) with { Away = 0.10f };
    // Up a touch too far, before its weight settles into both hands.
    private static readonly Pose Raised = At(-0.002f, -0.026f, 0.241f, 5f, -1.5f, 2f);
    // Before it goes down, the hands take a short breath up with it.
    private static readonly Pose Lifted = At(0f, -0.026f, 0.242f, 5.5f, 1f, 1f);

    /// <summary>High and level enough for the right hand to come to it.</summary>
    public static bool FacesPlayer(Pose pose) => pose.Away < 0.35f && MathF.Abs(pose.Yaw) < 32f;

    // Which way the elbows point, written for the left arm, as the player sees it.
    public static readonly UnityEngine.Vector3 LeftElbow = new(-0.7f, -1f, 0.3f), RightElbow = new(-0.8f, -1f, -0.3f),
        LowElbow = new(-0.8f, -2.4f, -1.7f), BackElbow = new(-1.05f, -0.8f, 0.1f), WipeElbow = new(-2.11f, -0.31f, 1.04f),
        // On its way between the case and the glass.
        TurnElbow = new(-1.38f, -2.36f, 0.07f);

    /// <summary>Where the right elbow points while the hand turns from the case to the glass, 0 to 1.</summary>
    public static UnityEngine.Vector3 WipingElbow(float flat) => UnityEngine.Vector3.Lerp(UnityEngine.Vector3.Lerp(RightElbow, TurnElbow, flat), UnityEngine.Vector3.Lerp(TurnElbow, WipeElbow, flat), flat);

    /// <summary>How the right glove lies flat on the glass, on the PDA: the palm to it, the fingers up to the left.</summary>
    /// <param name="along">0 where it starts to wipe, 1 where it lifts off.</param>
    public static UnityEngine.Quaternion OnGlass(float along)
    {
        float lean = (53.3f + 1.9f * along) * MathF.PI / 180f;
        var wrist = new UnityEngine.Vector3(MathF.Sin(lean), -MathF.Cos(lean), 0f);
        return UnityEngine.Quaternion.LookRotation(UnityEngine.Vector3.Cross(wrist, UnityEngine.Vector3.back), UnityEngine.Vector3.back)
            * UnityEngine.Quaternion.AngleAxis(17.8f + 1.5f * along, UnityEngine.Vector3.right) * UnityEngine.Quaternion.AngleAxis(8.3f, UnityEngine.Vector3.forward);
    }

    private static Pose At(float x, float y, float z, float pitch, float yaw, float roll) =>
        new(x, y, z, pitch, yaw, roll, HandAngle: 0f, Grip: 1f, Weight: 1f, Away: 0f);

    public static PosePlayer CreatePlayer() => new(
        draw: new PoseTimeline(
        [
            new(0.00f, Away with { Weight = 0f, Grip = 0f }, Ease.Linear),
            new(0.24f, Away with { Grip = 0f }, Ease.Sweep),     // left hand down for it
            new(0.36f, Away, Ease.Sweep),                        // closes around the edge
            new(1.24f, Raised, Ease.Sweep, Up, 0.15f),           // up in an arc, levelling out in the hand
            new(DeviceTimes.Drawn, Hold, Ease.Sweep),            // and settles in both
        ]),
        putAway: new PoseTimeline(
        [
            new(0.00f, Hold, Ease.Linear),
            new(0.32f, Lifted, Ease.Sweep),                      // while the thumb switches it off
            new(1.14f, Away, Ease.Sweep, Down, -0.10f),          // rolls over a little and sinks out of view
            new(1.24f, Away with { Grip = 0f }, Ease.Sweep),
            new(DeviceTimes.Gone, Away with { Weight = 0f, Grip = 0f }, Ease.Sweep),
        ]),
        hold: Hold, aim: Hold, grabTime: DeviceTimes.Grab, releaseTime: DeviceTimes.Release, aimSeconds: 0.40f);
}
