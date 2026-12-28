using EFT;
using FieldTerminal.Core;
using UnityEngine;
using Mathf = FieldTerminal.Plain.Mathf; // see PlainMath
using Quaternion = FieldTerminal.Plain.Quaternion;
using Vector3 = FieldTerminal.Plain.Vector3;

namespace FieldTerminal;

/// <summary>
/// Puts one hand on the edge of the PDA after the game has posed the arm. The numbers come from
/// tools/hand_preview, which has the same math in Python and draws it on the game's own glove mesh.
/// Hand bones: fingers point to -X, the palm faces -Y, fingers close around +Z. The thumb is on +Z (left)
/// or -Z (right); the right hand is the left one mirrored.
/// </summary>
internal sealed class ArmPoser
{
    // How the PDA is held; other devices have a grip of their own, see DeviceUnit. Palm centre from the middle of the PDA, wrist to palm centre, and how far the fingers lean from straight up.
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

    /// <summary>The thumbs' places on one device.</summary>
    private sealed class ThumbSet(Thumbs t, IReadOnlyList<DeviceKey> keys)
    {
        public readonly ThumbPose LeftRest = Of(t.LeftRest), LeftHover = Of(t.LeftHover), OnPower = Of(t.OnPower), RightRest = Of(t.RightRest),
            OverOk = Of(t.OverOk), OverUp = Of(t.OverUp), OverDown = Of(t.OverDown), OverLeft = Of(t.OverLeft), OverRight = Of(t.OverRight),
            OnOk = Of(t.OnOk), OnUp = Of(t.OnUp), OnDown = Of(t.OnDown), OnLeft = Of(t.OnLeft), OnRight = Of(t.OnRight);
        /// <summary>Over and on every key beside the pad.</summary>
        public readonly ThumbPose[][] OverKeys = keys.Select(k => k.Over.Select(Of).ToArray()).ToArray(), OnKeys = keys.Select(k => k.On.Select(Of).ToArray()).ToArray();
        private static ThumbPose Of(ThumbAt at) => new(new Quaternion(at.Root.X, at.Root.Y, at.Root.Z, at.Root.W).normalized, at.Curl1, at.Curl2);
    }

    private static ThumbSet _thumbs = new(DeviceUnit.Pda.Thumbs, DeviceUnit.Pda.Keys);
    private static DeviceUnit _unit = DeviceUnit.Pda;
    private static float[,] _closed = Closed;

    /// <summary>From here on both hands are made for this device.</summary>
    public static void Use(DeviceUnit unit)
    {
        if (_unit == unit) return;
        (_unit, _thumbs, _closed) = (unit, new ThumbSet(unit.Thumbs, unit.Keys), Closed);
        if (unit.Grip is not { } grip) return;
        _closed = new float[4, 3];
        for (int f = 0; f < 4; f++) for (int j = 0; j < 3; j++) _closed[f, j] = grip.Closed[f][j];
    }

    private static readonly ThumbPose Flat = new(new Quaternion(0.5809f, 0.3853f, -0.047f, 0.7155f).normalized, 0f, 0f);
    private static readonly Quaternion WristRest = new Quaternion(-0.718f, -0.013f, -0.038f, 0.695f).normalized;

    private readonly float _side;
    private readonly Transform _upper, _fore1, _fore2, _fore3, _palm;
    private readonly Transform[,] _fingers = new Transform[5, 3];
    private readonly Transform[] _all;
    private readonly Quaternion[] _game, _before;
    private readonly float _upperLength, _foreLength;
    private Vector3 _shoulderRest, _shoulderSet, _shift;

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
    public Vector3 PalmAt => _palm.position;
    public Vector3 ElbowAt => _fore1.position;
    public Vector3 ShoulderAt => _upper.position;
    public (float Upper, float Fore) Lengths => (_upperLength, _foreLength);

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
        Vector3 at = _upper.position, shoulder = Quaternion.Inverse(_heading) * (at - _head);
        if (!_calmKnown) { _calmKnown = true; _calmShoulder = shoulder; }
        _calmShoulder = Vector3.Lerp(_calmShoulder, shoulder, _calmBlend);
        Swung = _calm * Vector3.Distance(shoulder, _calmShoulder);
        if (_calm > 0f) _upper.position = _head + _heading * Vector3.Lerp(shoulder, _calmShoulder, _calm * weight);
    }

    /// <summary>Moves the hand so that a PDA held in it is at the given place. elbowHint is written for the left arm, in the space of frame.</summary>
    /// <param name="slide">How far up along the edge the hand is, see Slides.</param>
    public void Hold(Vector3 device, Quaternion rotation, float grip, float weight, Quaternion frame, Vector3 elbowHint, ThumbPose pose, float slide = 0f)
    {
        Transform body = _upper.parent;
        // The game shrinks the arms in depth, by a fifth at a wide field of view. What the hand holds shrinks with
        // it, so the way from the PDA to the wrist does too. One average size for it left the right hand 12 mm inside the case.
        Vector3 toWrist = body.TransformVector(Quaternion.Inverse(body.rotation) * (rotation * (WristFromDevice() + new Vector3(0f, slide, 0f))));
        Move(device + toWrist, rotation * HandInDevice(), grip, weight, frame, elbowHint, pose);
    }

    /// <summary>Somewhere else the hand is on its way to, in the world, and how far it is, 0 to 1.</summary>
    public readonly record struct Place(Vector3 Wrist, Quaternion Hand, float Near);

    /// <summary>Puts the hand somewhere beside or on the PDA, which the other hand holds. All in the PDA's own space.</summary>
    public void Touch(Transform device, Vector3 wrist, Quaternion hand, float grip, float weight, Quaternion frame, Vector3 elbowHint, ThumbPose pose, Place next)
    {
        Quaternion lies = device.rotation;
        Move(Vector3.Lerp(device.TransformPoint(wrist), next.Wrist, next.Near), Quaternion.Slerp(lies * hand, next.Hand, next.Near), grip, weight, frame, elbowHint, pose);
    }

    /// <summary>The hand somewhere without the PDA, on top of what Hold or the game made of the arm. All in the world, the fingers open.</summary>
    /// <param name="near">0: the arm as it was, 1: all of it is there.</param>
    /// <param name="elbow">Which way the elbow goes.</param>
    /// <param name="shift">What the shoulder moves by, out of the view.</param>
    public void Lay(Vector3 wrist, Quaternion hand, float near, Vector3 elbow, Vector3 shift)
    {
        (_calm, _calmBlend, _shift) = (0f, 0f, Quaternion.Inverse(_upper.parent.rotation) * shift);
        Move(wrist, hand, 0f, near, Quaternion.identity, elbow, Flat);
        _shift = Vector3.zero;
    }

    /// <summary>Where the wrist is on the PDA, and how the hand lies, in the PDA's own space.</summary>
    public (Vector3 Wrist, Quaternion Hand) OnDevice => (WristFromDevice(), HandInDevice());

    /// <param name="grip">0: open, 1: around the PDA, -1: flat, with straight fingers.</param>
    private void Move(Vector3 wrist, Quaternion hand, float grip, float weight, Quaternion frame, Vector3 elbowHint, ThumbPose pose)
    {
        if (weight < 1f) for (int i = 0; i < _all.Length; i++) _game[i] = _all[i].localRotation;
        Vector3 there = _upper.localPosition;
        if (there == _shoulderSet) _upper.localPosition = _shoulderRest;
        else _shoulderRest = there;
        Calm(weight);
        if (_shift != Vector3.zero) _upper.localPosition = (Vector3)_upper.localPosition + _shift;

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
        _upper.localPosition = _shoulderSet = shoulder + direction * Pulled;
        shoulder += direction * missing;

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
            for (int j = 0; j < 3; j++)
            {
                Quaternion curl = Quaternion.AngleAxis(Mathf.Lerp(Open[j], _closed[f - 1, j], grip) * curled, Vector3.forward);
                Set(5 + f * 3 + j, f == 1 && j == 0 && _unit.Grip is { } held ? Quaternion.AngleAxis(_side * held.Aside * Mathf.Max(0f, grip), Vector3.up) * curl : curl);
            }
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

    /// <summary>The hand that holds the PDA is so far up along its edge, and the PDA stays where it is.</summary>
    public void Slid(Transform device, float slide) => device.localPosition = Quaternion.Inverse(HandInDevice()) * -(WristFromDevice() + new Vector3(0f, slide, 0f));

    /// <summary>How far the hand has to go up along the edge for what its thumb is at, in metres.</summary>
    public static float Slides(PadThumb thumb)
    {
        float slide = 0f;
        for (int i = 0; i < _unit.Keys.Count; i++) slide += thumb.At(i) * _unit.Keys[i].Slide;
        return slide * thumb.Lift;
    }

    /// <summary>The left thumb, on its rest, on the power button or on the keys on its side.</summary>
    /// <param name="taps">0 to 1: idle, it is lifted off its rest to tap there.</param>
    public static ThumbPose LeftThumb(ButtonPress thumb, PadThumb keys, float taps = 0f) =>
        Pressing(ThumbPose.Blend(ThumbPose.Blend(_thumbs.LeftRest, _thumbs.LeftHover, Mathf.Max(thumb.Hover, 0.55f * taps)), _thumbs.OnPower, thumb.Press), keys, _thumbs.LeftHover, _thumbs.LeftHover);

    /// <summary>The right thumb, on its rest, anywhere on the pad or on the keys on its side.</summary>
    public static ThumbPose RightThumb(PadThumb thumb)
    {
        ThumbPose over = Between(thumb, _thumbs.OverOk, _thumbs.OverUp, _thumbs.OverDown, _thumbs.OverLeft, _thumbs.OverRight), on = Between(thumb, _thumbs.OnOk, _thumbs.OnUp, _thumbs.OnDown, _thumbs.OnLeft, _thumbs.OnRight);
        return Pressing(_thumbs.RightRest, thumb, over, on);
    }

    private static ThumbPose Between(PadThumb thumb, ThumbPose middle, ThumbPose up, ThumbPose down, ThumbPose left, ThumbPose right) =>
        ThumbPose.Blend(ThumbPose.Blend(middle, thumb.X < 0f ? left : right, Mathf.Abs(thumb.X)), thumb.Y < 0f ? down : up, Mathf.Abs(thumb.Y));

    /// <summary>Between the pad and the keys beside it, each as much as the thumb is there.</summary>
    private static ThumbPose Pressing(ThumbPose rest, PadThumb thumb, ThumbPose over, ThumbPose on)
    {
        if (thumb.Lift <= 0f) return rest;
        float sum = thumb.AtPad;
        for (int i = 0; i < _thumbs.OverKeys.Length; i++)
        {
            float at = thumb.At(i);
            if (at < 0.0001f) continue;
            sum += at;
            (ThumbPose[] above, ThumbPose[] down) = (_thumbs.OverKeys[i], _thumbs.OnKeys[i]);
            over = ThumbPose.Blend(over, above.Length == 1 ? above[0] : Between(thumb, above[0], above[1], above[2], above[3], above[4]), at / sum);
            on = ThumbPose.Blend(on, down.Length == 1 ? down[0] : Between(thumb, down[0], down[1], down[2], down[3], down[4]), at / sum);
        }
        return ThumbPose.Blend(ThumbPose.Blend(rest, over, thumb.Lift), on, thumb.Push);
    }

    /// <summary>The right thumb on its way (0) to lying beside the fingers, when the hand is flat (1).</summary>
    public static ThumbPose FlatThumb(ThumbPose from, float flat) => ThumbPose.Blend(from, Flat, flat);

    private Vector3 Fingers() => Fingers(_side);
    private static Vector3 Fingers(float side) => new(side * Mathf.Sin(FingerAngle), Mathf.Cos(FingerAngle), 0f);

    private Vector3 WristFromDevice() => Wrist(_unit, _side);
    private static Vector3 Wrist(DeviceUnit unit, float side) => unit.Grip is { } grip ? new Vector3(side * grip.X, grip.Y, grip.Z) :
        new Vector3(-side * PalmToSide, -PalmBelow, unit.Depth / 2f + PalmGap) - Fingers(side) * WristToPalmCentre;

    /// <summary>The device that the hands are made for now.</summary>
    public static DeviceUnit Unit => _unit;
    /// <summary>From this device's left wrist to where the PDA's would be.</summary>
    public static Vector3 WristMoved => _unit.Grip == null ? Vector3.zero : Wrist(DeviceUnit.Pda, 1f) - Wrist(_unit, 1f);

    private Quaternion HandInDevice()
    {
        if (_unit.Grip is not { Hand: var h }) return HandAroundPda();
        // The right hand is the left one in a mirror, and its bones are mirrored too.
        return (_side > 0f ? new Quaternion(h.X, h.Y, h.Z, h.W) : new Quaternion(h.X, -h.Y, -h.Z, h.W) * new Quaternion(0f, 1f, 0f, 0f)).normalized;
    }

    private Quaternion HandAroundPda() => Quaternion.LookRotation(Vector3.Cross(-Fingers(), Vector3.forward), Vector3.forward);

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
        Vector3 there = _upper.localPosition;
        if (there == _shoulderSet) _upper.localPosition = _shoulderRest;
        _shoulderSet = _shoulderRest;
    }
}
