using FieldTerminal.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FieldTerminal;

/// <param name="Message">Why something is not possible.</param>
/// <param name="Note">What was just set.</param>
/// <param name="Zoom">How close the map is, 0 to 1. Null without a map.</param>
/// <param name="Moved">The map is not where the player is.</param>
internal readonly record struct PageState(string Message, string Note, bool TwoHands, string Place, string Who, float? Zoom, bool Moved);

/// <summary>The line under the tabs: what belongs to the page that is shown.</summary>
internal sealed class ContextBar
{
    private const float Size = 11.5f;
    private readonly SegmentBar _segments;
    private readonly TextMeshProUGUI _title, _side, _initial;
    private readonly Image _face, _back;
    private readonly float _x, _width, _height;
    private string _trader = "-", _measured = "-", _sideMeasured = "";
    private float _sideWide;
    private bool _over, _hasTask;

    public ContextBar(PdaScreen screen, Transform canvas, Spot at, PdaActions actions)
    {
        (float x, float y, float width, float height) = at;
        (_x, _width, _height) = (x, width, height);
        _back = PdaScreen.Box(canvas, x, y, 10f, height, Palette.Panel);
        _face = PdaScreen.Box(canvas, x, y, height, height, Palette.Ink);
        _initial = screen.Text(canvas, x, y, height, height, Size, Palette.Ash, TextAlignmentOptions.Center);
        _title = screen.Text(canvas, x, y, width - 100f, height, 12.5f, Palette.Text, TextAlignmentOptions.Left);
        _title.overflowMode = TextOverflowModes.Ellipsis;
        _side = screen.Text(canvas, x + width - 130f, y, 128f, height, Size, Palette.Ash, TextAlignmentOptions.Right);
        // On a layer of its own: its buttons are made later, and would lie over the pointer.
        _segments = new SegmentBar(screen, PdaScreen.Place(canvas, 0f, 0f, PdaScreen.PageWidth, PdaScreen.PageHeight), x, y, height, width);
        screen.Buttons.Add(new ScreenButton(() => $"picked task above the map: {screen.Tasks.Selected?.Name}", x, y, width - 100f, height, () => screen.Page == PdaPage.Map && _hasTask, () => actions.Open(PdaPage.Tasks)) { Does = Deed.Page, Hover = over => _over = over });
    }

    public void Show(PdaScreen screen, in PageState now)
    {
        Settings set = Plugin.Settings;
        TaskListView tasks = screen.Tasks;
        PdaTask? task = screen.Page == PdaPage.Map ? tasks.Selected : null;
        _hasTask = task != null;
        SegmentBar.Item Switch(string text, BepInEx.Configuration.ConfigEntry<bool> e) => new(text, e.Value, false, () => e.Value = !e.Value);
        string title = "", side = "";
        switch (screen.Page)
        {
            case PdaPage.Map:
                title = task != null ? TaskPage.Title(task) : now.Place;
                side = tasks.Here == 0 ? "" : tasks.Here == 1 ? "1 task here" : $"{tasks.Here} tasks here";
                _segments.Show("map");
                break;
            case PdaPage.Tasks:
                side = tasks.Count > 0 ? $"{tasks.Index + 1} of {tasks.Count}" : "";
                _segments.Show("tasks", Switch("This map", set.TasksHere), Switch("Any map", set.TasksAny), Switch("Other maps", set.TasksOther));
                break;
            case PdaPage.Notices:
                side = screen.Notices.Count > 0 ? $"{screen.Notices.Count} this raid" : "";
                _segments.Show("diary", Switch("Objectives", set.DiaryObjectives), Switch("Achievements", set.DiaryAchievements));
                break;
            case PdaPage.Stats:
                title = now.Who;
                side = "This raid";
                _segments.Show("stats");
                break;
            default:
                OptionCursor cursor = screen.Options.Cursor;
                _segments.Show("settings", cursor.Sections.Select(s => new SegmentBar.Item(s, null, s == cursor.Section, () => cursor.Open(s))).ToArray());
                break;
        }
        PdaScreen.Set(_title, title);
        // The game's letters are wider than those of the preview, so what does not fit beside the buttons is left out.
        if (side.Length > 0 && _segments.End > 0f)
        {
            if (_sideMeasured != side) (_sideMeasured, _sideWide) = (side, _side.GetPreferredValues(side).x);
            if (_segments.End + 8f + _sideWide > _x + _width) side = "";
        }
        PdaScreen.Set(_side, side);
        _title.color = _over && task != null ? Palette.Bright : Palette.Text;
        _back.enabled = _face.enabled = _initial.enabled = task != null;
        _title.rectTransform.anchoredPosition = new Vector2(_x + (task != null ? _height + 7f : 4f), _title.rectTransform.anchoredPosition.y);
        if (task == null) return;
        if (_measured != title)
        {
            _measured = title;
            _back.rectTransform.sizeDelta = new Vector2(Mathf.Min(_width - 100f, _height + 14f + _title.GetPreferredValues(title).x), _height);
        }
        if (_trader != (task.TraderId ?? ""))
        {
            _trader = task.TraderId ?? "";
            _face.sprite = null;
            _face.color = Palette.Ink;
            string trader = Traders.Name(task.TraderId);
            PdaScreen.Set(_initial, trader.Length > 0 ? trader[..1] : "?");
        }
        if (_face.sprite != null || Traders.Picture(task.TraderId) is not { } picture) return;
        _face.sprite = picture;
        _face.color = Color.white;
        _face.preserveAspect = true;
        PdaScreen.Set(_initial, "");
    }
}

/// <summary>The line at the bottom: which keys work now, why something is not possible, and the time left in the raid.</summary>
internal sealed class FootBar
{
    private const float Size = 11f;

    private sealed record Hint(RectTransform Root, Image Edge, Image Face, TextMeshProUGUI Key, TextMeshProUGUI What);

    private readonly PdaScreen _screen;
    private readonly Skin _skin;
    private readonly RectTransform _root;
    private readonly TextMeshProUGUI _message;
    private readonly List<Hint> _hints = [];
    private readonly float _height;
    private string _shown = "-";

    public FootBar(PdaScreen screen, Transform canvas, Spot at)
    {
        (float x, float y, float width, float height) = at;
        (_screen, _skin, _height) = (screen, screen.Skin, height);
        _root = PdaScreen.Place(canvas, x, y, width, height);
        _message = screen.Text(_root, 3f, 0f, width - 4f, height, 12.5f, Palette.Text, TextAlignmentOptions.Left);
    }

    public void Show(PdaScreen screen, in PageState now)
    {
        PdaPage page = screen.Page;
        TaskListView tasks = screen.Tasks;
        bool scrolls = page == PdaPage.Notices ? screen.Notices.CanScroll : page == PdaPage.Stats && screen.Stats.CanScroll, zooms = page == PdaPage.Map && now.Zoom != null, show = Plugin.Settings.Hints.Value;
        bool layers = page == PdaPage.Map && screen.Layers.IsOpen, grouped = page == PdaPage.Settings && screen.Options.Cursor.Groups.Count > 0, map = page == PdaPage.Map && PdaMap.Now != null;
        string state = $"{now.Message}|{now.Note}|{now.TwoHands}|{page}|{scrolls}|{zooms}|{tasks.Count > 0}|{map}|{now.Moved}|{layers}|{grouped}|{show}|{screen.Unit.Kind}|{Plugin.Settings.KeyState}";
        if (state == _shown) return;
        _shown = state;
        PdaScreen.Touched = true;

        bool refused = now.Message.Length > 0, alone = refused || now.Note.Length > 0;
        PdaScreen.Set(_message, refused ? now.Message : now.Note);
        _message.color = refused ? Palette.Rust : Palette.Text;

        Settings keys = Plugin.Settings;
        var hints = new List<(string, string)>();
        if (alone || !show) { }
        else if (!now.TwoHands)
        {
            hints.Add(($"{Name(keys.HandsModifier.Value)} + {Name(keys.Key.Value)}", "Two hands"));
            if (screen.Unit.Lamp != null && keys.Torch.Value != KeyCode.None) hints.Add((Name(keys.Torch.Value), "Light"));
        }
        else if (layers)
        {
            hints.Add((Name(keys.Down.Value), "Next"));
            hints.Add((Name(keys.Select.Value), "Pick"));
            hints.Add((Name(keys.Left.Value), "Close"));
        }
        else
        {
            string? turned = keys.WheelModifier.Value == KeyCode.None ? null : $"{Name(keys.WheelModifier.Value)} + Wheel";
            bool closer = keys.Wheel.Value == PdaWheel.Distance, moves = page == PdaPage.Map ? zooms : page == PdaPage.Settings || (page == PdaPage.Tasks ? tasks.Count > 0 : scrolls);
            if (page == PdaPage.Map && now.Moved) hints.Add((Name(keys.Select.Value), "Centre"));
            if ((closer ? "Wheel" : turned) is { } near) hints.Add((near, "Closer"));
            if (moves && (closer ? turned : "Wheel") is { } wheel) hints.Add((wheel, page switch { PdaPage.Map => "Zoom", PdaPage.Settings => "Pick", _ => "Scroll" }));
            if (hints.Count < 3 && map) hints.Add((Name(keys.Down.Value), "Layers"));
            if (hints.Count < 3 && grouped && keys.TabModifier.Value != KeyCode.None) hints.Add(($"{Name(keys.TabModifier.Value)} + {Name(keys.Down.Value)}", "Group"));
            // Three at most, or they reach the raid time.
            if (hints.Count < 3 && keys.Look.Value != KeyCode.None) hints.Add((Name(keys.Look.Value), "Look"));
        }

        while (_hints.Count < hints.Count) _hints.Add(New());
        float x = 1f;
        for (int i = 0; i < _hints.Count; i++)
        {
            Hint hint = _hints[i];
            hint.Root.gameObject.SetActive(i < hints.Count);
            if (i >= hints.Count) continue;
            (string key, string what) = hints[i];
            PdaScreen.Set(hint.Key, key);
            PdaScreen.Set(hint.What, what);
            float cap = Wide(hint.Key) + 9f;
            hint.Root.anchoredPosition = new Vector2(x, 0f);
            hint.Edge.rectTransform.sizeDelta = new Vector2(cap, _height - 3f);
            hint.Face.rectTransform.sizeDelta = new Vector2(cap - 1.4f, _height - 4.4f);
            hint.What.rectTransform.anchoredPosition = new Vector2(cap + 4f, 0f);
            x += cap + (what.Length > 0 ? 4f + Wide(hint.What) + 11f : 3f);
        }
    }

    private static float Wide(TextMeshProUGUI label) => label.GetPreferredValues(label.text).x;

    private Hint New()
    {
        RectTransform root = PdaScreen.Place(_root, 0f, 0f, 100f, _height);
        Image edge = PdaScreen.Box(root, 0f, 1.5f, 10f, _height - 3f, Palette.Line), face = PdaScreen.Box(root, 0.7f, 2.2f, 10f, _height - 4.4f, _skin.IsHandheld ? Palette.Raised : Palette.Panel);
        if (_skin.IsHandheld) _skin.Edge(face);
        return new Hint(root, edge, face, _screen.Text(root, 4.5f, 0f, 90f, _height, Size, Palette.Text, TextAlignmentOptions.Left),
            _screen.Text(root, 0f, 0f, 90f, _height, Size, Palette.Ash, TextAlignmentOptions.Left));
    }

    /// <summary>The name of a key as it is printed on it.</summary>
    internal static string Name(KeyCode key) => key switch
    {
        KeyCode.UpArrow => "Up", KeyCode.DownArrow => "Down", KeyCode.LeftArrow => "Left", KeyCode.RightArrow => "Right",
        KeyCode.Return => "Enter", KeyCode.LeftControl or KeyCode.RightControl => "Ctrl", KeyCode.LeftAlt or KeyCode.RightAlt => "Alt",
        KeyCode.LeftShift or KeyCode.RightShift => "Shift", KeyCode.LeftBracket => "[", KeyCode.RightBracket => "]", KeyCode.Mouse0 => "Left mouse", KeyCode.Mouse1 => "Right mouse", KeyCode.Mouse2 => "Middle mouse", _ => key.ToString(),
    };
}
