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
    private static readonly ThumbPose Flat = new(new Quaternion(0.5809f, 0.3853f, -0.047f, 0.7155f).normalized, 0f, 0f);
    private static readonly Quaternion WristRest = new Quaternion(-0.718f, -0.013f, -0.038f, 0.695f).normalized;

    private readonly float _side;
    private readonly Transform _upper, _fore1, _fore2, _fore3, _palm;
    private readonly Transform[,] _fingers = new Transform[5, 3];
    private readonly Transform[] _all;
    private readonly Quaternion[] _game, _before;
    private readonly float _upperLength, _foreLength;
    private Vector3 _shoulderRest, _shoulderSet;

    // A calm copy of the game's shoulder, as seen from the head: see Steady.
    private Vector3 _head, _calmShoulder;
    private Quaternion _heading;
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
        _before = new Quaternion[_all.Length];
        _upperLength = _fore1.localPosition.magnitude;
        _foreLength = _fore2.localPosition.magnitude + _fore3.localPosition.magnitude + _palm.localPosition.magnitude;
        Begin();
    }

    /// <summary>The PDA is about to be taken out: from here on the arm is ours.</summary>
    public void Begin()
    {
        for (int i = 0; i < _all.Length; i++) _before[i] = _all[i].localRotation;
        _shoulderRest = _shoulderSet = _upper.localPosition;
        _calmKnown = false;
    }

    /// <summary>The player's body, and with it the arm, is still there.</summary>
    public bool IsAlive => _upper != null && _palm != null;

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
    /// To be called before Hold. Running, the game swings the shoulders. With the hands kept on the PDA, all of that
    /// ends up in the elbows, so they flap around. Hold then starts from a calm copy that only follows slowly.
    /// </summary>
    /// <param name="amount">0: the game's own shoulder, 1: the calm copy.</param>
    /// <param name="rate">How quickly the copy follows, per second.</param>
    public void Steady(Vector3 head, Quaternion heading, float amount, float rate, float seconds)
    {
        (_head, _heading, _calm) = (head, heading, amount);
        _calmBlend = 1f - Mathf.Exp(-rate * seconds);
    }

    /// <summary>How far the game's shoulder was from its calm copy, in metres.</summary>
    public float Swung { get; private set; }

    private void Calm(float weight)
    {
        Vector3 shoulder = Quaternion.Inverse(_heading) * (_upper.position - _head);
        if (!_calmKnown) { _calmKnown = true; _calmShoulder = shoulder; }
        _calmShoulder = Vector3.Lerp(_calmShoulder, shoulder, _calmBlend);
        Swung = _calm * Vector3.Distance(shoulder, _calmShoulder);
        if (_calm > 0f) _upper.position = _head + _heading * Vector3.Lerp(shoulder, _calmShoulder, _calm * weight);
    }

    /// <summary>Moves the hand so that a PDA held in it is at the given place. elbowHint is written for the left arm, in the space of frame.</summary>
    public void Hold(Vector3 device, Quaternion rotation, float grip, float weight, Quaternion frame, Vector3 elbowHint, ThumbPose pose)
    {
        Transform body = _upper.parent;
        // The game shrinks the arms in depth, by a fifth at a wide field of view. What the hand holds shrinks with
        // it, so the way from the PDA to the wrist does too. One average size for it left the right hand 12 mm inside the case.
        Vector3 toWrist = body.TransformVector(Quaternion.Inverse(body.rotation) * (rotation * WristFromDevice()));
        Move(device + toWrist, rotation * HandInDevice(), grip, weight, frame, elbowHint, pose);
    }

    /// <summary>Puts the hand somewhere beside or on the PDA, which the other hand holds. All in the PDA's own space.</summary>
    public void Touch(Transform device, Vector3 wrist, Quaternion hand, float grip, float weight, Quaternion frame, Vector3 elbowHint, ThumbPose pose) =>
        Move(device.TransformPoint(wrist), device.rotation * hand, grip, weight, frame, elbowHint, pose);

    /// <summary>Where the wrist is on the PDA, and how the hand lies, in the PDA's own space.</summary>
    public (Vector3 Wrist, Quaternion Hand) OnDevice => (WristFromDevice(), HandInDevice());

    /// <param name="grip">0: open, 1: around the PDA, -1: flat, with straight fingers.</param>
    private void Move(Vector3 wrist, Quaternion hand, float grip, float weight, Quaternion frame, Vector3 elbowHint, ThumbPose pose)
    {
        if (weight < 1f) for (int i = 0; i < _all.Length; i++) _game[i] = _all[i].localRotation;
        if (_upper.localPosition == _shoulderSet) _upper.localPosition = _shoulderRest;
        else _shoulderRest = _upper.localPosition;
        Calm(weight);

        // Solved in the space of the shoulder, where nothing is shrunk, so once is exact.
        Transform body = _upper.parent;
        Quaternion toBody = Quaternion.Inverse(body.rotation);
        elbowHint.x *= _side;
        Vector3 hint = toBody * (frame * elbowHint), shoulder = _upper.localPosition, target = body.InverseTransformPoint(wrist), way = target - shoulder;
        // With empty hands, and when sprinting, the game pulls the shoulders back so far that the arm is too short.
        // The shoulder is out of view, so it moves forward by what is missing.
        float length = way.magnitude, missing = Mathf.Max(0f, length - (_upperLength + _foreLength) * 0.95f);
        Vector3 direction = way / Mathf.Max(length, 0.001f);
        Pulled = missing * weight;
        shoulder += direction * missing;
        _upper.localPosition += direction * Pulled;
        _shoulderSet = _upper.localPosition;

        float reach = Mathf.Max(length - missing, Mathf.Abs(_upperLength - _foreLength) + 0.001f);
        float along = (_upperLength * _upperLength - _foreLength * _foreLength + reach * reach) / (2f * reach);
        Vector3 elbow = shoulder + direction * along + Vector3.ProjectOnPlane(hint, direction).normalized * Mathf.Sqrt(Mathf.Max(0f, _upperLength * _upperLength - along * along));
        // An elbow is a hinge: both parts of the arm share its axis, so the arm folds there and never bends sideways.
        Vector3 up = (elbow - shoulder).normalized, fore = (target - elbow).normalized, axis = Vector3.Cross(fore, up).normalized;
        Quaternion upper = Quaternion.LookRotation(axis, Vector3.Cross(axis, -up)), lower = Quaternion.LookRotation(axis, Vector3.Cross(axis, -fore));
        // The turn of the wrist is shared between the two forearm bones, so the sleeve does not wring.
        Quaternion inFore = Quaternion.Inverse(lower) * (toBody * hand), turn = inFore * Quaternion.Inverse(Sided(WristRest));
        if (turn.w < 0f) turn = new Quaternion(-turn.x, -turn.y, -turn.z, -turn.w);
        Quaternion half = Quaternion.AngleAxis(Mathf.Atan2(turn.x, turn.w) * Mathf.Rad2Deg, Vector3.right);

        void Set(int bone, Quaternion to) => _all[bone].localRotation = weight < 1f ? Quaternion.Slerp(_game[bone], to, weight) : to;
        Set(0, upper);
        Set(1, Quaternion.Inverse(upper) * lower);
        Set(2, half);
        Set(3, half);
        Set(4, Quaternion.Inverse(half * half) * inFore);
        for (int j = 0; j < 3; j++) Set(5 + j, j == 0 ? Sided(pose.Root) : Quaternion.AngleAxis((j == 1 ? pose.Curl1 : pose.Curl2) * Mathf.Max(0f, grip), Vector3.forward));
        float curled = 1f + Mathf.Min(0f, grip);
        for (int f = 1; f < 5; f++)
            for (int j = 0; j < 3; j++) Set(5 + f * 3 + j, Quaternion.AngleAxis(Mathf.Lerp(Open[j], Closed[f - 1, j], grip) * curled, Vector3.forward));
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

    /// <summary>The right thumb on its way (0) to lying beside the fingers, when the hand is flat (1).</summary>
    public static ThumbPose FlatThumb(ThumbPose from, float flat) => ThumbPose.Blend(from, Flat, flat);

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
}
