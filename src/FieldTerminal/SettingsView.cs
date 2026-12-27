using FieldTerminal.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FieldTerminal;

/// <summary>The settings page: one line for each setting, with arrows, a bar or a switch.</summary>
internal sealed class SettingsView
{
    private const float Side = 6f, Top = 6f, RowHeight = 31f, Gap = 3f, Arrow = 20f, BarWidth = 104f, ChoiceWidth = 92f, SwitchWidth = 26f;
    private const int Most = 6; // lines that fit on the page

    private sealed class Row
    {
        public required RectTransform Root;
        public required Image Back, Mark, Track, Fill, Grip, Frame, Knob, Button;
        public required RawImage? Less, More;
        public required TextMeshProUGUI Name, Value;
        public int Index = -1;
        public int Over; // 1: less, 2: more, 3: the rest
        public PdaOption? Option;
    }

    private readonly IReadOnlyList<PdaOption> _options;
    private readonly OptionCursor _cursor;
    private readonly List<Row> _rows = [];
    private readonly float _width;
    private readonly Action _changed;
    private string _state = "";

    public OptionCursor Cursor => _cursor;

    /// <param name="shown">Whether this page is open.</param>
    /// <param name="changed">Called after a setting was changed.</param>
    public SettingsView(PdaScreen screen, Transform panel, float left, float top, float width, IReadOnlyList<PdaOption> options, Func<bool> shown, Action changed)
    {
        (_options, _changed, _width) = (options, changed, width - 2f * Side);
        _cursor = new OptionCursor(options);
        float right = _width - 10f;
        for (int i = 0; i < Most; i++)
        {
            float y = Top + i * (RowHeight + Gap), middle = RowHeight / 2f;
            RectTransform root = PdaScreen.Place(panel, Side, y, _width, RowHeight);
            Row row = null!;
            row = new Row
            {
                Root = root, Back = PdaScreen.Box(root, 0f, 0f, _width, RowHeight, Palette.Raised), Mark = PdaScreen.Box(root, 0f, 0f, 2.5f, RowHeight, Palette.Accent),
                Name = screen.Text(root, 12f, 0f, 200f, RowHeight, 14f, Palette.Text, TextAlignmentOptions.Left),
                Button = PdaScreen.Box(root, right - ChoiceWidth, 5f, ChoiceWidth, RowHeight - 10f, Palette.Line),
                Track = PdaScreen.Box(root, right - Arrow - BarWidth, middle - 1.5f, BarWidth, 3f, Palette.Edge),
                Fill = PdaScreen.Box(root, right - Arrow - BarWidth, middle - 1.5f, 0f, 3f, Palette.Accent), Grip = PdaScreen.Box(root, 0f, middle - 6f, 4f, 12f, Palette.Text),
                Frame = PdaScreen.Box(root, right - SwitchWidth, middle - 6.5f, SwitchWidth, 13f, Palette.Line), Knob = PdaScreen.Box(root, 0f, middle - 4.5f, 10f, 9f, Palette.Text),
                Less = PdaScreen.Sign(root, Icon.Previous, 0f, middle - 6f, 12f, Palette.Ash), More = PdaScreen.Sign(root, Icon.Next, right - 14f, middle - 6f, 12f, Palette.Ash),
                Value = screen.Text(root, 0f, 0f, ChoiceWidth, RowHeight, 13f, Palette.Text, TextAlignmentOptions.Center),
            };
            _rows.Add(row);
            bool Has() => shown() && row.Option != null;
            bool Steps() => Has() && row.Option!.IsOn() == null && !IsButton(row.Option);
            void Part(float x, float wide, int over, Func<bool> here, Action press, Action<float, float, float>? hold = null) =>
                screen.Buttons.Add(new ScreenButton(() => $"setting {row.Option?.Name}{(over == 1 ? ", back" : over == 2 ? ", forward" : hold != null ? ", slider" : "")}", left + Side + x, top + y, wide, RowHeight + (over == 3 ? Gap : 0f), here, press) { Hold = hold, Hover = on => { row.Over = on ? over : 0; _state = ""; } });
            // The whole line picks it. A switch or a button also does its work, wherever it is clicked.
            Part(0f, _width, 3, Has, () => { _cursor.Pick(row.Index); if (!Steps()) Step(1, true); });
            Part(right - Arrow, Arrow + 10f, 2, Steps, () => { _cursor.Pick(row.Index); Step(1, false); });
            Part(right - 2f * Arrow - ChoiceWidth, Arrow, 1, () => Steps() && row.Option!.Part() == null, () => { _cursor.Pick(row.Index); Step(-1, false); });
            Part(right - 2f * Arrow - BarWidth, Arrow, 1, () => Steps() && row.Option!.Part() != null, () => { _cursor.Pick(row.Index); Step(-1, false); });
            Part(right - Arrow - BarWidth, BarWidth, 3, () => Steps() && row.Option!.Part() != null, () => _cursor.Pick(row.Index), (x, _, _) => { if (row.Option!.To(x)) _changed(); });
        }
        Fill();
    }

    private static bool IsButton(PdaOption option) => option.Section == "Reset";

    /// <summary>Changes the picked setting by one step.</summary>
    /// <param name="around">After the last value comes the first.</param>
    public bool Step(int direction, bool around)
    {
        if (!_cursor.Selected.Step(direction, around)) return false;
        _changed();
        return true;
    }

    /// <summary>Every frame while the page is shown. Returns true when something changed.</summary>
    public bool Update()
    {
        IReadOnlyList<int> shown = _cursor.Shown;
        string state = $"{_cursor.Index}" + string.Concat(shown.Select(i => $"|{_options[i].Value()}"));
        if (state == _state) return false;
        Fill();
        _state = state;
        return true;
    }

    private void Fill()
    {
        IReadOnlyList<int> shown = _cursor.Shown;
        float right = _width - 10f;
        for (int i = 0; i < _rows.Count; i++)
        {
            Row row = _rows[i];
            row.Option = i < shown.Count ? _options[shown[i]] : null;
            row.Root.gameObject.SetActive(row.Option != null);
            if (row.Option is not { } option) continue;
            row.Index = shown[i];
            bool picked = row.Index == _cursor.Index, button = IsButton(option), steps = !button && option.IsOn() == null;
            float? part = option.Part();
            row.Back.color = picked ? Palette.Picked : Palette.Raised;
            row.Mark.enabled = picked;
            row.Name.color = picked || row.Over > 0 ? Palette.Text : Palette.Soft;
            PdaScreen.Set(row.Name, option.Name);
            PdaScreen.Set(row.Value, option.Value());
            row.Button.enabled = button;
            row.Button.color = row.Over > 0 ? Palette.Edge : Palette.Line;
            row.Value.color = button || picked ? Palette.Text : Palette.Soft;

            row.Track.enabled = row.Fill.enabled = row.Grip.enabled = part != null;
            if (part is { } at)
            {
                row.Fill.rectTransform.sizeDelta = new Vector2(BarWidth * at, 3f);
                row.Grip.rectTransform.anchoredPosition = new Vector2(right - Arrow - BarWidth + BarWidth * at - 2f, row.Grip.rectTransform.anchoredPosition.y);
            }
            row.Frame.enabled = row.Knob.enabled = option.IsOn() != null;
            if (option.IsOn() is { } on)
            {
                row.Frame.color = on ? Palette.Accent : Palette.Line;
                row.Knob.color = on ? Palette.Ink : Palette.Ash;
                row.Knob.rectTransform.anchoredPosition = new Vector2(right - SwitchWidth + (on ? SwitchWidth - 12f : 2f), row.Knob.rectTransform.anchoredPosition.y);
            }
            float wide = part != null ? BarWidth : ChoiceWidth, less = right - Arrow - wide - 18f;
            if (row.Less != null) { row.Less.enabled = steps; row.Less.color = row.Over == 1 ? Palette.Accent : Palette.Ash; row.Less.rectTransform.anchoredPosition = new Vector2(less, row.Less.rectTransform.anchoredPosition.y); }
            if (row.More != null) { row.More.enabled = steps; row.More.color = row.Over == 2 ? Palette.Accent : Palette.Ash; }
            // Beside the bar, between the arrows, on the button, or left of the switch.
            row.Value.rectTransform.anchoredPosition = new Vector2(part != null ? less - 46f : button ? right - ChoiceWidth : steps ? right - Arrow - ChoiceWidth : right - SwitchWidth - 40f, 0f);
            row.Value.rectTransform.sizeDelta = new Vector2(part != null || !steps && !button ? 40f : ChoiceWidth, RowHeight);
        }
    }
}
