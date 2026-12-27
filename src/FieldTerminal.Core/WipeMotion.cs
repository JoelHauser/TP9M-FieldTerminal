using System;

namespace FieldTerminal.Core;

/// <summary>
/// The right hand lets go, turns its palm to the glass, wipes it from left to right and takes hold again. The places are the
/// wrist's, in metres from the PDA's middle as the player sees it, and were fitted on the game's arm rig: nothing bends further than a real arm, and
/// neither fingers nor sleeve go through the case.
/// </summary>
public sealed class WipeMotion
{
    /// <summary>The glove is on the glass between these, in seconds.</summary>
    public const float Lands = 1.65f, Lifts = 2.40f;
    private const float GlassLeft = -0.0885f, GlassRight = 0.0795f;

    // HandAngle: 0 the hand as it holds the PDA, 1 flat on the glass. Away: how far along the glass it has turned.
    private static readonly PoseTimeline Way = new(
    [
        new(0.00f, At(0.1782f, -0.0839f, 0.0410f, 0.000f, 1f), Ease.Linear),
        // The fingers are as long as half the case, so they come out from behind it while the hand turns.
        new(0.28f, At(0.2122f, -0.0899f, 0.0450f, 0.000f, 0.1f), Ease.Flow),
        new(0.62f, At(0.2099f, 0.0185f, 0.0564f, 0.273f, 0f), Ease.Flow),
        new(0.90f, At(0.1911f, 0.0741f, -0.0139f, 0.566f, 0f), Ease.Flow),
        new(1.18f, At(0.1802f, 0.0344f, -0.0773f, 0.842f, 0f), Ease.Flow),
        new(1.45f, At(0.1064f, -0.0259f, -0.1138f, 1.000f, 0f), Ease.Flow),
        new(Lands, At(0.0464f, -0.0219f, -0.0688f, 1.000f, 0f), Ease.Flow),
        new(Lifts, At(0.1230f, -0.0196f, -0.0687f, 1.000f, 0f, 1f), Ease.Flow),
        new(2.68f, At(0.1182f, 0.0551f, -0.0731f, 0.838f, 0f, 1f), Ease.Flow),
        new(2.98f, At(0.2167f, 0.0614f, -0.0358f, 0.580f, 0f, 0.7f), Ease.Flow),
        new(3.28f, At(0.2099f, 0.0185f, 0.0564f, 0.273f, 0f, 0.2f), Ease.Flow),
        new(3.62f, At(0.2122f, -0.0899f, 0.0450f, 0.000f, 0.1f), Ease.Flow),
        new(3.90f, At(0.1782f, -0.0839f, 0.0410f, 0.000f, 1f), Ease.Flow),
    ]);

    private float _time;
    public static float Length => Way.Duration;
    public bool IsOn { get; private set; }
    /// <summary>X, Y, Z: the wrist. HandAngle: from the hold (0) to flat on the glass (1). Away: how far along the glass. Grip: the fingers.</summary>
    public Pose Now { get; private set; } = Way.Sample(0f);
    /// <summary>Seconds since it started.</summary>
    public float Seconds => _time;
    /// <summary>Everything left of this has been wiped, in metres from the PDA's middle. Null: nothing yet.</summary>
    public float? Wiped => !IsOn || _time < Lands ? null : GlassLeft + (GlassRight - GlassLeft) * Math.Clamp((_time - Lands) / (Lifts - Lands), 0f, 1f);

    public void Start() { if (!IsOn) (IsOn, _time) = (true, 0f); }
    public void Reset() => (IsOn, _time, Now) = (false, 0f, Way.Sample(0f));

    public void Update(float seconds)
    {
        if (!IsOn) return;
        _time += seconds;
        if (_time >= Length) { Reset(); return; }
        Now = Way.Sample(_time);
    }

    /// <summary>When the player would wipe it: enough is on it, and the hands have been idle for a moment. Very wet, sooner. A light rain, after a while.</summary>
    /// <param name="cover">How much is on the glass, 0 to 1.</param>
    /// <param name="idle">Seconds since the player last did something with the PDA.</param>
    /// <param name="since">Seconds since the last wipe.</param>
    public static bool IsDue(float cover, float idle, float since) => since > 20f && (cover > 0.5f && idle > 1.5f || cover > 0.85f && idle > 0.6f || cover > 0.25f && idle > 1.5f && since > 90f);

    private static Pose At(float x, float y, float z, float flat, float grip, float along = 0f) => new(x, y, z, 0f, 0f, 0f, flat, grip, 1f, along);
}
