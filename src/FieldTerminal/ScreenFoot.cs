using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FieldTerminal;

/// <summary>The line at the bottom of the screen: where you are, which keys work now, and the zoom or list position.</summary>
internal sealed class ScreenFoot
{
    private const int Steps = 8;
    private const float Size = 11f;

    private sealed record Hint(RectTransform Root, Image Edge, Image Face, TextMeshProUGUI Key, TextMeshProUGUI What);

    private readonly PdaScreen _screen;
    private readonly RectTransform _root;
    private readonly TextMeshProUGUI _place, _here, _position;
    private readonly List<Hint> _hints = [];
    private readonly Image[] _zoom = new Image[Steps];
    private readonly float _height;
    private string _shown = "-";

    public ScreenFoot(PdaScreen screen, Transform canvas, float top, float width, float height)
    {
        _screen = screen;
        _height = height;
        _root = PdaScreen.Box(canvas, 0f, top, width, height, Palette.Panel).rectTransform;
        PdaScreen.Box(_root, 0f, 0f, width, 0.8f, Palette.Line);
        _place = screen.Text(_root, 7f, 0f, 200f, height, 12.5f, Palette.Text, TextAlignmentOptions.Left);
        _here = screen.Text(_root, 7f, 0f, 120f, height, 12f, Palette.Brass, TextAlignmentOptions.Left);
        _position = screen.Text(_root, width - 97f, 0f, 90f, height, Size, Palette.Ash, TextAlignmentOptions.Right);
        for (int i = 0; i < Steps; i++)
            _zoom[i] = PdaScreen.Box(_root, width - 7f - (Steps - i) * 9f + 2f, height / 2f - 2.5f, 7f, 5f, Palette.Line);
    }

    public void Show(string message, bool twoHands, bool tasksTab, string place, TaskListView tasks, float? zoom)
    {
        int lit = zoom is { } level ? 1 + Mathf.RoundToInt(level * (Steps - 1)) : 0;
        string state = $"{message}|{twoHands}|{tasksTab}|{place}|{tasks.Here}|{tasks.Count}|{tasks.Index}|{tasks.IsOpen}|{lit}";
        if (state == _shown) return;
        _shown = state;

        bool alone = message.Length > 0, map = !tasksTab && !alone;
        PdaScreen.Set(_place, alone ? message : map ? place : "");
        _place.color = alone ? Palette.Rust : Palette.Text;
        PdaScreen.Set(_here, map && tasks.Here > 0 ? tasks.Here == 1 ? "1 task here" : $"{tasks.Here} tasks here" : "");
        PdaScreen.Set(_position, tasksTab && !alone && tasks.Count > 0 ? $"{tasks.Index + 1} of {tasks.Count}" : "");
        for (int i = 0; i < Steps; i++)
        {
            _zoom[i].enabled = map && lit > 0;
            _zoom[i].color = i < lit ? Palette.Bone : Palette.Line;
        }

        float x = 7f;
        if (_place.text.Length > 0) x += Wide(_place) + 9f;
        _here.rectTransform.anchoredPosition = new Vector2(x, 0f);
        if (_here.text.Length > 0) x += Wide(_here) + 9f;

        Settings keys = Plugin.Settings;
        var hints = new List<(string, string)>();
        if (alone) { }
        else if (!twoHands) hints.Add(($"{Name(keys.HandsModifier.Value)} + {Name(keys.Key.Value)}", "Two hands"));
        else if (tasksTab)
        {
            if (tasks.Count > 0)
            {
                hints.Add((Name(keys.Up.Value), ""));
                hints.Add((Name(keys.Down.Value), "Pick"));
                hints.Add((Name(keys.Select.Value), tasks.IsOpen ? "Close" : "Open"));
            }
            hints.Add((Name(keys.Left.Value), "Map"));
        }
        else
        {
            if (lit > 0) hints.Add(("Wheel", "Zoom"));
            hints.Add((Name(keys.Right.Value), "Tasks"));
        }

        while (_hints.Count < hints.Count) _hints.Add(New());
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
            hint.Edge.rectTransform.sizeDelta = new Vector2(cap, _height - 6f);
            hint.Face.rectTransform.sizeDelta = new Vector2(cap - 1.6f, _height - 7.6f);
            hint.What.rectTransform.anchoredPosition = new Vector2(cap + 4f, 0f);
            x += cap + (what.Length > 0 ? 4f + Wide(hint.What) + 10f : 3f);
        }
    }

    private static float Wide(TextMeshProUGUI label) => label.GetPreferredValues(label.text).x;

    private Hint New()
    {
        RectTransform root = PdaScreen.Place(_root, 0f, 0f, 100f, _height);
        Image edge = PdaScreen.Box(root, 0f, 3.5f, 10f, _height - 6f, Palette.Edge), face = PdaScreen.Box(root, 0.8f, 4.3f, 10f, _height - 7.6f, Palette.Panel);
        return new Hint(root, edge, face, _screen.Text(root, 4.5f, 0f, 90f, _height, Size, Palette.Text, TextAlignmentOptions.Left),
            _screen.Text(root, 0f, 0f, 90f, _height, Size, Palette.Ash, TextAlignmentOptions.Left));
    }

    private static string Name(KeyCode key) => key switch
    {
        KeyCode.UpArrow => "Up", KeyCode.DownArrow => "Down", KeyCode.LeftArrow => "Left", KeyCode.RightArrow => "Right",
        KeyCode.Return => "Enter", KeyCode.LeftControl or KeyCode.RightControl => "Ctrl", KeyCode.LeftAlt or KeyCode.RightAlt => "Alt",
        KeyCode.LeftShift or KeyCode.RightShift => "Shift", _ => key.ToString(),
    };
}
