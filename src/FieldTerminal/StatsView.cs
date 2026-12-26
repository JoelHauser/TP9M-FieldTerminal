using FieldTerminal.Core;
using TMPro;
using UnityEngine;

namespace FieldTerminal;

/// <summary>The stats page: worth of what is carried on the left, kills on the right.</summary>
internal sealed class StatsView
{
    private const float Pad = 10f, Middle = 222f, KillTop = 48f, KillStep = 17f, LastStep = 31f;
    private const int MostLast = 4;

    private readonly PdaScreen _screen;
    private readonly RectTransform _panel;
    private readonly float _width, _height;
    private readonly TextMeshProUGUI _value, _gained, _best, _bestValue, _total, _lastTitle;
    private readonly TextMeshProUGUI[] _facts;
    private readonly (TextMeshProUGUI Name, TextMeshProUGUI Count)[] _kinds = new (TextMeshProUGUI, TextMeshProUGUI)[Enum.GetValues<KillKind>().Length];
    private readonly (TextMeshProUGUI Who, TextMeshProUGUI How)[] _last = new (TextMeshProUGUI, TextMeshProUGUI)[MostLast];
    private readonly string _rubles;
    private StatsPage? _shown;

    public StatsView(PdaScreen screen, RectTransform panel, float width, float height)
    {
        _screen = screen;
        _panel = panel;
        _width = width;
        _height = height;
        _rubles = screen.Has('₽') ? " ₽" : " RUB";
        float left = Middle - 2f * Pad;

        Label(Pad, 7f, left, "Carried value");
        _value = screen.Text(panel, Pad, 21f, left, 30f, 25f, Palette.Bone, TextAlignmentOptions.Left);
        _gained = screen.Text(panel, Pad, 51f, left, 17f, 12.5f, Palette.Ash, TextAlignmentOptions.Left);
        PdaScreen.Box(panel, Pad, 74f, left, 0.8f, Palette.Line);
        Label(Pad, 80f, left, "Most valuable item");
        _best = screen.Text(panel, Pad, 95f, left, 20f, 15f, Palette.Text, TextAlignmentOptions.Left);
        _best.overflowMode = TextOverflowModes.Ellipsis;
        _bestValue = screen.Text(panel, Pad, 114f, left, 17f, 13f, Palette.Brass, TextAlignmentOptions.Left);
        PdaScreen.Box(panel, Pad, 137f, left, 0.8f, Palette.Line);
        string[] names = ["Headshots", "Accuracy", "Damage dealt", "Longest kill", "Distance covered"];
        _facts = new TextMeshProUGUI[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            float y = 142f + i * 18.5f;
            screen.Text(panel, Pad, y, left, 18f, 13f, Palette.Soft, TextAlignmentOptions.Left, names[i]);
            _facts[i] = screen.Text(panel, Pad, y, left, 18f, 13f, Palette.Text, TextAlignmentOptions.Right);
        }

        PdaScreen.Box(panel, Middle, 0f, 0.8f, height, Palette.Line);
        float x = Middle + Pad, right = width - x - Pad;
        Label(x, 7f, right, "Kills");
        _total = screen.Text(panel, x, 5f, right, 34f, 25f, Palette.Bone, TextAlignmentOptions.Right);
        for (int i = 0; i < _kinds.Length; i++)
            _kinds[i] = (screen.Text(panel, x, 0f, right, KillStep, 13f, Palette.Text, TextAlignmentOptions.Left),
                screen.Text(panel, x, 0f, right, KillStep, 13f, Palette.Text, TextAlignmentOptions.Right));
        _lastTitle = screen.Text(panel, x, 0f, right, 16f, 12f, Palette.Ash, TextAlignmentOptions.Left, "Last kills");
        for (int i = 0; i < MostLast; i++)
        {
            _last[i] = (screen.Text(panel, x, 0f, right, 16f, 13f, Palette.Text, TextAlignmentOptions.Left),
                screen.Text(panel, x, 0f, right, 14f, 11.5f, Palette.Ash, TextAlignmentOptions.Left));
            _last[i].Who.overflowMode = _last[i].How.overflowMode = TextOverflowModes.Ellipsis;
        }
    }

    private void Label(float x, float y, float width, string text) => _screen.Text(_panel, x, y, width, 16f, 12f, Palette.Ash, TextAlignmentOptions.Left, text);

    /// <summary>Returns true when something on the page changed.</summary>
    public bool Update(StatsPage page)
    {
        if (ReferenceEquals(page, _shown)) return false;
        _shown = page;
        bool changed = Put(_value, RaidStats.Number(page.Value) + _rubles);
        changed |= Put(_gained, $"{RaidStats.Change(page.Gained)} since the raid started");
        _gained.color = page.Gained >= 0.5 ? Palette.Green : page.Gained <= -0.5 ? Palette.Rust : Palette.Ash;
        changed |= Put(_best, page.BestName.Length > 0 ? page.BestName : "Nothing of value");
        changed |= Put(_bestValue, page.BestValue > 0 ? RaidStats.Number(page.BestValue) + _rubles : "");
        float longest = page.Kills.Count == 0 ? 0f : page.Kills.Max(k => k.Metres);
        string[] facts = [page.Headshots.ToString(), RaidStats.Accuracy(page.Shots, page.Hits), RaidStats.Number(page.Damage),
            longest > 0f ? RaidStats.Distance(longest) : "-", RaidStats.Distance(page.Walked)];
        for (int i = 0; i < facts.Length; i++) changed |= Put(_facts[i], facts[i]);

        changed |= Put(_total, page.Kills.Count.ToString());
        List<(KillKind Kind, int Count)> rows = RaidStats.Rows(page.Kills);
        for (int i = 0; i < _kinds.Length; i++)
        {
            var (name, count) = _kinds[i];
            name.enabled = count.enabled = i < rows.Count;
            if (i >= rows.Count) continue;
            name.color = count.color = rows[i].Count > 0 ? Palette.Text : Palette.Ash;
            At(name, KillTop + i * KillStep);
            At(count, KillTop + i * KillStep);
            changed |= Put(name, RaidStats.Name(rows[i].Kind, false)) | Put(count, rows[i].Count.ToString());
        }

        float top = KillTop + rows.Count * KillStep + 8f;
        int fit = Math.Min(Math.Min(MostLast, page.Kills.Count), Math.Max(0, (int)((_height - top - 18f) / LastStep)));
        _lastTitle.enabled = fit > 0;
        At(_lastTitle, top);
        for (int i = 0; i < MostLast; i++)
        {
            var (who, how) = _last[i];
            who.enabled = how.enabled = i < fit;
            if (i >= fit) continue;
            Kill kill = page.Kills[page.Kills.Count - 1 - i];
            At(who, top + 17f + i * LastStep);
            At(how, top + 32f + i * LastStep);
            string kind = RaidStats.Name(kill.Kind, true);
            changed |= Put(who, kill.Name.Length > 0 ? $"{kill.Name}, {kind}" : kind) | Put(how, RaidStats.Details(kill));
        }
        return changed;
    }

    private static bool Put(TextMeshProUGUI label, string text)
    {
        if (label.text == text) return false;
        label.text = text;
        return true;
    }

    private static void At(TextMeshProUGUI label, float top) =>
        label.rectTransform.anchoredPosition = new Vector2(label.rectTransform.anchoredPosition.x, -top);
}
