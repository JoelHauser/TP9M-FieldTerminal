using EFT;
using FieldTerminal.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FieldTerminal;

/// <summary>The stats page: the character on the left, the numbers of this raid on the right.</summary>
internal sealed class StatsView
{
    private const float Left = 146f, Pad = 10f, RowStep = 17f, Between = 14f, KillStep = 31f;
    private const int MostLast = 10;

    private sealed record Row(TextMeshProUGUI Name, TextMeshProUGUI Value);
    private sealed record Heading(TextMeshProUGUI Text, Image Line);

    private readonly PdaScreen _screen;
    private readonly RectTransform _content;
    private readonly CharacterView _character;
    private readonly PageScroll _scroll;
    private readonly float _wide;
    private readonly TextMeshProUGUI _who, _level, _value, _gained, _total, _best, _bestValue;
    private readonly List<Heading> _headings = [];
    private readonly List<Row> _rows = [], _last = [];
    private readonly string _rubles;
    private StatsPage? _shown;

    public bool CanScroll => _scroll.CanScroll;

    public StatsView(PdaScreen screen, RectTransform panel, float width, float height)
    {
        _screen = screen;
        _rubles = screen.Has('₽') ? " ₽" : " RUB";

        PdaScreen.Box(panel, 0f, 0f, Left, height, Palette.Panel);
        _character = new CharacterView(screen, panel, 3f, 2f, Left - 6f, height - 40f);
        _who = screen.Text(panel, 6f, height - 37f, Left - 12f, 18f, 14f, Palette.Text, TextAlignmentOptions.Center);
        _who.overflowMode = TextOverflowModes.Ellipsis;
        _level = screen.Text(panel, 6f, height - 20f, Left - 12f, 16f, 12f, Palette.Ash, TextAlignmentOptions.Center);
        PdaScreen.Box(panel, Left, 0f, 0.8f, height, Palette.Line);

        // Its own window, so that scrolling numbers do not run over the character's part.
        RectTransform window = PdaScreen.Place(panel, Left + 1f, 0f, width - Left - 1f, height);
        window.gameObject.AddComponent<RectMask2D>();
        _content = PdaScreen.Place(window, Pad, 0f, width - Left - 1f - 2f * Pad, 10f);
        _scroll = new PageScroll(window, _content, width - Left - 1f, height);
        _wide = width - Left - 1f - 2f * Pad;

        Label(0f, 7f, "Carried value", TextAlignmentOptions.Left, 12f, Palette.Ash);
        Label(0f, 7f, "Kills", TextAlignmentOptions.Right, 12f, Palette.Ash);
        _value = Label(0f, 21f, "", TextAlignmentOptions.Left, 24f, Palette.Bone, 28f);
        _total = Label(0f, 21f, "", TextAlignmentOptions.Right, 24f, Palette.Bone, 28f);
        _gained = Label(0f, 49f, "", TextAlignmentOptions.Left, 12.5f, Palette.Ash);
        Label(0f, 72f, "Most valuable find", TextAlignmentOptions.Left, 12f, Palette.Ash);
        _best = Label(0f, 87f, "", TextAlignmentOptions.Left, 14.5f, Palette.Text, 18f);
        _best.rectTransform.sizeDelta = new Vector2(_wide - 92f, 18f);
        _best.overflowMode = TextOverflowModes.Ellipsis;
        _bestValue = Label(0f, 87f, "", TextAlignmentOptions.Right, 13.5f, Palette.Brass, 18f);
    }

    private TextMeshProUGUI Label(float x, float y, string text, TextAlignmentOptions align, float size, Color color, float height = 16f) =>
        _screen.Text(_content, x, y, _wide, height, size, color, align, text);

    public bool Scroll(float notches) => _scroll.By(notches);

    /// <summary>Every frame while the page is shown. Returns true when something on it moved or changed.</summary>
    public bool Update(StatsPage page, Player player, float deltaTime)
    {
        bool changed = _character.Update(player) | _scroll.Update(deltaTime);
        if (ReferenceEquals(page, _shown)) return changed;
        _shown = page;
        ProfileInfo info = player.Profile.Info;
        changed |= Put(_who, TaskPage.Plain(info.Nickname)) | Put(_level, $"Level {info.Level}");
        changed |= Put(_value, RaidStats.Number(page.Value) + _rubles) | Put(_total, RaidStats.Number(page.Kills.Count));
        changed |= Put(_gained, $"{RaidStats.Change(page.Gained)} since the raid started");
        _gained.color = page.Gained >= 0.5 ? Palette.Green : page.Gained <= -0.5 ? Palette.Rust : Palette.Ash;
        changed |= Put(_best, page.BestName.Length > 0 ? page.BestName : "Nothing found yet");
        changed |= Put(_bestValue, page.BestValue > 0 ? RaidStats.Number(page.BestValue) + _rubles : "");

        float top = 112f, column = (_wide - Between) / 2f;
        int heading = 0, row = 0;
        foreach ((string title, List<(string Name, string Value)> rows) in RaidStats.Groups(page))
        {
            changed |= Head(heading++, title, top);
            top += 19f;
            for (int i = 0; i < rows.Count; i++)
            {
                if (row == _rows.Count) _rows.Add(new Row(Label(0f, 0f, "", TextAlignmentOptions.Left, 12.5f, Palette.Soft, RowStep), Label(0f, 0f, "", TextAlignmentOptions.Right, 12.5f, Palette.Text, RowStep)));
                Row cell = _rows[row++];
                var place = new Vector2(i % 2 * (column + Between), -(top + i / 2 * RowStep));
                foreach (TextMeshProUGUI part in new[] { cell.Name, cell.Value })
                {
                    part.enabled = true;
                    part.rectTransform.anchoredPosition = place;
                    part.rectTransform.sizeDelta = new Vector2(column, RowStep);
                }
                changed |= Put(cell.Name, rows[i].Name) | Put(cell.Value, rows[i].Value);
            }
            top += (rows.Count + 1) / 2 * RowStep + 9f;
        }
        for (; row < _rows.Count; row++) _rows[row].Name.enabled = _rows[row].Value.enabled = false;

        int last = Math.Min(MostLast, page.Kills.Count);
        if (last > 0)
        {
            changed |= Head(heading++, "Last kills", top);
            top += 20f;
        }
        for (int i = 0; i < last; i++)
        {
            if (i == _last.Count) _last.Add(new Row(Label(0f, 0f, "", TextAlignmentOptions.Left, 13f, Palette.Text), Label(0f, 0f, "", TextAlignmentOptions.Left, 11.5f, Palette.Ash, 14f)));
            Kill kill = page.Kills[page.Kills.Count - 1 - i];
            string kind = RaidStats.Name(kill.Kind, true);
            _last[i].Name.rectTransform.anchoredPosition = new Vector2(0f, -top);
            _last[i].Value.rectTransform.anchoredPosition = new Vector2(0f, -(top + 15f));
            changed |= Put(_last[i].Name, kill.Name.Length > 0 ? $"{kill.Name}, {kind}" : kind) | Put(_last[i].Value, RaidStats.Details(kill));
            top += KillStep;
        }
        for (int i = 0; i < _headings.Count; i++) _headings[i].Text.enabled = _headings[i].Line.enabled = i < heading;
        _scroll.SetHeight(top + 4f);
        return changed;
    }

    /// <summary>Another page is shown.</summary>
    public void Pause() => _character.Pause();

    public void Destroy() => _character.Destroy();

    private bool Head(int i, string title, float top)
    {
        if (i == _headings.Count) _headings.Add(new Heading(Label(0f, 0f, "", TextAlignmentOptions.Left, 12f, Palette.Brass), PdaScreen.Box(_content, 0f, 0f, 10f, 0.8f, Palette.Line)));
        Heading heading = _headings[i];
        bool changed = Put(heading.Text, title);
        heading.Text.rectTransform.anchoredPosition = new Vector2(0f, -top);
        float x = heading.Text.GetPreferredValues(title).x + 8f;
        heading.Line.rectTransform.anchoredPosition = new Vector2(x, -(top + 8f));
        heading.Line.rectTransform.sizeDelta = new Vector2(_wide - x, 0.8f);
        return changed;
    }

    private static bool Put(TextMeshProUGUI label, string text)
    {
        if (label.text == text) return false;
        label.text = text;
        return true;
    }
}
