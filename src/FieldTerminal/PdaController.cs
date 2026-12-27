using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using FieldTerminal.Core;
using UnityEngine;
using Pose = FieldTerminal.Core.Pose;
using Mathf = FieldTerminal.Plain.Mathf; // see PlainMath
using Quaternion = FieldTerminal.Plain.Quaternion;
using Vector3 = FieldTerminal.Plain.Vector3;

namespace FieldTerminal;

/// <summary>Takes the PDA out and away, switches between two hands and one, and keeps it and the arms in place every frame.</summary>
public sealed class PdaController(IntPtr pointer) : MonoBehaviour(pointer)
{
    internal static PdaController? Instance;

    // Where the right wrist is in one-handed mode with a pistol at rest (measured in raid).
    private static readonly Vector3 RestWrist = new(0.192f, -0.198f, 0.240f);

    private readonly PdaStateMachine _rules = new();
    private readonly PosePlayer _poses = PdaPoses.CreatePlayer();
    private readonly PdaSounds _sounds = new();
    private Player? _player;
    private Hands? _hands;
    private ArmPoser? _left, _right;
    private GameObject? _device;
    private PdaScreen? _screen;
    private DeviceWeather? _weather;
    private bool _mapShown, _restoreWeapon;
    private PdaMode _lastMode;
    private string _measured = "";

    // 0 to 1: held in one hand, aiming, right hand on the PDA, dropped out of view for a reload.
    private float _oneHand, _aim, _rightHand, _lowered;
    private Quaternion? _followedView;
    private Vector3 _steadyWrist;
    private Quaternion _steadyHand, _lastView;

    private GameTasks _tasks = new();
    private DeviceModel _model = null!;
    private DeviceModel? _nextModel; // another device was chosen, and its files are being read
    private readonly UnitSwap _swap = new();
    private bool _comesBack; // it is taken out in place of another one, so it goes on where that one was
    private DeviceBody? _body;
    private PdaPage _page;
    private RaidWatch? _watch;
    private GameStats? _stats;
    private int _contentMoves; // frames for which the screen's contents still count as moving
    private readonly NightFocus _focus = new();
    private float _nextStep, _nextLight, _lightShownUntil;
    private float? _light; // the brightness while its key is held
    private float _nextStatus, _nextBars;
    private (GameObject Device, DeviceBody? Body, PdaScreen Screen, DeviceWeather Weather)? _kept; // made once in a raid, and kept while it is put away
    private readonly PowerSwitch _power = new(); // the left thumb on the power button
    private readonly PadThumb _thumb = new(); // the right one on the pad
    private readonly ScreenPointer _pointer = new(PdaScreen.PageWidth, PdaScreen.PageHeight);
    private bool _early; // a click from before the right hand was there
    private bool _dragging; // the map moves with the mouse
    private ScreenButton? _held; // goes on for as long as the mouse button is down
    private float _resetUntil, _savedUntil;
    private string _pressed = ""; // for the log
    private Action? _whenPressed; // what the pad does once it is down
    private ThumbSpot _wantedSpot; // and where
    private float _sinceMode; // seconds since it was asked for
    private float _haste = 1f; // how much faster than normal it is being put away
    private float _nextMapTry, _nextLayerPass, _nextReport, _restoreUntil;
    private int _posedFrame = -1, _playerFrame = -1, _cameraFrame = -1;
    private bool _cameraLast;
    private Transform? _eye;
    private Vector3 _eyeWhenPosed, _follow;
    private float _eyeMoved, _turn, _sprint, _clear;
    private Vector3 _gunMiddle, _sway, _swaySpeed; // the running motion of the gun arm, and the PDA's share of it
    private float _pulled, _swayMost, _swung;
    private float _effort; // 0 to 1: how much the arms have to be kept calm
    private readonly GunClearance _clearance = new();

    private float _sensitivity = 0.7f; // the mouse sensitivity from the game's settings
    private bool _pointing;
    private const float Hurry = 1.9f; // how much faster the PDA goes away when something else needs the hands
    private Action? _waiting; // healing or a reload that starts as soon as the left hand is free
    private bool _waitsForLowering, _startsNow, _hurried;
    private float _waitUntil, _lowerUntil, _noRestoreBefore, _busyUntil;
    private float _vault; // 0 to 1: the left hand has let go to vault, and the right one carries the PDA
    private bool _inRightHand;

    // Going down: first the hand takes the PDA out of view, then it is free. Coming up is the same backwards.
    // Otherwise the PDA travels to the gun with the hand, and appears next to it afterwards.
    private const float OutOfView = 0.55f;
    private readonly InspectMotion _inspect = new();
    private readonly CarryMotion _carry = new(); // what walking, turning and jumping do to it
    private readonly IdleMotion _idle = new(); // the small shifts of hands that hold something
    private readonly WipeMotion _wipe = new(); // the right glove over the wet glass
    private float _lastUse, _lastWipe = -100f;
    private float _eyeHeight;
    private (ArmPoser Left, ArmPoser Right, IntPtr Of)? _arms;
    private bool _inventoryKey; // it was pressed, and puts the PDA away
    private float _looksUntil; // the mouse turns the head until then
    private Quaternion? _straight; // the view against the body while the head looks ahead
    private readonly WorkWatch _work = new();
    private readonly FirstRuns _firstRuns = new();
    private readonly HoldDistance _near = new(); // how close both hands hold it
    private readonly HoldDistance _down = new(6.5f); // 1: both hands have lowered it out of the view
    private bool _low;
    private BootStage _bootStage;
    private float _side; // 1: goes down on its own side of the gun
    private float _gunCalm, _gunReady; // the PDA only follows the gun once the gun has come to rest

    private void Awake()
    {
        Instance = this;
        PdaScreen.LoadPictures();
        // At the start, so that taking the PDA out does not make the game stutter.
        Use(new DeviceModel(DeviceUnit.Of(Plugin.Settings.Device.Value)));
        _model.Begin();
    }

    /// <summary>From here on this is the device: its model, and how the hands hold and wipe it.</summary>
    private void Use(DeviceModel model)
    {
        _model = model;
        _swap.Made(model.Unit.Kind);
        ArmPoser.Use(model.Unit);
        _wipe.Use(model.Unit.Kind);
        _inspect.Room = model.Unit.Room;
        _clearance.HalfWidth = model.Unit.Width / 2f;
    }

    /// <summary>Reads the chosen device a little in every frame, in the menu too. The one before stays until nobody can see it change.</summary>
    private void LoadModels()
    {
        PdaUnit wanted = Plugin.Settings.Device.Value;
        if (_nextModel != null && _nextModel.Unit.Kind != wanted) { _nextModel.Destroy(); _nextModel = null; }
        if (_nextModel == null && _model.Unit.Kind != wanted) _nextModel = new DeviceModel(DeviceUnit.Of(wanted));
        _model.Step();
        _nextModel?.Step();
        if (_nextModel is { IsReady: true } && _player == null && _device == null && _kept == null) ChangeUnit(); // no raid
    }

    /// <summary>The other device takes the place of the one before, out of sight. The screen moves over just as it is, so the page, the open task and the map stay.</summary>
    private void ChangeUnit()
    {
        DeviceModel old = _model;
        Use(_nextModel!);
        _nextModel = null;
        ActionLog.Did($"device changed, {old.Unit.Name} to {_model.Unit.Name}");
        try
        {
            if (_kept is { } kept && kept.Device != null && kept.Screen.IsAlive)
            {
                Transform device = kept.Device.transform;
                kept.Weather.Destroy();
                kept.Body?.Destroy();
                if (device.Find("Box") is { } box) Destroy(box.gameObject);
                kept.Screen.Fit(_model.Unit);
                _kept = (kept.Device, MakeCase(device), kept.Screen, new DeviceWeather(device, kept.Screen.Middle, _model, kept.Screen.PageTexture));
            }
            else Drop();
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"The {_model.Unit.Name} could not take over, it is made anew when it is taken out: {e}");
            Drop();
        }
        old.Destroy();
    }

    /// <summary>Another device was chosen: puts this one away and takes the other one out, one step at a time.</summary>
    private void UpdateSwap(PlayerContext now)
    {
        bool hidden = _poses.Phase == PosePhase.Hidden && _device == null, still = !now.LongAction && !now.ShortAction && _waiting == null;
        SwapStep step = _swap.Step(Plugin.Settings.Device.Value, hidden, held: _rules.Mode != PdaMode.Hidden && _poses.Phase == PosePhase.Holding && _lowered <= 0f && _rules.Mode == _lastMode && still,
            ready: _nextModel is { IsReady: true } && _warm == 0, free: still && !now.HoldingOtherItem && !_hands!.IsVaulting, Time.deltaTime);
        switch (step)
        {
            case SwapStep.PutAway:
                ActionLog.Did($"another device chosen, the {_model.Unit.Name} is put away for it");
                RunPressed();
                _rules.Reset();
                break;
            case SwapStep.Change: ChangeUnit(); break;
            case SwapStep.TakeOut:
                _comesBack = true;
                _rules.ToggleDraw(now);
                ActionLog.Did($"taking out the {_model.Unit.Name}, {_rules.Mode}");
                break;
            case SwapStep.GiveUp: GiveBack("the hands are busy"); break;
        }
    }

    /// <summary>The other device stays away for now, and is the one that comes out next time. The weapon comes back.</summary>
    /// <returns>False: no change was going on.</returns>
    private bool KeepAway(string why)
    {
        if (!_swap.Cancel()) return false;
        GiveBack(why);
        return true;
    }

    private void GiveBack(string why)
    {
        ActionLog.Did($"changing the device, {why}: the new one stays away");
        _restoreWeapon = true;
        _restoreUntil = Time.time + 6f;
    }

    private void OnApplicationQuit()
    {
        ActionLog.Did("game closes");
        Plugin.Settings.Save(true);
    }

    private void Update()
    {
        _work.NextFrame(Time.unscaledDeltaTime);
        using var _ = _work.Measure();
        _firstRuns.Step();
        Plugin.Settings.Save();
        ActionLog.Update();
        _sounds.Update(Time.deltaTime);
        LoadModels();
        UpdateMap();
        // Nothing has moved the camera yet, so this is how far off the last picture was.
        if (_eye != null && _posedFrame == Time.frameCount - 1) _eyeMoved = Mathf.Max(_eyeMoved, Vector3.Distance(_eye.position, _eyeWhenPosed));
        Player? player = Singleton<GameWorld>.Instance?.MainPlayer;
        if (player == null || !player.HealthController.IsAlive)
        {
            if (_watch != null) Leave();
            return;
        }
        if (_hands == null || _player == null || _player.Pointer != player.Pointer)
        {
            if (_watch != null) Leave(); // straight from one player to the next, as from the hideout
            _hands = new Hands(player);
            _watch = new RaidWatch(player);
            _stats = new GameStats(player);
            _tasks = new GameTasks();
            _known = 0;
            ActionLog.Did($"raid started on {player.Location}");
            // While the raid is still loading, so that taking the PDA out for the first time does not make the game stutter.
            try { Make(); _warm = 1; }
            catch (Exception e) { Plugin.Logger.LogWarning($"The PDA is made when it is taken out instead: {e.Message}"); }
        }
        _player = player;
        _watch!.Step();
        TellNews();
        _sounds.Listen(player);
        _stats!.Step(_screen != null && _page == PdaPage.Stats);

        WarmUp();
        try { UpdateMode(); }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"PDA update failed, putting it away: {e}");
            Fail();
        }
        _focus.Update(IsOut && _poses.DeviceVisible);
    }

    /// <summary>The map can come from another mod from one frame to the next, also while the PDA is out, on its way or away.</summary>
    private void UpdateMap()
    {
        if (PdaMap.Step())
        {
            // PdaMap has hidden the old one. The new one is shown as if the PDA had just been taken out.
            _mapShown = _warmMap = false;
            if (_warm > 400) _warm = 400;
            _nextMapTry = _nextLayerPass = _nextStatus = _nextBars = 0f;
            _contentMoves = 3;
            _dragging = false;
            foreach (PdaScreen? screen in new[] { _screen, _kept?.Screen }) if (screen is { IsAlive: true }) screen.SetOptions(Lines());
        }
        if (PdaMap.Paint(_mapShown && _screen is { IsAlive: true } && Plugin.Settings.MapColours.Value ? _screen.Colours : null)) _contentMoves = 3;
    }

    private IReadOnlyList<PdaOption> Lines() => Plugin.Settings.Page(ResetText, ResetSettings);

    /// <summary>The player is dead, out of the raid or another one: nothing may be left for the next raid.</summary>
    private void Leave()
    {
        ActionLog.Did("raid over for the player");
        Forget();
        _restoreWeapon = false;
        _waiting = null;
        _player = null;
        _hands = null;
        _watch = null;
        _stats = null;
        _sounds.Stop();
        if (_left != null) Remove();
        Drop();
        _arms = null;
    }

    /// <summary>After an error: no PDA, and the weapon comes back.</summary>
    private void Fail()
    {
        Forget();
        _restoreWeapon = true;
        _restoreUntil = Time.time + 6f;
        Remove();
        Drop();
    }

    /// <summary>Nobody has asked for it.</summary>
    private void Forget()
    {
        _rules.Reset();
        _swap.Cancel();
        _lastMode = PdaMode.Hidden;
        _comesBack = false;
    }

    /// <summary>The PDA is away and nobody asks for it, so there is nothing to find out about the player's hands.</summary>
    private bool IsIdle => _device == null && _lastMode == PdaMode.Hidden && _rules.Mode == PdaMode.Hidden && !_restoreWeapon && _waiting == null && _light == null
        && Time.time >= _lowerUntil && !_swap.IsOn && _swap.Shown == Plugin.Settings.Device.Value && !Input.GetKeyDown(Plugin.Settings.Key.Value);

    private void UpdateMode()
    {
        if (_poses.Phase != PosePhase.Hidden && _device == null)
        {
            // It is a part of the hand, so it goes when the game makes the body anew. Without this the weapon would never come back.
            Plugin.Logger.LogWarning("The PDA is gone together with the hand that held it");
            Fail();
        }
        if (IsIdle) return;
        PlayerContext now = _hands!.Read();
        ReadKeys(now);
        UpdateSwap(now);
        // The hand goes down before the reload starts, and stays down until the game says that it reloads.
        if (_waiting != null && _waitsForLowering || Time.time < _lowerUntil) now = now with { ShortAction = true };
        _rules.Tick(now, Time.deltaTime);
        StartWaiting();

        PdaMode mode = _rules.Mode;
        if (mode != _lastMode)
        {
            string why = mode != PdaMode.Hidden ? "" : _hurried ? ", for another item" : now.LongAction ? ", for a longer action" : now.HoldingOtherItem ? ", something else is in the hands" : "";
            ActionLog.Did($"PDA {_lastMode} to {mode}{why}");
            if (mode == PdaMode.Hidden)
            {
                Close(_hurried || now.HoldingOtherItem || _hands.IsClimbing);
                _restoreWeapon &= !_swap.IsOn; // the hands stay free for the other device
            }
            else
            {
                _restoreWeapon = false;
                if (mode == PdaMode.TwoHanded) _hands.Empty();
                else
                {
                    if (!now.HoldingHandgun) _hands.TakeHandgun();
                    _hands.Forget();
                }
                if (_lastMode != PdaMode.Hidden) _sounds.ChangeHands();
            }
            _lastMode = mode;
            _hurried = false;
        }

        // The left hand lets go of the weapon while the right one is still lowering it, and is out of view when it is gone.
        _sinceMode = mode == PdaMode.Hidden ? 0f : _sinceMode + Time.deltaTime;
        bool lowering = mode == PdaMode.TwoHanded && _sinceMode > 0.28f && !now.ShortAction;
        bool isOut = _poses.Phase is PosePhase.Drawing or PosePhase.Holding;
        if (mode != PdaMode.Hidden && !isOut && (lowering || !now.HoldingOtherItem && (mode == PdaMode.OneHanded || !now.HoldingHandgun))) TakeOut();
        if (mode == PdaMode.Hidden && _restoreWeapon && _poses.Phase == PosePhase.Hidden && !now.LongAction
            && _waiting == null && Time.time >= _noRestoreBefore && !_hands.IsVaulting)
        {
            // Give up after a while: then the weapon never left the hands.
            _restoreWeapon = !_hands.Restore() && Time.time < _restoreUntil;
        }
        if (_device == null) return;

        float dt = Time.deltaTime;
        _poses.Update(dt, false);
        if (_poses.Phase == PosePhase.Hidden) { Remove(); return; }

        bool atEase = BothHandsWanted && _rules.Visible && !_hands.IsVaulting && !now.LongAction;
        if (!atEase) _inspect.End();
        UpdateWipe(dt, atEase);
        if (_inspect.IsOn && !_inspect.IsRunning) _sounds.BreakOff();
        _inspect.Update(dt);
        bool holding = _poses.Phase == PosePhase.Holding, one = mode == PdaMode.OneHanded;
        // On the way down the PDA stays on the side where it was.
        if (mode != PdaMode.Hidden) _oneHand = Mathf.MoveTowards(_oneHand, one ? 1f : 0f, dt / 0.55f);
        if (holding && _poses.Current.Away <= 0f) _side = 1f; // both ways start at the same place, so this shows nothing
        else if (_poses.Phase == PosePhase.PuttingAway) _side = Mathf.MoveTowards(_side, 1f, dt / 0.25f);
        else if (_poses.Phase == PosePhase.Drawing) _side = Mathf.MoveTowards(_side, 0f, dt / 0.25f);
        _aim = Mathf.MoveTowards(_aim, one && holding && _player!.ProceduralWeaponAnimation.IsAiming ? 1f : 0f, dt / 0.40f);
        bool join = mode == PdaMode.TwoHanded && _hands.AreEmpty && _poses.Phase != PosePhase.PuttingAway && _poses.DeviceVisible && PdaPoses.FacesPlayer(_poses.Current) && !_inspect.FreesRight;
        if (_wipe.IsOn && !atEase) join = false;
        // It also keeps holding on until the left thumb has switched the PDA off.
        join |= _rightHand > 0f && !_wipe.IsOn && _hands.AreEmpty && _poses.Phase == PosePhase.PuttingAway && _poses.DeviceVisible && _poses.Seconds < DeviceTimes.Lower;
        _rightHand = Mathf.MoveTowards(_rightHand, join ? 1f : 0f, dt / (join ? 0.55f : _inspect.IsOn ? 0.50f : 0.40f / _haste));
        _lowered = Mathf.MoveTowards(_lowered, _rules.Visible || mode == PdaMode.Hidden ? 0f : 1f, dt / (_rules.Visible ? 0.65f : 0.50f));
        if (_rightHand <= 0f) _wipe.Reset();
        bool carries = holding && !_wipe.IsOn && mode == PdaMode.TwoHanded && _rightHand >= 1f;
        _vault = Mathf.MoveTowards(_vault, carries && _hands.IsVaulting ? 1f : 0f, dt / (!carries || _hands.IsVaulting ? 0.15f : 0.35f));

        _device.SetActive(_poses.DeviceVisible && _lowered < OutOfView);
        UpdateButtons(dt);
        UpdateScreen(dt);
        if (_poses.DeviceVisible) _weather!.Update(_device.transform.position, _device.transform.rotation, dt);
        if (Time.time >= _nextReport)
        {
            _nextReport = Time.time + 10f;
            Plugin.Logger.LogInfo($"{mode}, {_poses.Phase}, map of {PdaMap.Name} visible {_mapShown && PdaMap.IsVisible}, frame {Time.smoothDeltaTime * 1000f:F1} ms, longest {_work.LongestFrame:F1} ms, the PDA's own work up to {_work.Most:F2} ms, " +
                $"placed after the {(_cameraLast ? "camera" : "player")}, camera moved {_eyeMoved * 100f:F2} cm later, " +
                $"gun came to {(_clearance.Reach > 9f ? "-" : _clearance.Reach.ToString("F3"))}, PDA moved {_clear:F3}, " +
                $"arm pulled by up to {_pulled * 100f:F2} cm, sway up to {_swayMost * 100f:F2} cm, shoulders calmed by up to {_swung * 100f:F2} cm");
            _work.Reset();
            _pulled = _swayMost = _swung = 0f;
            _eyeMoved = 0f;
        }
    }

    /// <summary>
    /// Key: out and away. With a modifier: change hands or tab. With both hands on the PDA, the arrows change tab and
    /// pick a task, and Enter unfolds it. The wheel brings the PDA closer, or zooms the map and scrolls the lists.
    /// </summary>
    private void ReadKeys(PlayerContext now)
    {
        Settings keys = Plugin.Settings;
        if (GamePlayerOwner.IgnoreInput) { ReadMouse(now); return; } // the console, a message or a menu has the keyboard
        bool inventory = _inventoryKey, pressed = Input.GetKeyDown(keys.Key.Value);
        _inventoryKey = false;
        if (pressed && _swap.IsOn) KeepAway("PDA key");
        else if ((pressed || inventory) && !now.LongAction)
        {
            string key = pressed ? "PDA key" : "inventory key";
            if (!pressed && _rules.Mode == PdaMode.Hidden) { }
            else if (pressed && Input.GetKey(keys.HandsModifier.Value))
            {
                PdaMode before = _rules.Mode;
                _rules.ToggleHands(now);
                ActionLog.Did($"key for changing hands, {before} to {_rules.Mode}{(_rules.Message.Length > 0 ? $", refused: {_rules.Message}" : "")}");
                if (_rules.Message.Length > 0) { _sounds.Refused(); _nextStatus = 0f; }
            }
            else if (pressed && Input.GetKey(keys.TabModifier.Value))
            {
                if (CanPress) Press(ThumbSpot.Right, "key for the next page", () => Open(PdaPages.After(_page)));
                else
                {
                    ActionLog.Did($"key for the next page, not possible now ({_rules.Mode}, {_poses.Phase})");
                    if (_rules.Mode == PdaMode.OneHanded) _sounds.Refused();
                }
            }
            // One whole move at a time. Otherwise quick presses start it, and its sound, again and again.
            else if (Time.time >= _busyUntil || (_rules.Mode == PdaMode.Hidden ? _poses.Phase == PosePhase.Hidden && !_restoreWeapon : _poses.Phase == PosePhase.Holding))
            {
                PdaMode before = _rules.Mode;
                _rules.ToggleDraw(now);
                ActionLog.Did($"{key}, {(before == _rules.Mode ? $"nothing to do in {before}" : before == PdaMode.Hidden ? $"taking it out, {_rules.Mode}" : "putting it away")}{(_rules.Message.Length > 0 ? $": {_rules.Message}" : "")}");
                _busyUntil = Time.time + 4.5f; // in case it gets stuck half way
            }
            else ActionLog.Did($"{key}, ignored while it is still moving ({_poses.Phase})");
        }
        else if (pressed || inventory) ActionLog.Did($"{(pressed ? "PDA" : "inventory")} key, not possible during a longer action");
        ReadLight();
        ReadMouse(now);
        if (_screen == null) return;
        bool turnsPage = (keys.Wheel.Value == PdaWheel.Page) != (keys.WheelModifier.Value != KeyCode.None && Input.GetKey(keys.WheelModifier.Value));
        float wheel = Cursor.visible ? 0f : Input.mouseScrollDelta.y;
        if (wheel != 0f) _lastUse = Time.time;
        if (wheel != 0f && !turnsPage && !now.LongAction && UsesWheel) MoveCloser(wheel * (keys.InvertDistance.Value ? -1f : 1f));
        ReadInspect(now);
        ReadWipe(now);
        // Whoever uses it wants to see it.
        if (_low && !now.LongAction && CanUse && (Pressed(keys) is { } used ? $"{used} key" : turnsPage && wheel != 0f ? "wheel on the page" : null) is { } why) Lower(false, why);
        if (now.LongAction || !CanUse)
        {
            if (Pressed(keys) is { } early) ActionLog.Did($"{early} key, the PDA is not ready for it ({_rules.Mode}, {_poses.Phase})");
            return;
        }

        // Faster than a thumb: what was pressed before happens first, so this key means what it does on the new page.
        if (_whenPressed != null && new[] { keys.Left, keys.Right, keys.Up, keys.Down, keys.Select }.Any(k => Input.GetKeyDown(k.Value))) RunPressed();

        int turn = (Input.GetKeyDown(keys.Right.Value) ? 1 : 0) - (Input.GetKeyDown(keys.Left.Value) ? 1 : 0);
        bool layers = _page == PdaPage.Map && _screen.Layers.IsOpen;
        if (layers && turn < 0) Press(ThumbSpot.Left, "left key", () => { _screen?.Layers.Close("left key"); _contentMoves = 3; });
        else if (PdaPages.Beside(_page, turn) != _page) Press(turn > 0 ? ThumbSpot.Right : ThumbSpot.Left, turn > 0 ? "right key" : "left key", () => Open(PdaPages.Beside(_page, turn)));
        else if (turn != 0) ActionLog.Did(turn > 0 ? "right key, this is the last page" : "left key, this is the first page");

        wheel *= keys.InvertScroll.Value ? -1f : 1f;
        if (_held != null || !turnsPage) wheel = 0f; // the mouse button holds something, and the thumb stays with it
        if (wheel != 0f && _page == PdaPage.Settings) RunPressed(); // a click means the line it was on, not the next one there
        if (wheel != 0f && _page switch
        {
            PdaPage.Map => layers && (!UsesMouse || _screen.Layers.Contains(_pointer.X, _pointer.Y)) ? _screen.Layers.Move(wheel > 0f ? -1 : 1) : _mapShown && ZoomMap(wheel), PdaPage.Tasks => _screen.Tasks.Scroll(-wheel),
            PdaPage.Notices => _screen.Notices.Scroll(-wheel), PdaPage.Stats => _screen.Stats.Scroll(-wheel), _ => _screen.Options.Cursor.Move(wheel > 0f ? -1 : 1),
        })
        {
            // The wheel answers at once, and the thumb follows as well as it can.
            _sounds.Scroll();
            ActionLog.Goes($"wheel on {_page}", Where);
            if (!_thumb.IsOnItsWay && !_wipe.IsOn) _thumb.Start(wheel > 0f ? ThumbSpot.Up : ThumbSpot.Down);
        }
        bool select = Input.GetKeyDown(keys.Select.Value) || keys.Select.Value == KeyCode.Return && Input.GetKeyDown(KeyCode.KeypadEnter);
        if (_page == PdaPage.Map && !layers)
        {
            bool down = Input.GetKeyDown(keys.Down.Value);
            if (select && PdaMap.IsMoved) Press(ThumbSpot.Ok, "OK key", FollowPlayer);
            else if (PdaMap.Now != null && (down || Input.GetKeyDown(keys.Up.Value))) Press(down ? ThumbSpot.Down : ThumbSpot.Up, down ? "down key" : "up key", () => { _nextStep = Time.time + 0.32f; if (_page == PdaPage.Map) _screen?.Layers.Open("key"); });
            else if (Pressed(keys) is { } idle && idle != "left" && idle != "right") ActionLog.Did($"{idle} key, nothing to do on the map");
            return;
        }

        // Through the groups of the settings, for whoever does not want to pass every line.
        if (_page == PdaPage.Settings && keys.TabModifier.Value != KeyCode.None && Input.GetKey(keys.TabModifier.Value))
        {
            int jump = (Input.GetKeyDown(keys.Down.Value) ? 1 : 0) - (Input.GetKeyDown(keys.Up.Value) ? 1 : 0);
            if (jump != 0) Press(jump > 0 ? ThumbSpot.Down : ThumbSpot.Up, jump > 0 ? "down key, next group" : "up key, group before", () => { _nextStep = Time.time + 0.5f; if (_page == PdaPage.Settings && _screen!.Options.Cursor.Jump(jump)) ActionLog.Did($"jumped, {Where()}"); });
            return;
        }

        int step = (Input.GetKeyDown(keys.Down.Value) ? 1 : 0) - (Input.GetKeyDown(keys.Up.Value) ? 1 : 0);
        // Still held after the thumb did something else, or since before the screen was on: it goes back to that arrow.
        if (step == 0 && _whenPressed == null && !_thumb.IsDown && !_thumb.IsOnItsWay) step = (Input.GetKey(keys.Down.Value) ? 1 : 0) - (Input.GetKey(keys.Up.Value) ? 1 : 0);
        if (step != 0) Press(step > 0 ? ThumbSpot.Down : ThumbSpot.Up, step > 0 ? "down key" : "up key", () => { _nextStep = Time.time + 0.32f; Go(step); });
        else if (KeepsDown && _thumb.Spot is (ThumbSpot.Up or ThumbSpot.Down) && Time.time >= _nextStep)
        {
            _nextStep = Time.time + 0.11f; // held down: keeps going
            if (Go(_thumb.Spot == ThumbSpot.Down ? 1 : -1)) _sounds.Scroll();
        }
        if (_page == PdaPage.Tasks && select)
            Press(ThumbSpot.Ok, "OK key", () => { if (_page == PdaPage.Tasks && _screen!.Tasks.Toggle()) TellTask(); });
        else if (layers && select)
            Press(ThumbSpot.Ok, "OK key", () => { if (_page == PdaPage.Map && _screen!.Layers.IsOpen) _screen.Layers.Press(); });
        else if (_page == PdaPage.Settings && select)
            Press(ThumbSpot.Ok, "OK key", () => { if (_page == PdaPage.Settings) _screen!.Options.Step(1, true); });
    }

    /// <summary>The pointer goes as fast as the player is used to from the game.</summary>
    private void ReadSensitivity()
    {
        try
        {
            if (Singleton<EFT.Settings.SettingsManager>.Instance?.Control?.Settings?.MouseSensitivity is not { } setting || setting.Value == _sensitivity) return;
            _sensitivity = setting.Value;
            Plugin.Logger.LogInfo($"The pointer uses the game's mouse sensitivity, {_sensitivity:F2}");
        }
        catch (Exception e) { Plugin.Logger.LogWarning($"Cannot read the game's mouse sensitivity, the pointer keeps {_sensitivity:F2}: {e.Message}"); }
    }

    /// <summary>Wiping the glass: with its key, or by itself when it is hard to read and the player only looks.</summary>
    private void ReadWipe(PlayerContext now)
    {
        Settings keys = Plugin.Settings;
        bool asked = keys.Wipe.Value != KeyCode.None && Input.GetKeyDown(keys.Wipe.Value), can = !now.LongAction && CanPress && _poses.Phase == PosePhase.Holding && !_inspect.IsOn && _held == null && !_dragging && !_thumb.IsOnItsWay && !_thumb.IsDown;
        if (!asked && !(can && keys.WipeAlone.Value && !_looking && !_low && WipeMotion.IsDue(_weather!.Cover, Time.time - _lastUse, Time.time - _lastWipe))) return;
        if (!can || _wipe.IsOn) { ActionLog.Did($"wipe key, not possible now ({_rules.Mode}, {_poses.Phase})"); return; }
        _wipe.Start(_weather!.Cover);
        _sounds.Wipe(_wipe);
        ActionLog.Did($"wiping {(_weather!.IsSnow ? "snow" : "rain")} off the glass ({_wipe.Style}, {_wipe.Length:F1} s), {_weather.Cover:P0} wet{(asked ? ", with the key" : "")}");
    }

    /// <summary>From one way to lie to another past a third, in one curve. Two Slerps in a third would each take the shorter way round, and change their mind in the middle.</summary>
    private static Quaternion Turned(Quaternion from, Quaternion past, Quaternion to, float t)
    {
        float a = (1f - t) * (1f - t), one = Quaternion.Dot(from, past) < 0f ? -1f : 1f, other = Quaternion.Dot(past, to) < 0f ? -one : one, b = 2f * t * (1f - t) * one, c = t * t * other;
        return new Quaternion(a * from.x + b * past.x + c * to.x, a * from.y + b * past.y + c * to.y, a * from.z + b * past.z + c * to.z, a * from.w + b * past.w + c * to.w).normalized;
    }

    private void UpdateWipe(float dt, bool atEase)
    {
        if (!_wipe.IsOn) return;
        if (!atEase) { _sounds.BreakOff(); _wipe.Interrupt(dt); return; } // the hand lets go from where it is, and _rightHand ends it
        _wipe.Update(dt);
        if (_wipe.Wiped is { } glove) { _weather!.Wipe(glove); _lastWipe = Time.time; }
    }

    /// <summary>Looking the PDA over. Whatever else the player does with it ends that first.</summary>
    private void ReadInspect(PlayerContext now)
    {
        Settings keys = Plugin.Settings;
        if (Input.GetKeyDown(keys.Inspect.Value) && !Input.GetKey(KeyCode.LeftAlt))
        {
            if (_inspect.IsRunning) { _inspect.End(); ActionLog.Did("inspect key, stopped looking it over"); }
            else if (!now.LongAction && CanPress && _poses.Phase == PosePhase.Holding && !_inspect.IsOn)
            {
                RunPressed();
                _inspect.Start();
                _sounds.Inspect();
                ActionLog.Did("inspect key, looking it over");
            }
            else ActionLog.Did($"inspect key, not possible now ({_rules.Mode}, {_poses.Phase})");
        }
        else if (_inspect.IsRunning && Pressed(keys) is { } other) { _inspect.End(); ActionLog.Did($"{other} key, stopped looking it over"); }
    }

    /// <summary>The name of the PDA's key that was pressed just now, for the log.</summary>
    private static string? Pressed(Settings keys) =>
        Input.GetKeyDown(keys.Left.Value) ? "left" : Input.GetKeyDown(keys.Right.Value) ? "right" : Input.GetKeyDown(keys.Up.Value) ? "up"
        : Input.GetKeyDown(keys.Down.Value) ? "down" : Input.GetKeyDown(keys.Select.Value) ? "OK" : null;

    /// <summary>
    /// The mouse belongs to the PDA from the moment its screen is on until it is put away. Not while the game shows its
    /// own mouse for a menu, and not while the PDA is out of view because the hands do something else.
    /// </summary>
    /// <remarks>Not while it is lowered either: then the player wants to see where they are going.</remarks>
    internal bool HasMouse => !_low && HasButtons;

    /// <summary>The mouse buttons do nothing in the game, also while the PDA is lowered.</summary>
    internal bool HasButtons => _screen != null && _rules.Mode == PdaMode.TwoHanded && _poses.Phase is PosePhase.Drawing or PosePhase.Holding
        && _poses.DeviceVisible && _lowered < OutOfView && _power.State == ScreenState.On && !Cursor.visible && !GamePlayerOwner.IgnoreInput;

    /// <summary>Its movement too: it moves the pointer, and the player does not turn, unless the look key is held.</summary>
    internal bool UsesMouse => KeepsView && Time.time >= _looksUntil;

    /// <summary>The body does not turn with the mouse. The head still can, with the game's free look key.</summary>
    internal bool KeepsView => HasMouse && !Input.GetKey(Plugin.Settings.Look.Value);

    /// <summary>The game's free look key is held and the mouse moves: the pointer waits.</summary>
    internal void LooksFreely() => _looksUntil = Time.time + 0.12f;

    /// <summary>The pointer goes with the mouse at once. The thumb leans after it, and a click happens when the pad is down.</summary>
    private void ReadMouse(PlayerContext now)
    {
        if (_screen == null) return;
        TellMouse();
        if (_screen.IsBooting)
        {
            _screen.Point(false, _pointer.X, _pointer.Y);
            _pointer.Rest();
            return;
        }
        bool uses = !now.LongAction && UsesMouse;
        if (!uses)
        {
            _dragging = _pointing = false;
            _held = null;
            _pointer.Rest();
            _thumb.Steer(0f, 0f);
            if (_screen.Point(!now.LongAction && HasMouse, _pointer.X, _pointer.Y)) _contentMoves = 3;
            return;
        }
        if (!_pointing) { _pointing = true; ReadSensitivity(); } // again after every menu: it may have been changed there
        float size = _left?.Scale ?? 1f, distance = _eye != null && _device != null ? Vector3.Distance(_eye.position, _device.transform.position) : 0f;
        float speed = ScreenPointer.PerAxis(_sensitivity, Mathf.Clamp(distance, 0.1f, 0.4f), _screen.Unit.Screen.Width / PdaScreen.PageWidth * size);
        _pointer.Move(Input.GetAxisRaw("Mouse X") * speed, Input.GetAxisRaw("Mouse Y") * speed, Time.unscaledDeltaTime);
        _thumb.Steer(_pointer.LeanX, _pointer.LeanY);
        if (_pointer.MovedX != 0f || _pointer.MovedY != 0f || Input.GetMouseButton(0)) _lastUse = Time.time;

        if (Input.GetMouseButtonDown(0) && _inspect.IsOn)
        {
            // The page may point anywhere now, so this click only brings it back.
            if (_inspect.IsRunning) ActionLog.Did("click, stopped looking it over");
            _inspect.End();
        }
        else if (Input.GetMouseButtonDown(0))
        {
            // What was pointed at counts, also when the mouse or the list moves on before the thumb is down.
            RunPressed();
            bool inWindow = _screen.InWindow(_pointer.X, _pointer.Y);
            ScreenButton? button = _screen.ButtonAt(_pointer.X, _pointer.Y);
            string? task = button == null && _page == PdaPage.Tasks && inWindow ? _screen.Tasks.IdAt(_screen.WindowY(_pointer.Y)) : null;
            _dragging = button == null && _page == PdaPage.Map && inWindow;
            _held = button?.Hold != null ? button : null;
            (float x, float y) = (_pointer.X, _pointer.Y);
            string at = button != null ? button.Name : task != null ? "a task" : _dragging ? "the map" : "an empty place";
            _pressed = $"click on {at} at {x:F0}, {y:F0}";
            _whenPressed = () => Click(button, task, x, y);
            _wantedSpot = ThumbSpot.Ok;
            if (_wipe.IsOn) { _early = false; RunPressed(); } // the thumb is busy, and nobody should wait for it
            else if (!(_early = !CanPress)) _thumb.StartHere();
        }
        _dragging &= Input.GetMouseButton(0) && _page == PdaPage.Map;
        if (_dragging && _mapShown && (_pointer.MovedX != 0f || _pointer.MovedY != 0f) && PdaMap.Pan(_pointer.MovedX, -_pointer.MovedY))
        {
            _contentMoves = 3;
            ActionLog.Goes("map dragged", null, false);
        }
        if (_held != null && !(Input.GetMouseButton(0) && _held.Shown)) _held = null;
        if (_held != null && _thumb.IsDown && _whenPressed == null)
        {
            _held.HoldAt(_pointer.X, _pointer.Y, Time.deltaTime);
            ActionLog.Goes($"holding {_held.Name}", Where, false);
            _contentMoves = 3;
        }
        if (_screen.Point(true, _pointer.X, _pointer.Y)) _contentMoves = 3;
    }

    /// <summary>What the buttons on the screen do.</summary>
    private PdaActions Actions() => new()
    {
        Open = page => { if (page != _page) Open(page); else if (page == PdaPage.Map) FollowPlayer(); },
        Zoom = notches => { if (_mapShown && PdaMap.Zoom(notches)) { _contentMoves = 3; ActionLog.Goes("map zoomed", Where); } },
        ZoomTo = level => { if (_mapShown && PdaMap.ZoomTo(level)) { _contentMoves = 3; ActionLog.Goes("map zoomed", Where); } },
        // The map goes the other way than the view.
        Pan = (right, up) => { if (_mapShown && PdaMap.Pan(-right, -up)) _contentMoves = 3; },
        Follow = FollowPlayer,
    };

    /// <summary>For the log: what the page shows now.</summary>
    private string Where() => _screen == null ? "" : _page switch
    {
        PdaPage.Map when _screen.Layers.IsOpen => $"on {_screen.Layers.Picked}",
        PdaPage.Map => PdaMap.ZoomLevel is { } zoom ? $"zoom {zoom:P0}" : "",
        PdaPage.Tasks => $"task {_screen.Tasks.Index + 1} of {_screen.Tasks.Count}, {_screen.Tasks.Selected?.Name}, scrolled {_screen.Tasks.Place:P0}",
        PdaPage.Notices => $"scrolled {_screen.Notices.Scrolling.Place:P0}", PdaPage.Stats => $"scrolled {_screen.Stats.Scrolling.Place:P0}",
        _ => $"on {_screen.Options.Cursor.Section} / {_screen.Options.Cursor.Selected.Name}",
    };

    private void TellTask() => ActionLog.Did($"task {_screen!.Tasks.Selected?.Name} {(_screen.Tasks.IsOpen ? "opened" : "closed")}");

    private int _known; // entries of the diary that were announced
    private bool _looking, _menu;

    /// <summary>A signal for new entries of the kinds that the diary shows. Several at once make one signal.</summary>
    private void TellNews()
    {
        IReadOnlyList<Notice> all = _watch!.Notices.All;
        if (all.Count <= _known) return;
        Settings show = Plugin.Settings;
        bool shown = all.Take(all.Count - _known).Any(n => (n.Kind == NoticeKind.Achievement ? show.DiaryAchievements : show.DiaryObjectives).Value);
        ActionLog.Did($"{all.Count - _known} new in the diary{(shown ? "" : ", hidden by the diary's switches")}");
        _known = all.Count;
        if (shown) _sounds.Entry();
    }

    /// <summary>Who has the mouse: the PDA, the view, or a menu of the game.</summary>
    private void TellMouse()
    {
        bool menu = Cursor.visible || GamePlayerOwner.IgnoreInput, looking = HasButtons && !_low && !UsesMouse;
        if (menu != _menu) ActionLog.Did(menu ? "a menu of the game is open, the PDA waits" : "the menu of the game is closed, the PDA goes on");
        if (looking != _looking) ActionLog.Did(looking ? "looking around" : "looking around ended");
        (_menu, _looking) = (menu, looking);
    }

    /// <summary>The wheel brings the PDA closer to the eyes or further away. Where it ends up is a setting, so it is remembered.</summary>
    private void MoveCloser(float notches)
    {
        Settings s = Plugin.Settings;
        (float wanted, bool low) = HoldDistance.Turned(s.Distance.Value, _low, notches, s.WheelStep.Value);
        if (low != _low) { Lower(low, "wheel"); return; }
        if (wanted == s.Distance.Value) return;
        s.Distance.Value = wanted;
        ActionLog.Goes("wheel, PDA closer or further", () => $"{Plugin.Settings.Distance.Value:P0} close");
    }

    /// <summary>One notch below the furthest: both hands take it down, nearly out of the view, and the mouse turns the player again.</summary>
    private void Lower(bool low, string why)
    {
        if (_low == low) return;
        _low = low;
        if (low) _inspect.End();
        ActionLog.Did($"{why}, PDA {(low ? "lowered out of the view" : "raised again")}");
    }

    /// <summary>The inventory key was pressed. True: the PDA is in use, so the inventory stays closed.</summary>
    internal bool TakesInventoryKey()
    {
        if (_rules.Mode == PdaMode.Hidden || !IsOut) { KeepAway("inventory key"); return false; }
        if (Plugin.Settings.TabCloses.Value) { _inventoryKey = true; return true; }
        ActionLog.Did("inventory key, refused: the PDA is out");
        _rules.Refuse("Put the PDA away first");
        _sounds.Refused();
        _nextStatus = 0f;
        return true;
    }

    private string ResetText() => Time.time < _savedUntil ? "Done" : Time.time < _resetUntil ? "Press again" : "Reset";

    /// <summary>Only the second press within a few seconds counts.</summary>
    private void ResetSettings()
    {
        if (Time.time >= _resetUntil) { _resetUntil = Time.time + 4f; ActionLog.Did("reset asked for, waiting for a second press"); return; }
        if (Time.time < _resetUntil - 3.5f) return; // a double click is still the first press
        _resetUntil = 0f;
        _savedUntil = Time.time + 1.5f;
        ActionLog.Did("all settings reset, except the keys");
        Plugin.Settings.Reset();
    }

    private bool ZoomMap(float notches) => UsesMouse ? PdaMap.Zoom(notches, _screen!.FromMiddleX(_pointer.X), _screen.FromMiddleY(_pointer.Y)) : PdaMap.Zoom(notches);

    private void FollowPlayer()
    {
        if (!_mapShown || !PdaMap.Follow()) return;
        _contentMoves = 3;
        ActionLog.Did("map follows the player again");
    }

    private void Click(ScreenButton? button, string? task, float x, float y)
    {
        if (button != null)
        {
            if (!button.Shown) return;
            button.Press();
            if (!button.HoldsInside) button.HoldAt(x, y, 0f); // a bar: a short click counts too
            _contentMoves = 3;
        }
        else if (task != null && _page == PdaPage.Tasks && _screen!.Tasks.Click(task)) TellTask();
    }

    private bool Go(int step)
    {
        bool moved = _page switch { PdaPage.Tasks => _screen!.Tasks.Move(step), PdaPage.Notices => _screen!.Notices.Scroll(step), PdaPage.Stats => _screen!.Stats.Scroll(step), PdaPage.Settings => _screen!.Options.Cursor.Move(step), PdaPage.Map => _screen!.Layers.IsOpen && _screen.Layers.Move(step), _ => false };
        if (moved) ActionLog.Goes($"moved on {_page}", Where);
        return moved;
    }

    /// <summary>The thumb is down on the pad and its key is still held.</summary>
    private bool KeepsDown => _thumb.IsDown && _thumb.Spot switch
    {
        ThumbSpot.Up => Input.GetKey(Plugin.Settings.Up.Value), ThumbSpot.Down => Input.GetKey(Plugin.Settings.Down.Value),
        ThumbSpot.Ok => Input.GetMouseButton(0) && UsesMouse, _ => false,
    };

    /// <summary>Brightness, with one or two hands. It is written to the settings file once the key is let go.</summary>
    private void ReadLight()
    {
        Settings keys = Plugin.Settings;
        bool visible = _screen != null && IsOut && _poses.DeviceVisible && _power.State == ScreenState.On;
        // On some keyboards + is a key of its own.
        bool plus = keys.Brighter.Value == KeyCode.Equals;
        bool up = Input.GetKey(keys.Brighter.Value) || plus && Input.GetKey(KeyCode.Plus), down = Input.GetKey(keys.Dimmer.Value);
        if (!visible || up == down)
        {
            if (_light is { } chosen) keys.Brightness.Value = chosen;
            _light = null;
            return;
        }
        bool pressed = Input.GetKeyDown(keys.Dimmer.Value) || Input.GetKeyDown(keys.Brighter.Value) || plus && Input.GetKeyDown(KeyCode.Plus);
        if (!pressed && (_light == null || Time.time < _nextLight)) return;
        _nextLight = Time.time + (pressed ? 0.38f : 0.11f);
        _lightShownUntil = Time.time + 1.5f;
        float before = _light ?? keys.Brightness.Value;
        _light = ScreenLight.Step(before, up ? 1 : -1);
        if (_light == before) return;
        _sounds.Scroll();
        ActionLog.Goes("brightness keys", () => ScreenLight.Text(_light ?? Plugin.Settings.Brightness.Value));
    }

    private bool BothHandsWanted => _rules.Mode == PdaMode.TwoHanded && _poses.Phase is PosePhase.Drawing or PosePhase.Holding;

    /// <summary>There is no weapon to look at, so the game's own key for that belongs to the PDA.</summary>
    internal bool UsesBothHands => _screen != null && _rules.Mode == PdaMode.TwoHanded;

    private bool BothHandsReady => _rules.Mode == PdaMode.TwoHanded && _poses.Phase is PosePhase.Drawing or PosePhase.Holding && _rightHand >= 1f && _vault <= 0f;

    /// <summary>The right thumb can use the pad, and the screen shows what it does.</summary>
    private bool CanPress => CanUse && !_wipe.IsOn;

    /// <summary>The screen follows keys and clicks. While the right hand wipes the glass it does so without the thumb.</summary>
    private bool CanUse => BothHandsReady && _power.State == ScreenState.On && !_screen!.IsBooting;

    private bool IsOut => _device != null && _poses.Phase != PosePhase.Hidden;

    /// <summary>
    /// The player asked for an item in the hands. Healing waits until the PDA is put away; for everything else the
    /// PDA starts to go away now instead of when the item is already there. False: not yet.
    /// </summary>
    internal bool MayTake(Player player, Item? item, Action start)
    {
        if (_startsNow || _player == null || player.Pointer != _player.Pointer || item == null) return true;
        _waiting = null; // whatever waited, the player wants something else now
        if (KeepAway("the hands take something else")) _noRestoreBefore = Time.time + 2f; // it needs a moment to arrive, and is what the player wants
        if (!IsOut || Hands.IsHandgun(item)) return true;

        bool heals = item.TryCast<Meds>() != null || item.TryCast<FoodDrink>() != null;
        ActionLog.Did($"PDA makes way for {(heals ? "healing or food" : "another item")}");
        if (_rules.Mode != PdaMode.Hidden) { _rules.Reset(); _hurried = true; }
        else
        {
            _haste = Hurry;
            _poses.PutAway(Hurry);
            if (_poses.DeviceVisible) _sounds.PutAway(Hurry, _poses.Seconds);
        }
        _noRestoreBefore = Time.time + 2f; // the item needs a moment to arrive in the hands
        if (!heals || !_poses.DeviceVisible) return true;
        Wait(start, false);
        return false;
    }

    /// <summary>A reload is about to start. With the PDA in the left hand it has to go down first. False: not yet.</summary>
    internal bool MayReload(Player.FirearmController gun, Action start)
    {
        if (_startsNow || !IsOut || !_poses.DeviceVisible || _hands == null || !_hands.IsHolding(gun) || _lowered >= OutOfView) return true;
        ActionLog.Did("PDA goes down for a reload");
        Hands hands = _hands;
        Wait(() => { if (hands.IsHolding(gun)) start(); }, _rules.Mode == PdaMode.OneHanded);
        return false;
    }

    private void Wait(Action start, bool forLowering)
    {
        _waiting = start;
        _waitsForLowering = forLowering;
        _waitUntil = Time.time + 1.5f;
    }

    /// <summary>Starts what was held back, once the hand is free or after a while in any case.</summary>
    private void StartWaiting()
    {
        if (_waiting == null) return;
        bool free = !IsOut || !_poses.DeviceVisible || (_waitsForLowering && _lowered >= OutOfView);
        if (!free && Time.time < _waitUntil) return;
        Action start = _waiting;
        _waiting = null;
        if (_waitsForLowering) _lowerUntil = Time.time + 0.3f;
        else _noRestoreBefore = Time.time + 2f;
        _startsNow = true;
        try { start(); }
        catch (Exception e) { Plugin.Logger.LogError($"Starting the held back action failed: {e}"); }
        finally { _startsNow = false; }
    }

    /// <summary>The right thumb goes to the pad, and what it is for happens when the pad is down.</summary>
    private void Press(ThumbSpot spot, string name, Action then)
    {
        // Pressed faster than a thumb can: what is still on its way happens now, so no key press gets lost.
        RunPressed();
        _whenPressed = then;
        _pressed = name;
        _wantedSpot = spot;
        _lastUse = Time.time;
        if (_wipe.IsOn) RunPressed(); else _thumb.Start(spot);
    }

    private void RunPressed()
    {
        Action? then = _whenPressed;
        _whenPressed = null;
        if (then == null) return;
        ActionLog.Did(_pressed);
        _sounds.Pad(); // every press of the pad sounds the same: keys, OK and clicks
        then();
    }

    private void Open(PdaPage page)
    {
        ActionLog.Did($"page {_page} to {page}");
        _page = page;
        _tasks.Refresh();
        _screen!.Show(_page);
        _contentMoves = 3;
    }

    /// <summary>Both thumbs, the buttons under them, and the lights.</summary>
    private void UpdateButtons(float dt)
    {
        bool wanted = _poses.Phase is PosePhase.Drawing or PosePhase.Holding;
        // On the way up the thumb waits until the PDA can be seen. Going away it does not matter how high it is.
        bool inReach = _poses.DeviceVisible && _lowered < OutOfView && _vault <= 0f && (_poses.Phase != PosePhase.Drawing || _poses.Seconds >= DeviceTimes.PowerFrom);
        if (_power.Update(dt, wanted, inReach, wanted ? 1f : 1.3f * _haste))
        {
            ActionLog.Did(_power.IsLit ? $"power button, on, page {_page}" : "power button, off");
            if (_power.IsLit) _sounds.SwitchOn(); else _sounds.SwitchOff();
        }
        if (_screen!.SetPower(_power)) _contentMoves = 3;

        if (CanPress)
        {
            if (_early && _whenPressed != null) _thumb.StartHere(); // the hand has arrived, and presses what was clicked
            _early = false;
        }
        else
        {
            _early &= HasMouse && _whenPressed != null;
            if (!_early && _whenPressed != null) { ActionLog.Did($"{_pressed}, dropped: the PDA is not ready for it"); _whenPressed = null; }
            _thumb.Cancel();
        }
        if (_thumb.Update(dt, KeepsDown) && _thumb.Spot == _wantedSpot) RunPressed();
        _body?.Move(_power.Thumb, _thumb);
        // The lights go out with the page when it restarts.
        _body?.Light(_screen.BootStage is BootStage.Closing or BootStage.Dark ? ScreenState.Dark : _power.State, _power.Since, HasNews);
    }

    /// <summary>Something new in the diary, of a kind that is shown there.</summary>
    private bool HasNews => _watch!.Notices.Unread(Plugin.Settings.DiaryObjectives.Value, Plugin.Settings.DiaryAchievements.Value) > 0;

    /// <summary>True while the wheel belongs to the PDA, so it does not also change the walking speed.</summary>
    internal bool UsesWheel => _screen != null && _rules.Mode == PdaMode.TwoHanded;

    /// <summary>Another interface was picked: the PDA restarts with it, and goes on where it was.</summary>
    private void UpdateRestart(float dt)
    {
        bool moving = _screen!.IsBooting, built = false;
        if (moving) built = _screen.Restart(dt);
        else if (_screen.Follow(Plugin.Settings, _power.State == ScreenState.On && _poses.DeviceVisible, out built)) moving = true;
        if (moving) _contentMoves = 3;
        BootStage stage = _screen.BootStage;
        if (stage != _bootStage)
        {
            if (stage == BootStage.Closing) { _sounds.SwitchOff(); ActionLog.Did($"PDA restarts as {Plugin.Settings.Interface.Value}, page {_page}"); }
            else if (stage == BootStage.Loading) _sounds.SwitchOn();
            else if (stage == BootStage.None) ActionLog.Did($"PDA is ready again, page {_page}");
            _bootStage = stage;
        }
        if (!built) return;
        // What was pointed at or held is gone with the old page.
        (_held, _whenPressed, _dragging, _early) = (null, null, false, false);
        _screen.Show(_page);
        _nextLayerPass = _nextStatus = _nextBars = 0f;
        if (_mapShown) _mapShown = PdaMap.Refit();
    }

    private void UpdateScreen(float dt)
    {
        ShowMap();
        if (_contentMoves > 0 || _screen!.IsBooting || Time.time >= _nextBars) UpdateRestart(dt);
        if (_mapShown && _page == PdaPage.Map) PdaMap.Update(dt);
        // While nothing happens on the page, looking ten times a second is enough.
        bool look = _contentMoves > 0 || Time.time >= _nextBars;
        if (_tasks.Step(_player!, _page == PdaPage.Tasks) is { } tasks) _screen!.Tasks.SetTasks(tasks, _player!.Location);
        bool moving = false;
        switch (_page)
        {
            case PdaPage.Map: moving = _mapShown && PdaMap.IsMoving; break;
            case PdaPage.Tasks:
                _screen!.Tasks.Update(dt);
                moving = _screen.Tasks.IsMoving;
                break;
            case PdaPage.Notices:
                _screen!.Notices.Update(_watch!.Notices.All, Plugin.Settings.DiaryObjectives.Value, Plugin.Settings.DiaryAchievements.Value, _watch.Seconds, dt);
                moving = _screen.Notices.IsMoving;
                if (_poses.Phase == PosePhase.Holding && _power.State == ScreenState.On) _watch.Notices.MarkRead(Plugin.Settings.DiaryObjectives.Value, Plugin.Settings.DiaryAchievements.Value);
                break;
            case PdaPage.Stats: moving = _screen!.Stats.Update(_stats!.Page, _player!, dt); break;
            case PdaPage.Settings: moving = look && _screen!.Options.Update(); break;
        }
        if (_page != PdaPage.Stats) _screen!.Stats.Pause();
        float light = _light ?? Plugin.Settings.Brightness.Value;
        moving |= _screen!.SetLight(light);
        if (moving) _contentMoves = 3;
        else if (_contentMoves > 0) _contentMoves--;
        if (look)
        {
            _nextBars = Time.time + 0.1f;
            _model.Paint(Plugin.Settings.Case.Value);
            _screen.MarkUnread(HasNews);
            UpdateBars(light);
        }
        if (PdaScreen.Touched) { PdaScreen.Touched = false; _contentMoves = 3; }
        if (Time.time >= _nextStatus) UpdateStatus();
    }

    private void UpdateBars(float light)
    {
        ProfileInfo info = _player!.Profile.Info;
        _screen!.UpdateBars(new PageState(_rules.Message, Time.time < _lightShownUntil ? ScreenLight.Text(light) : "", _rules.Mode == PdaMode.TwoHanded,
            Traders.Place(_player.Location), Who(info), _mapShown ? PdaMap.ZoomLevel : null, _mapShown && PdaMap.IsMoved));
    }

    /// <summary>The clock, the raid's time and why there is no map. Once a second.</summary>
    private void UpdateStatus()
    {
        _nextStatus = Time.time + 1f;
        // Maps have see-through parts, so nothing may stay behind them.
        _screen!.SetNotice(PdaMap.Notice(_mapShown));
        string clock = "", left = "";
        bool late = false;
        try { if (Singleton<GameWorld>.Instance?.GameDateTime is { } date) clock = new DateTime(date.Calculate().Ticks).ToString(Plugin.Settings.LongClock.Value ? "HH:mm" : "h:mm tt", System.Globalization.CultureInfo.InvariantCulture); }
        catch (Exception) { /* Some maps have no clock. */ }
        try
        {
            if (Singleton<AbstractGame>.Instance?.GameTimer is { } timer && GameTimerExtension.EscapeTimeSeconds(timer) is > 0f and < 36000f and var seconds)
            {
                left = $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";
                late = seconds < 300f;
            }
        }
        catch (Exception) { /* The hideout has no raid time. */ }
        _screen.SetTimes(left, late, clock);
    }

    private (string Name, int Level, string Text) _who = ("", -1, "");

    private string Who(ProfileInfo info)
    {
        if (_who.Name != info.Nickname || _who.Level != info.Level) _who = (info.Nickname, info.Level, $"{TaskPage.Plain(info.Nickname)}, level {info.Level}");
        return _who.Text;
    }

    private void Close(bool hurry)
    {
        float speed = _haste = hurry ? Hurry : 1f;
        _restoreWeapon = true;
        _restoreUntil = Time.time + 6f;
        if (_poses.Phase is not (PosePhase.Drawing or PosePhase.Holding)) return;
        bool taken = _poses.DeviceVisible;
        _poses.PutAway(speed);
        if (taken) _sounds.PutAway(speed, _poses.Seconds); else _sounds.CancelReach();
    }

    private void TakeOut()
    {
        if (_device == null)
        {
            EndWarmUp();
            _work.Reset();
            MakeArms();
            (_left, _right, _) = _arms!.Value;
            _left.Begin();
            _right.Begin();
            BuildDevice();
            _mapShown = false;
            _measured = "";
            _oneHand = _aim = _rightHand = _lowered = _vault = _side = 0f;
            _inRightHand = false;
            _gunCalm = _gunReady = 0f;
            if (_rules.Mode == PdaMode.OneHanded) _oneHand = 1f; // straight from below to the side, not past the gun
            _followedView = null;
            _nextMapTry = _nextStatus = _nextBars = 0f;
            _nextReport = Time.time + 3f; // the first one tells what taking it out has cost
            _power.Reset();
            _thumb.Reset();
            _whenPressed = null;
            _follow = Vector3.zero;
            _gunMiddle = RestWrist;
            _sway = _swaySpeed = Vector3.zero;
            _turn = _sprint = _clear = 0f;
            _clearance.Reset();
            _held = null;
            _early = false;
            _inspect.Reset();
            _carry.Reset();
            _idle.Reset();
            _wipe.Reset();
            _lastUse = Time.time;
            _straight = null;
            _eyeHeight = float.NaN;
            _near.Set(Plugin.Settings.Distance.Value);
            _down.Set(0f);
            _low = false;
            _bootStage = BootStage.None;
            if (!_comesBack) _page = PdaPages.First(Plugin.Settings.OpenOn.Value, _page);
            _comesBack = false;
            _screen!.Show(_page);
            _tasks.Refresh();
        }
        if (_poses.DeviceVisible) _sounds.Return(); else _sounds.Draw();
        _poses.Draw();
    }

    private void ShowMap()
    {
        if (!_mapShown && PdaMap.Now != null && _poses.Phase != PosePhase.PuttingAway && Time.time >= _nextMapTry)
        {
            _nextMapTry = Time.time + 1f;
            _mapShown = PdaMap.TryShow(_screen!.Host);
            Plugin.Logger.LogInfo($"{PdaMap.Name} accepted the PDA screen: {_mapShown}");
            _nextLayerPass = 0f;
        }
        if (_mapShown && _page == PdaPage.Map && Time.time >= _nextLayerPass)
        {
            _nextLayerPass = Time.time + 0.5f;
            _screen!.ShowNewParts();
        }
    }

    /// <summary>Called right after the game has posed the main player's body.</summary>
    internal void AfterPlayerPosed(Player player)
    {
        if (_device == null || _player == null || player.Pointer != _player.Pointer) return;
        using var _ = _work.Measure();
        _playerFrame = Time.frameCount;
        if (!_cameraLast || _cameraFrame < Time.frameCount - 2) Place();
    }

    /// <summary>
    /// Called right after the game has moved the camera. When that is after the body, only now is the view final.
    /// Placing the PDA earlier leaves it one frame behind: up to 8 cm while running, and different every frame.
    /// </summary>
    internal void AfterCameraMoved()
    {
        if (_device == null) return;
        using var _ = _work.Measure();
        _cameraFrame = Time.frameCount;
        _cameraLast = _playerFrame == Time.frameCount;
        if (_cameraLast) Place();
    }

    private void Place()
    {
        if (_player == null || _device == null || _left == null || _posedFrame == Time.frameCount) return;
        _posedFrame = Time.frameCount;

        try { PlaceDeviceAndArms(); }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"Posing failed, putting the PDA away: {e}");
            Fail();
        }
    }

    private void PlaceDeviceAndArms()
    {
        Camera? camera = Camera.main;
        if (camera == null) return;
        Transform eye = _eye = camera.transform;
        Vector3 eyes = _eyeWhenPosed = eye.position;
        Quaternion facing = Ahead(eye.rotation);
        float heading = facing.eulerAngles.y;
        float beside = Mathf.SmoothStep(0f, 1f, _oneHand), one = beside * (1f - _poses.Current.Away), aim = Mathf.SmoothStep(0f, 1f, _aim);
        _near.Update(Plugin.Settings.Distance.Value, Time.deltaTime);
        // One hand holds it beside the gun, so only with both it comes closer.
        float both = Mathf.SmoothStep(0f, 1f, 1f - _oneHand), near = both * _near.Now * (1f - 0.7f * _inspect.Amount) * (1f - 0.7f * _wipe.Offered);
        // Looking it over and wiping it need it in front of the eyes.
        _down.Update(_low && !_wipe.IsOn && !_inspect.IsOn ? 1f : 0f, Time.deltaTime);
        Pose now = PdaPoses.Lowered(PdaPoses.Closer(_poses.Current, near, camera.fieldOfView, Mathf.Lerp(0.5f, Plugin.Settings.High.Value, both)), both * _down.Now, camera.fieldOfView, ArmPoser.Unit.Height), seen = _inspect.Now, place = Pose.Lerp(PdaPoses.OneHand, PdaPoses.Aim, aim);
        Pose pose = Pose.Lerp(Pose.Lerp(now, place with { Weight = now.Weight }, one),
            Pose.Lerp(now, SidePath.At(now, PdaPoses.Hold, PdaPoses.Away, place), beside), _side);
        aim *= one;

        // Everything is in the size of the game's arms, which are smaller than real ones.
        float scale = _left!.Scale, dt = Time.deltaTime;
        Vector3 offset = new(pose.X, pose.Y, pose.Z);
        Vector3 wrist = Quaternion.Inverse(facing) * (_right!.PalmAt - eyes) / scale;

        // Weight: the hands trail a little when the view turns, breathe, and move with the gun hand's steps.
        Quaternion gunHand = _right.Palm.rotation, hand = Quaternion.Inverse(facing) * gunHand;
        if (_followedView is not { } followed) { followed = _lastView = facing; _steadyWrist = RestWrist; _steadyHand = hand; }
        followed = Quaternion.RotateTowards(facing, Quaternion.Slerp(followed, facing, 1f - Mathf.Exp(-13f * dt)), 3.5f);
        _followedView = followed;

        // Learn where the gun hand rests, but only while the view is calm: a turn swings the gun far to the left.
        bool calm = Quaternion.Angle(_lastView, facing) < 12f * dt && _oneHand >= 1f && _aim <= 0f && _sprint <= 0f;
        // The PDA and the arms are heavy: turning leaves them behind for a moment, and they swing back.
        Quaternion turned = Quaternion.Inverse(_lastView) * facing;
        if (turned.w < 0f) turned = new Quaternion(-turned.x, -turned.y, -turned.z, -turned.w);
        float perSecond = dt > 0.0001f && turned.w > 0.9f ? 2f * Mathf.Rad2Deg / dt : 0f; // more than that is not a turn, but being moved
        float heft = Plugin.Settings.Motion.Value * (1f - aim) * (1f - 0.6f * one) * (1f - pose.Away) * (1f - 0.35f * near);
        _lastView = facing;
        if (calm)
        {
            float learn = 1f - Mathf.Exp(-2.5f * dt);
            _steadyWrist = RestWrist + Vector3.ClampMagnitude(Vector3.Lerp(_steadyWrist, wrist, learn) - RestWrist, 0.05f);
            _steadyHand = Quaternion.Slerp(_steadyHand, hand, learn);
        }

        // While the gun is drawn or reloaded it swings all over the view, and the PDA must not swing along.
        bool rests = _oneHand >= 1f && _lowered <= 0f && _poses.Phase == PosePhase.Holding;
        if (!rests) _gunCalm = 0f;
        else if (_gunCalm < 0.25f) _gunCalm = Vector3.Distance(wrist, RestWrist) < 0.06f ? _gunCalm + dt : 0f;
        _gunReady = Mathf.MoveTowards(_gunReady, _gunCalm >= 0.25f ? 1f : 0f, dt / 0.30f);

        // Steps move the PDA a little with the gun. When the gun swings towards the PDA, both arms swing
        // together: the PDA keeps its place next to the gun, so the gun cannot cut into it.
        Vector3 moved = wrist - _steadyWrist;
        Vector3 follow = Vector3.ClampMagnitude(moved, 0.02f) * 0.6f;
        if (moved.x < 0f) follow.x = Mathf.Max(moved.x, -0.22f);
        // Sprinting pumps the gun hand up and down in front of the body: nothing to follow, only to stay clear of.
        bool sprinting = _player!.IsSprintEnabled;
        _sprint = Mathf.MoveTowards(_sprint, sprinting ? 1f : 0f, dt / (sprinting ? 0.26f : 0.50f));
        float run = Mathf.SmoothStep(0f, 1f, _sprint), swing = one * (1f - aim) * (1f - run) * _gunReady;
        float turn = Mathf.Clamp(Mathf.DeltaAngle(0f, (hand * Quaternion.Inverse(_steadyHand)).eulerAngles.y), -25f, 0f);
        // Quick to make room for the gun, slow to come back, and never in one jump.
        _follow = Vector3.Lerp(_follow, follow, 1f - Mathf.Exp((follow.x < _follow.x ? -24f : -7f) * dt));
        _turn = Mathf.Lerp(_turn, turn, 1f - Mathf.Exp((turn < _turn ? -24f : -7f) * dt));
        Quaternion swung = Quaternion.Euler(0f, _turn * swing, 0f);
        offset = _steadyWrist + swung * (offset - _steadyWrist) + _follow * swing;

        // Sprinting with the gun: the PDA goes lower and to the left, and further if this gun swings further.
        offset += PdaPoses.Sprint * (run * one * (1f - aim));
        float clear = 0f;
        if (_sprint > 0f && _oneHand >= 1f) clear = _clearance.Shift(GunPoints(eye, scale), offset.x, offset.y, offset.z, dt);
        _clear = Mathf.Lerp(_clear, clear, 1f - Mathf.Exp((clear < _clear ? -9f : -4f) * dt));
        offset.x += _clear * run * one * (1f - aim);

        // Running sways the hand and the PDA together, in step with the gun arm. The arm moves in jerks, so the
        // PDA takes a small part of it, through a spring that cannot jump.
        _gunMiddle = Vector3.Lerp(_gunMiddle, wrist, 1f - Mathf.Exp(-1.8f * dt));
        Vector3 pump = Vector3.ClampMagnitude((wrist - _gunMiddle) * 0.22f, 0.022f) * (run * one * (1f - aim));
        _sway = Vector3.SmoothDamp(_sway, pump, ref _swaySpeed, 0.11f, 1f, Mathf.Max(dt, 0.0001f));
        // With both hands on the PDA there is no gun arm to follow, so it sways with the steps.
        Vector3 velocity = _player.Velocity;
        float walk = Mathf.Clamp01(Mathf.Sqrt(velocity.x * velocity.x + velocity.z * velocity.z) / 3.2f) * 0.75f;
        float effort = Mathf.Max(run, walk) * both;
        Vector3 other = Quaternion.Inverse(facing) * (_left.PalmAt - eyes) / scale;
        // Jumping, landing and crouching: what the eyes do.
        float rise = dt > 0.0001f && !float.IsNaN(_eyeHeight) ? (eyes.y - _eyeHeight) / dt : 0f;
        _eyeHeight = eyes.y;
        Vector3 going = Quaternion.Inverse(Quaternion.Euler(0f, heading, 0f)) * velocity;
        _carry.Update(new CarryMotion.Body(turned.y * perSecond, -turned.x * perSecond, going.x, going.z, rise, effort, run * both, wrist.z - other.z), dt);
        _idle.Update(dt, !Plugin.Settings.Idle.Value || _poses.Phase != PosePhase.Holding || _inspect.IsOn || _wipe.IsOn || _held != null || _dragging || effort > 0.15f || run > 0f || aim > 0f);
        Pose moves = Pose.Add(Pose.Add(default, _carry.Now, heft), _idle.Now, heft);
        Vector3 sway = _sway;
        _swayMost = Mathf.Max(_swayMost, sway.magnitude, new Vector3(moves.X, moves.Y, moves.Z).magnitude);
        // The left hand offers it to the glove that wipes it.
        moves = Pose.Add(moves, _wipe.Give, 1f);
        // Another case is as wide as it is: its screen comes in front of the eyes, and beside the gun it stays clear of it as well.
        offset += Placing(pose, both * (1f - pose.Away), one * (1f - aim), aim);
        offset += sway + new Vector3(moves.X + seen.X, moves.Y + seen.Y, moves.Z + seen.Z);

        // Crossed arms: the PDA goes where the gun hand really is, so the wrists stay together.
        offset += Vector3.ClampMagnitude(wrist - new Vector3(PdaPoses.AimWristX, PdaPoses.AimWristY, PdaPoses.AimWristZ), 0.2f) * aim;
        float lowered = Mathf.SmoothStep(0f, 1f, _lowered / OutOfView), freed = Mathf.SmoothStep(0f, 1f, (_lowered - OutOfView) / (1f - OutOfView));
        offset.y -= 0.30f * lowered;
        // Vaulting with both hands on the PDA: the right hand takes it a little aside, the left one is free.
        float vault = Mathf.SmoothStep(0f, 1f, _vault);
        offset += new Vector3(0.05f, -0.07f, 0f) * vault;
        if (_inRightHand != _vault > 0f)
        {
            _inRightHand = !_inRightHand;
            (_inRightHand ? _right : _left).PutInHand(_device!.transform);
        }

        Quaternion view = Quaternion.Slerp(followed, facing, aim);
        Quaternion body = Quaternion.Euler(0f, heading, 0f);
        Quaternion frame = Quaternion.Slerp(view, body, pose.Away);
        Vector3 position = eyes + frame * offset * scale;
        // The PDA gives a little under a thumb, on the side where it presses.
        float rightPush = _thumb.Push * 0.5f * (1f + _thumb.Depth), leftPush = _power.Thumb.Press;
        position += frame * new Vector3(0f, 0f, 0.0022f * rightPush + 0.0030f * leftPush);
        var over = new Vector3(seen.Pitch, seen.Yaw, seen.Roll);
        Quaternion look = over == Vector3.zero ? Quaternion.identity : Quaternion.AngleAxis(over.magnitude, over);
        Quaternion rotation = frame * swung * look * Quaternion.Euler(moves.Pitch, moves.Yaw, moves.Roll) * Quaternion.Euler(pose.Pitch - sway.y * 130f, pose.Yaw + 1.1f * rightPush - 1.7f * leftPush + sway.x * 90f, pose.Roll - sway.x * 130f);

        Vector3 elbow = Vector3.Lerp(PdaPoses.LeftElbow, new Vector3(-0.6f, -1f, 0.1f), aim), rightElbow = PdaPoses.Way(ArmPoser.Unit.RightElbow);
        elbow = Vector3.Lerp(elbow, PdaPoses.Way(ArmPoser.Unit.LowElbow), pose.Away);
        elbow = Vector3.Lerp(elbow, PdaPoses.BackElbow, seen.HandAngle);
        // With both hands on the PDA, walking and running must not swing the elbows.
        _effort = Mathf.MoveTowards(_effort, _poses.Phase == PosePhase.Holding ? Mathf.Clamp01(effort * 2.5f) : 0f, dt / 0.25f);
        float rate = Mathf.Lerp(14f, 1.2f, _effort);
        Quaternion upright = Quaternion.Euler(0f, heading, 0f);
        _left.Steady(eyes, upright, 1f - one, rate, dt);
        _right.Steady(eyes, upright, 1f - one, rate, dt);
        _left.Hold(position, rotation, pose.Grip * (1f - 0.55f * _idle.LeftLoose), pose.Weight * (1f - freed) * (1f - vault), frame, elbow, ArmPoser.LeftThumb(_power.Thumb));
        if (_lowered <= 0f && _vault <= 0f) _pulled = Mathf.Max(_pulled, _left.Pulled);
        _screen!.Draw(_contentMoves > 0, eye.right, dt);
        _screen.UpdateGlass(camera, upright, dt);
        if (_rightHand > 0f)
        {
            _swung = Mathf.Max(_swung, _left.Swung, _right.Swung);
            Transform held = _device!.transform;
            if (_wipe.IsOn)
            {
                Pose glove = _wipe.Now;
                Quaternion holds = _right.OnDevice.Hand, palm = Turned(holds, holds * PdaPoses.HalfTurned(ArmPoser.Unit), PdaPoses.OnGlass(glove.Away), glove.HandAngle);
                _right.Touch(held, new Vector3(glove.X, glove.Y, glove.Z), palm, glove.Grip, HandJoin.Reach(_rightHand), frame, PdaPoses.WipingElbow(glove.HandAngle, ArmPoser.Unit), ArmPoser.FlatThumb(ArmPoser.RightThumb(_thumb), glove.HandAngle));
            }
            // While the right hand carries the PDA, the PDA follows the hand and not the other way round.
            else if (_inRightHand) _right.Hold(position, rotation, 1f, 1f, frame, rightElbow, ArmPoser.RightThumb(_thumb));
            else
            {
                (float x, float y, float z) = HandJoin.Beside(_rightHand, ArmPoser.Unit.JoinsFrom);
                (Vector3 at, Quaternion lies) = _right.OnDevice;
                _right.Touch(held, at + new Vector3(x, y, z), lies, HandJoin.Grip(_rightHand) * (1f - 0.55f * _idle.RightLoose), HandJoin.Reach(_rightHand), frame, rightElbow, ArmPoser.RightThumb(_thumb));
            }
        }
        else _right.Release();

        // Once per hold: how close the hands came to where they should be.
        string hold = _poses.Phase != PosePhase.Holding ? "" : _aim >= 1f ? "aim" : _oneHand >= 1f && _aim <= 0f ? "one hand" : _rightHand >= 1f ? "two hands" : "";
        if (hold.Length == 0 || _measured.Contains(hold)) return;
        _measured += hold + ";";
        Plugin.Logger.LogInfo($"Pose {hold}: arm scale {_left.Palm.lossyScale.ToString("F3")}, arms pulled {_left.Pulled * 100f:F1} and {_right.Pulled * 100f:F1} cm, " +
            $"right wrist {wrist.ToString("F3")}, fov {camera.fieldOfView:F0}");
    }

    /// <summary>How far this device is held from where the PDA would be. Nothing for the PDA.</summary>
    private static Vector3 Placing(Pose pose, float both, float beside, float aim)
    {
        DeviceUnit unit = ArmPoser.Unit;
        var place = new Vector3(unit.Aside * both - (unit.Width - DeviceUnit.Pda.Width) / 2f * beside, 0f, 0f);
        // Over the gun hand it is the wrist that has to be in the same place.
        return aim <= 0f ? place : place + Quaternion.Euler(pose.Pitch, pose.Yaw, pose.Roll) * ArmPoser.WristMoved * aim;
    }

    /// <summary>
    /// Where the player's body faces. With free look only the head turns, and the PDA stays in front of the body: it keeps
    /// the place it had when the head began to turn.
    /// </summary>
    private UnityEngine.Quaternion Ahead(UnityEngine.Quaternion view)
    {
        Vector2 body = _player!.Rotation; // to the side and up, in degrees
        Vector3 head = _player.HeadRotation;
        Quaternion trunk = Quaternion.Euler(body.y, body.x, 0f), seen = view;
        bool turned = Mathf.Abs(head.x) > 0.05f || Mathf.Abs(head.y) > 0.05f;
        if (!turned || _straight is not { } straight) { _straight = Quaternion.Inverse(trunk) * seen; return view; }
        _looksUntil = Mathf.Max(_looksUntil, Time.time + 0.05f); // also while the head comes back
        return trunk * straight;
    }

    /// <summary>Points from the gun hand to just past the muzzle, from the eyes and in the size of the arms.</summary>
    private IEnumerable<(float, float, float)> GunPoints(Transform eye, float scale)
    {
        Quaternion toView = Quaternion.Inverse(eye.rotation);
        Vector3 eyes = eye.position, hand = toView * (_right!.PalmAt - eyes) / scale, muzzle = hand;
        try { if (_player!.Fireport is { } port) { Vector3 end = port.position; muzzle = toView * (end - eyes) / scale; } }
        catch (Exception) { /* Between two weapons there is no muzzle: the hand alone is enough. */ }
        for (int i = 0; i <= 6; i++)
        {
            Vector3 p = Vector3.LerpUnclamped(hand, muzzle, i / 5f);
            yield return (p.x, p.y, p.z);
        }
    }

    private void Remove()
    {
        _focus.Update(false);
        _poses.Cancel();
        if (_mapShown) PdaMap.Hide();
        _mapShown = false;
        _left?.Restore();
        _right?.Restore();
        _left = _right = null;
        bool keep = _device != null && _screen is { IsAlive: true };
        if (keep) try
        {
            _device!.SetActive(false);
            _device.transform.SetParent(null, false);
            _screen!.Rest();
            _weather!.Clear();
            _kept = (_device, _body, _screen, _weather);
        }
        catch (Exception e)
        {
            keep = false;
            Plugin.Logger.LogWarning($"The PDA could not be kept, it is made anew when it is taken out: {e}");
        }
        if (!keep) Discard(_device, _screen, _weather); // the raid took one of them along, so the rest goes too
        _weather = null;
        _inventoryKey = false;
        _device = null;
        _screen = null;
        _body = null;
        _power.Reset();
        _thumb.Reset();
        _whenPressed = null;
        _haste = 1f;
    }

    /// <summary>Gives the kept PDA back to the game: the raid is over, or something went wrong with it.</summary>
    private void Drop()
    {
        // Also when the player leaves while it is still getting ready: else the map would count as ready in the next raid.
        try { EndWarmUp(); }
        catch (Exception e) { Plugin.Logger.LogWarning($"Getting ready could not be ended cleanly: {e.Message}"); }
        if (_kept is not { } kept) return;
        _kept = null;
        Discard(kept.Device, kept.Screen, kept.Weather);
    }

    private static void Discard(GameObject? device, PdaScreen? screen, DeviceWeather? weather)
    {
        try { screen?.Destroy(); }
        catch (Exception e) { Plugin.Logger.LogWarning($"The PDA's screen could not be removed cleanly: {e.Message}"); }
        try { weather?.Destroy(); }
        catch (Exception e) { Plugin.Logger.LogWarning($"The rain and snow on the PDA could not be removed cleanly: {e.Message}"); }
        if (device != null) Destroy(device);
    }

    private void BuildDevice()
    {
        if (_kept is { } old && (old.Device == null || !old.Screen.IsAlive)) Drop();
        if (_kept == null) Make();
        (_device, _body, _screen, _weather) = _kept!.Value;
        _kept = null;
        if (_device.GetComponent<GlassPasses>() == null) _device.AddComponent<GlassPasses>().Shadow = _screen.Shadow;
        _left!.PutInHand(_device.transform);
    }

    private void MakeArms()
    {
        if (_arms is { } known && known.Of == _player!.Pointer && known.Left.IsAlive && known.Right.IsAlive) return;
        _arms = (new ArmPoser(_player!, true), new ArmPoser(_player!, false), _player!.Pointer);
    }

    // The first time costs: the game prepares its shaders, the map mod opens its map, and the list of tasks is written. All of that
    // happens at the start of the raid, spread over many frames, with the PDA as small as a grain of dust in front of the player.
    private int _warm; // 0: done, else the step
    private float _warmUntil;
    private bool _warmMap, _warmTold;
    private readonly Queue<string> _faces = new(); // traders whose pictures the tasks page will want

    private void WarmUp()
    {
        if (_warm == 0) return;
        if (_device != null || _kept is not { } kept || kept.Device == null || !kept.Screen.IsAlive) { EndWarmUp(); return; }
        Camera? camera = Camera.main;
        if (camera == null) return;
        try
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            string? did = null;
            switch (_warm++)
            {
                case 1: _warmTold = false; _faces.Clear(); MakeArms(); did = "arms"; _warmUntil = Time.time + 25f; break;
                case 2: _sounds.Prepare(); did = "sounds"; break;
                case 3: _tasks.Refresh(); break;
                case 4:
                    kept.Weather.Warm(true);
                    kept.Device.transform.SetParent(null, false);
                    kept.Device.transform.localScale = Vector3.one * 0.002f;
                    kept.Device.SetActive(true);
                    did = "device";
                    break;
                case > 4 and < 400:
                    if (_tasks.Step(_player!, false) is not { } tasks) break;
                    kept.Screen.Tasks.SetTasks(tasks, _player!.Location);
                    foreach (string? trader in tasks.Select(t => t.TraderId).Distinct()) if (trader != null) _faces.Enqueue(trader);
                    did = "task list";
                    _warm = 400;
                    break;
                case < 460:
                    // One in a frame: the page would ask for all of them at once when it is first opened.
                    if (_faces.TryDequeue(out string? face)) Traders.Picture(face);
                    if (PdaMap.Now != null && !_warmMap && _warm % 20 == 2)
                    {
                        _warmMap = PdaMap.TryShow(kept.Screen.Host);
                        // Tried up to a few hundred times, so only the first and the one that worked are worth a line.
                        if (_warmMap || !_warmTold) did = _warmMap ? "map" : "map, not there yet";
                        _warmTold = true;
                        // Not made by the game yet: once more a little later, but not for ever.
                        _warm = _warmMap || Time.time > _warmUntil ? 430 : 400;
                    }
                    break;
                default: EndWarmUp(); return;
            }
            Transform eye = camera.transform;
            if (_warm > 5) kept.Device.transform.SetPositionAndRotation(eye.position + eye.forward * 1.5f, eye.rotation);
            if (_warm > 5) kept.Screen.Draw(true, eye.right, Time.deltaTime);
            if (did != null) Plugin.Logger.LogInfo($"Getting ready, {did}: {watch.Elapsed.TotalMilliseconds:F1} ms");
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"Getting ready stopped, the PDA works without it: {e}");
            EndWarmUp();
        }
    }

    private void EndWarmUp()
    {
        if (_warm == 0) return;
        _warm = 0;
        if (_warmMap) PdaMap.Hide();
        _warmMap = false;
        if (_kept is not { } kept || kept.Device == null) return;
        kept.Weather.Warm(false);
        kept.Device.SetActive(false);
        kept.Device.transform.localScale = Vector3.one;
        if (kept.Screen.IsAlive) kept.Screen.Rest();
    }

    private DeviceBody? MakeCase(Transform device)
    {
        _model.Finish();
        if (_model.AddTo(device) is { } body) return body;
        // Better a plain box than no PDA.
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = "Box";
        Destroy(box.GetComponent<Collider>());
        box.transform.SetParent(device, false);
        box.transform.localScale = new Vector3(_model.Unit.Width, _model.Unit.Height, _model.Unit.Depth);
        return null;
    }

    /// <summary>A whole PDA with its screen, out of sight until it is needed.</summary>
    private void Make()
    {
        var device = new GameObject("FieldTerminal");
        PdaScreen? screen = null;
        try
        {
            device.SetActive(false);
            DeviceBody? body = MakeCase(device.transform);
            screen = new PdaScreen(device.transform, Actions(), Lines(), () => { _contentMoves = 3; _nextStatus = 0f; }, _model.Unit);
            _kept = (device, body, screen, new DeviceWeather(device.transform, screen.Middle, _model, screen.PageTexture));
        }
        catch (Exception)
        {
            Discard(device, screen, null);
            throw;
        }
    }
}

[HarmonyPatch(typeof(Player), nameof(Player.LateUpdate))]
internal static class PlayerLateUpdatePatch
{
    private static void Postfix(Player __instance) => PdaController.Instance?.AfterPlayerPosed(__instance);
}

[HarmonyPatch(typeof(EFT.CameraControl.PlayerCameraController), nameof(EFT.CameraControl.PlayerCameraController.LateUpdate))]
internal static class CameraLateUpdatePatch
{
    private static void Postfix() => PdaController.Instance?.AfterCameraMoved();
}
