using EFT;
using FieldTerminal.Core;
using UnityEngine;

namespace FieldTerminal;

/// <summary>
/// Puts one hand on the edge of the PDA after the game has posed the arm. The numbers come from
/// tools/hand_preview, which has the same math in Python and draws it on the game's own glove mesh.
/// Hand bones: fingers point to -X, the palm faces -Y, fingers close around +Z. The thumb is on +Z (left)
/// or -Z (right); the right hand is the left one mirrored.
/// </summary>
internal sealed class ArmPoser
{
    public const float DeviceWidth = 0.235f, DeviceHeight = 0.146f, DeviceDepth = 0.022f;

    // Palm centre from the middle of the PDA, wrist to palm centre, and how far the fingers lean from straight up.
    private const float PalmToSide = 0.116f, PalmBelow = 0.042f, PalmGap = 0.030f, WristToPalmCentre = 0.075f;
    private const float FingerAngle = 56f * Mathf.Deg2Rad;

    private static readonly float[,] Closed = { { 4f, 10f, 8f }, { 8f, 13f, 8f }, { 8f, 13f, 8f }, { 8f, 10f, 8f } };
    private static readonly float[] Open = [6f, 14f, 10f];

    // How the thumb lies on its rest, over the buttons, and on each of them. Found on the game's glove mesh by
    // tools/hand_preview/solve_thumbs.py; the right hand's are written the way the left hand would have them.
    internal readonly record struct ThumbPose(Quaternion Root, float Curl1, float Curl2)
    {
        public static ThumbPose Blend(ThumbPose a, ThumbPose b, float t) =>
            new(Quaternion.Slerp(a.Root, b.Root, t), Mathf.Lerp(a.Curl1, b.Curl1, t), Mathf.Lerp(a.Curl2, b.Curl2, t));
    }

    private static readonly ThumbPose
        LeftRest = new(new Quaternion(0.934f, 0.3456f, -0.089f, 0.0185f).normalized, 8.6f, 41.1f),
        LeftHover = new(new Quaternion(0.7495f, 0.407f, 0.1036f, 0.5118f).normalized, 18.3f, 40.8f),
        OnPower = new(new Quaternion(0.8098f, 0.4918f, 0.0253f, 0.3188f).normalized, 41.4f, 41.2f),
        RightRest = new(new Quaternion(0.9015f, 0.3998f, -0.0681f, 0.1512f).normalized, 22.1f, 25.4f),
        OverOk = new(new Quaternion(0.7421f, 0.4055f, 0.0742f, 0.5286f).normalized, 32.6f, 32.1f),
        OverUp = new(new Quaternion(0.8354f, 0.4251f, 0.0292f, 0.3471f).normalized, 28.8f, 22.0f),
        OverDown = new(new Quaternion(0.7991f, 0.4214f, 0.1061f, 0.4154f).normalized, 28.5f, 43.4f),
        OverLeft = new(new Quaternion(0.7872f, 0.3802f, 0.0997f, 0.4753f).normalized, 23.6f, 38.9f),
        OverRight = new(new Quaternion(0.7126f, 0.4861f, 0.0271f, 0.5051f).normalized, 44.7f, 36.3f),
        OnOk = new(new Quaternion(0.8047f, 0.3579f, 0.0829f, 0.4663f).normalized, 15.4f, 59.1f),
        OnUp = new(new Quaternion(0.8579f, 0.3635f, 0.0379f, 0.3611f).normalized, 14.3f, 47.0f),
        OnDown = new(new Quaternion(0.8673f, 0.4737f, 0.073f, 0.1341f).normalized, 33.7f, 45.0f),
        OnLeft = new(new Quaternion(0.8457f, 0.3685f, 0.078f, 0.3781f).normalized, 16.0f, 56.4f),
        OnRight = new(new Quaternion(0.7672f, 0.4633f, 0.0176f, 0.4433f).normalized, 36.9f, 53.1f);
    private static readonly Quaternion WristRest = new Quaternion(-0.718f, -0.013f, -0.038f, 0.695f).normalized;

    private readonly float _side;
    private readonly Transform _upper, _fore1, _fore2, _fore3, _palm;
    private readonly Transform[,] _fingers = new Transform[5, 3];
    private readonly Transform[] _all;
    private readonly Quaternion[] _game, _before;
    private Vector3 _shoulderRest, _shoulderSet;

    // A calm copy of the game's arm, as seen from the head: see Steady.
    private Vector3 _head, _calmShoulder;
    private Quaternion _heading, _calmUpper, _calmFore;
    private float _calm, _calmBlend;
    private bool _calmKnown;

    public ArmPoser(Player player, bool left)
    {
        _side = left ? 1f : -1f;
        string s = left ? "L" : "R";
        _upper = player.PlayerBones.Upperarms[left ? 0 : 1];
        var bones = new Dictionary<string, Transform>();
        Collect(_upper, bones);
        Transform Find(string end) => bones.FirstOrDefault(b => b.Key.EndsWith(end, StringComparison.Ordinal)).Value
            ?? throw new InvalidOperationException($"Arm bone '{end}' was not found under '{_upper.name}'");
        _fore1 = Find(s + "Forearm1");
        _fore2 = Find(s + "Forearm2");
        _fore3 = Find(s + "Forearm3");
        _palm = Find(s + "Palm");
        for (int f = 0; f < 5; f++)
            for (int j = 0; j < 3; j++) _fingers[f, j] = Find($"{s}Digit{f + 1}{j + 1}");

        _all = [_upper, _fore1, _fore2, _fore3, _palm, .. _fingers.Cast<Transform>()];
        _game = new Quaternion[_all.Length];
        _before = _all.Select(b => b.localRotation).ToArray();
        _shoulderRest = _shoulderSet = _upper.localPosition;
    }

    /// <summary>Every bone by its name, in one pass.</summary>
    private static void Collect(Transform t, Dictionary<string, Transform> bones)
    {
        bones.TryAdd(t.name, t);
        for (int i = 0; i < t.childCount; i++) Collect(t.GetChild(i), bones);
    }

    public Transform Palm => _palm;

    /// <summary>How far the whole arm had to be moved for the hand to reach the PDA, in metres.</summary>
    public float Pulled { get; private set; }

    /// <summary>The game shrinks the first-person arms depending on the field of view.</summary>
    public float Scale { get { Vector3 s = _palm.lossyScale; return (s.x + s.y + s.z) / 3f; } }

    /// <summary>
    /// To be called before Hold. Running, the game swings the shoulders and turns the upper arms. With the hands kept
    /// on the PDA, all of that ends up in the elbows, so they flap around. Hold then starts from a calm copy of
    /// the arm that only follows slowly.
    /// </summary>
    /// <param name="amount">0: the game's own arm, 1: the calm copy.</param>
    /// <param name="rate">How quickly the copy follows, per second.</param>
    public void Steady(Transform eye, float amount, float rate, float seconds)
    {
        _head = eye.position;
        _heading = Quaternion.Euler(0f, eye.eulerAngles.y, 0f);
        _calm = amount;
        _calmBlend = 1f - Mathf.Exp(-rate * seconds);
    }

    /// <summary>How far the game's shoulder was from its calm copy, in metres.</summary>
    public float Swung { get; private set; }

    private void Calm(float weight)
    {
        Quaternion toHead = Quaternion.Inverse(_heading);
        Vector3 shoulder = toHead * (_upper.position - _head);
        Quaternion upper = toHead * _upper.rotation, fore = _fore1.localRotation;
        if (!_calmKnown) { _calmKnown = true; _calmShoulder = shoulder; _calmUpper = upper; _calmFore = fore; }
        _calmShoulder = Vector3.Lerp(_calmShoulder, shoulder, _calmBlend);
        _calmUpper = Quaternion.Slerp(_calmUpper, upper, _calmBlend);
        _calmFore = Quaternion.Slerp(_calmFore, fore, _calmBlend);
        Swung = _calm * Vector3.Distance(shoulder, _calmShoulder);
        if (_calm <= 0f) return;

        _upper.position = _head + _heading * Vector3.Lerp(shoulder, _calmShoulder, _calm * weight);
        _upper.rotation = _heading * Quaternion.Slerp(upper, _calmUpper, _calm);
        _fore1.localRotation = Quaternion.Slerp(fore, _calmFore, _calm);
    }

    /// <summary>
    /// Moves the hand so that a PDA held in it is at the given place. Returns how far the arm fell short, in metres.
    /// elbowHint is written for the left arm, in the space of frame.
    /// </summary>
    public float Hold(Vector3 device, Quaternion rotation, float grip, float weight, Quaternion frame, Vector3 elbowHint, ThumbPose pose)
    {
        for (int i = 0; i < _all.Length; i++) _game[i] = _all[i].localRotation;

        Vector3 toWrist = rotation * WristFromDevice();
        Vector3 wrist = device + toWrist * Scale;
        Quaternion hand = rotation * HandInDevice();
        elbowHint.x *= _side;

        StretchShoulder(wrist, weight);

        // Bone lengths change with direction when the scale is uneven, so close in on the target.
        float missed = 1f;
        for (int i = 0; i < 10 && missed > 0.0005f; i++)
        {
            Reach(wrist, frame * elbowHint);
            missed = Vector3.Distance(_palm.position, wrist);
        }
        TwistForearm(hand);
        // While sprinting the game pulls the shoulder so far back that the arm alone cannot reach. Moving the whole
        // arm by what is left closes the gap exactly, and only the shoulder, which is out of view, shows it.
        Vector3 gap = (wrist - _palm.position) * weight;
        if (gap.sqrMagnitude > 1e-10f)
        {
            _upper.position += gap;
            _shoulderSet = _upper.localPosition;
        }
        Pulled = gap.magnitude;
        missed = weight >= 1f ? Vector3.Distance(_palm.position, wrist) : missed;
        _palm.rotation = hand;

        for (int f = 1; f < 5; f++)
            for (int j = 0; j < 3; j++)
                _fingers[f, j].localRotation = Quaternion.AngleAxis(Mathf.Lerp(Open[j], Closed[f - 1, j], grip), Vector3.forward);
        _fingers[0, 0].localRotation = Sided(pose.Root);
        _fingers[0, 1].localRotation = Quaternion.AngleAxis(pose.Curl1 * grip, Vector3.forward);
        _fingers[0, 2].localRotation = Quaternion.AngleAxis(pose.Curl2 * grip, Vector3.forward);

        if (weight < 1f)
            for (int i = 0; i < _all.Length; i++)
                _all[i].localRotation = Quaternion.Slerp(_game[i], _all[i].localRotation, weight);
        return missed;
    }

    /// <summary>The PDA is a child of the left palm, so it cannot drift away from the hand, whatever the game scales later.</summary>
    public void PutInHand(Transform device)
    {
        Quaternion toHand = Quaternion.Inverse(HandInDevice());
        device.SetParent(_palm, false);
        device.localPosition = toHand * -WristFromDevice();
        device.localRotation = toHand;
        device.localScale = Vector3.one;
    }

    /// <summary>The left thumb, on its rest or on the power button.</summary>
    public static ThumbPose LeftThumb(ButtonPress thumb) => ThumbPose.Blend(ThumbPose.Blend(LeftRest, LeftHover, thumb.Hover), OnPower, thumb.Press);

    /// <summary>The right thumb, on its rest or anywhere on the pad.</summary>
    public static ThumbPose RightThumb(PadThumb thumb)
    {
        ThumbPose over = At(OverOk, OverLeft, OverRight, OverDown, OverUp), on = At(OnOk, OnLeft, OnRight, OnDown, OnUp);
        return ThumbPose.Blend(ThumbPose.Blend(RightRest, over, thumb.Lift), on, thumb.Push);

        ThumbPose At(ThumbPose middle, ThumbPose left, ThumbPose right, ThumbPose down, ThumbPose up) =>
            ThumbPose.Blend(ThumbPose.Blend(middle, thumb.X < 0f ? left : right, Mathf.Abs(thumb.X)), thumb.Y < 0f ? down : up, Mathf.Abs(thumb.Y));
    }

    private Vector3 Fingers() => new(_side * Mathf.Sin(FingerAngle), Mathf.Cos(FingerAngle), 0f);

    private Vector3 WristFromDevice() =>
        new Vector3(-_side * PalmToSide, -PalmBelow, DeviceDepth / 2f + PalmGap) - Fingers() * WristToPalmCentre;

    private Quaternion HandInDevice() => Quaternion.LookRotation(Vector3.Cross(-Fingers(), Vector3.forward), Vector3.forward);

    private Quaternion Sided(Quaternion q) => _side > 0f ? q : new Quaternion(-q.x, -q.y, q.z, q.w);

    /// <summary>Gives the bones back the way they were, in case the game does not move all of them itself.</summary>
    public void Restore()
    {
        for (int i = 0; i < _all.Length; i++)
            if (_all[i] != null) _all[i].localRotation = _before[i];
        Release();
    }

    /// <summary>Puts the shoulder back when the hand lets go of the PDA.</summary>
    public void Release()
    {
        _calmKnown = false;
        if (_upper == null || _shoulderSet == _shoulderRest) return;
        if (_upper.localPosition == _shoulderSet) _upper.localPosition = _shoulderRest;
        _shoulderSet = _shoulderRest;
    }

    /// <summary>
    /// With empty hands the game pulls the shoulders back, and the arm can end up a few centimetres short, which
    /// leaves the hand in front of the screen. The shoulder is out of view, so it moves forward by what is missing.
    /// </summary>
    private void StretchShoulder(Vector3 wrist, float weight)
    {
        if (_upper.localPosition == _shoulderSet) _upper.localPosition = _shoulderRest;
        else _shoulderRest = _upper.localPosition;
        Calm(weight);

        Vector3 toWrist = wrist - _upper.position;
        float length = Vector3.Distance(_upper.position, _fore1.position) + Vector3.Distance(_fore1.position, _palm.position);
        float missing = Mathf.Clamp(toWrist.magnitude - length * 0.95f, 0f, 0.20f);
        _upper.position += toWrist.normalized * (missing * weight);
        _shoulderSet = _upper.localPosition;
    }

    private void Reach(Vector3 target, Vector3 elbowHint)
    {
        Vector3 shoulder = _upper.position, elbow = _fore1.position;
        float a = Vector3.Distance(shoulder, elbow), b = Vector3.Distance(elbow, _palm.position);
        Vector3 toTarget = target - shoulder;
        if (a < 0.001f || b < 0.001f || toTarget.sqrMagnitude < 0.000001f) return;

        float reach = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
        Vector3 direction = toTarget.normalized, bend = Vector3.ProjectOnPlane(elbowHint, direction).normalized;
        float along = (a * a - b * b + reach * reach) / (2f * reach);
        float side = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
        Vector3 newElbow = shoulder + direction * along + bend * side;

        _upper.rotation = Quaternion.FromToRotation(elbow - shoulder, newElbow - shoulder) * _upper.rotation;
        _fore1.rotation = Quaternion.FromToRotation(_palm.position - _fore1.position,
            shoulder + direction * reach - _fore1.position) * _fore1.rotation;
    }

    /// <summary>Shares the turn of the wrist between the two forearm bones, so the sleeve does not wring.</summary>
    private void TwistForearm(Quaternion hand)
    {
        _fore2.localRotation = _fore3.localRotation = Quaternion.identity;
        Quaternion turn = Quaternion.Inverse(_fore3.rotation) * hand * Quaternion.Inverse(Sided(WristRest));
        if (turn.w < 0f) turn = new Quaternion(-turn.x, -turn.y, -turn.z, -turn.w);
        float half = Mathf.Atan2(turn.x, turn.w) * Mathf.Rad2Deg;
        _fore2.localRotation = _fore3.localRotation = Quaternion.AngleAxis(half, Vector3.right);
    }
}
