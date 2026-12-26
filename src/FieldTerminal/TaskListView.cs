using FieldTerminal.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FieldTerminal;

/// <summary>The tasks page: rows with the trader's picture and the name, grouped by map. The picked one can be unfolded.</summary>
internal sealed class TaskListView
{
    private const float RowHeight = 34f, Gap = 3f, Header = 22f, Side = 6f;

    private sealed class Row
    {
        public required RectTransform Root;
        public required Image Back, Face;
        public required TextMeshProUGUI Initial, Title;
        public string Id = "";
        public float Lit; // 0 to 1, how much it looks picked
    }

    private sealed record Group(RectTransform Root, TextMeshProUGUI Name, Image Line);

    private readonly PdaScreen _screen;
    private readonly RectTransform _content, _scrollBar;
    private readonly TextMeshProUGUI _empty, _emptyHint;
    private readonly List<Row> _rows = [];
    private readonly List<Group> _groups = [];
    private readonly TaskCard _card;
    private readonly TaskCursor _cursor = new();
    private readonly float _width, _view;
    private IReadOnlyList<PdaTask> _tasks = [];
    private int[] _where = [];
    private string _location = "", _cardTask = "";
    private float _scroll, _open;
    private bool _stale;

    public int Count => _tasks.Count;
    /// <summary>How many tasks have something to do on this map.</summary>
    public int Here { get; private set; }
    public int Index => _cursor.Index;
    public bool IsOpen => _cursor.Opened != null && _cursor.Opened == _cursor.Selected;

    /// <summary>Something on the page is scrolling, unfolding or changing colour.</summary>
    public bool IsMoving { get; private set; }

    public TaskListView(PdaScreen screen, Transform panel, float width, float height)
    {
        _screen = screen;
        _width = width - 2f * Side;
        _cursor.View = _view = height;
        _content = PdaScreen.Place(panel, Side, 0f, _width, 10f);
        _card = new TaskCard(screen, _content, _width);
        _empty = screen.Text(panel, 0f, height / 2f - 26f, width, 22f, 15.5f, Palette.Text, TextAlignmentOptions.Center);
        _emptyHint = screen.Text(panel, 0f, height / 2f - 3f, width, 18f, 12.5f, Palette.Ash, TextAlignmentOptions.Center);
        _scrollBar = PdaScreen.Box(panel, width - 3.5f, 0f, 2.2f, 10f, Palette.Edge).rectTransform;
        _scrollBar.gameObject.SetActive(false);
    }

    public void SetTasks(IReadOnlyList<PdaTask> tasks, string location)
    {
        _tasks = tasks;
        _location = location;
        _where = tasks.Select(t => TaskListBuilder.Distance(t, location)).ToArray();
        Here = _where.Count(w => w == 0);
        _cursor.SetTasks(tasks.Select(t => t.Id).ToList());
        PdaScreen.Set(_empty, tasks.Count == 0 ? TaskPage.Empty : "");
        PdaScreen.Set(_emptyHint, tasks.Count == 0 ? TaskPage.EmptyHint : "");
        _stale = true;
    }

    public bool Move(int direction) => _cursor.Move(direction);

    public bool Toggle()
    {
        if (!_cursor.Toggle()) return false;
        Fill();
        _cursor.Reveal();
        return true;
    }

    public bool Scroll(float notches) => _cursor.ScrollBy(notches * RowHeight);

    /// <summary>Puts the texts in the rows and the card, and tells the cursor how tall everything will be.</summary>
    /// <remarks>Only while the page is shown: texts on a hidden page cannot be measured.</remarks>
    private void Fill()
    {
        _stale = false;
        while (_rows.Count < _tasks.Count) _rows.Add(NewRow());
        for (int i = 0; i < _rows.Count; i++)
        {
            Row row = _rows[i];
            row.Root.gameObject.SetActive(i < _tasks.Count);
            if (i >= _tasks.Count) continue;
            PdaTask task = _tasks[i];
            if (row.Id != task.Id)
            {
                row.Id = task.Id;
                row.Lit = task.Id == _cursor.Selected ? 1f : 0f;
                row.Face.sprite = null;
                row.Face.color = Palette.Ink;
                string trader = Traders.Name(task.TraderId);
                PdaScreen.Set(row.Initial, trader.Length > 0 ? trader[..1] : "?");
            }
            PdaScreen.Set(row.Title, TaskPage.Title(task));
        }

        if (_cursor.Opened is { } opened)
        {
            bool fresh = _cardTask != opened;
            if (fresh) _open = 0f;
            _cardTask = opened;
            _card.Show(true);
            PdaTask task = _tasks.First(t => t.Id == opened);
            _card.Fill(task, Where(task), fresh);
        }
        else if (_tasks.All(t => t.Id != _cardTask)) { _cardTask = ""; _open = 0f; }

        var heights = new float[_tasks.Count];
        for (int i = 0; i < heights.Length; i++)
            heights[i] = (StartsGroup(i) ? Header : 0f) + RowHeight + Gap + (_tasks[i].Id == _cursor.Opened ? _card.Height : 0f);
        _cursor.SetHeights(heights);
    }

    private bool StartsGroup(int i) => i == 0 || _where[i] != _where[i - 1];

    /// <summary>Every frame: unfolding, the picked row, pictures that arrived, and scrolling.</summary>
    public void Update(float deltaTime)
    {
        if (_stale) Fill();
        bool open = _cursor.Opened != null, moving = Mathf.Abs(_scroll - _cursor.Scroll) > 0.15f;
        float openBefore = _open;
        _open = Mathf.MoveTowards(_open, open ? 1f : 0f, deltaTime / 0.22f);
        if (!open && _open <= 0f) _cardTask = "";
        float unfolded = 1f - Mathf.Pow(1f - _open, 3f), top = 0f;
        _card.Show(_cardTask.Length > 0);

        int groups = 0;
        for (int i = 0; i < _tasks.Count; i++)
        {
            if (StartsGroup(i)) { PlaceGroup(groups++, i, top); top += Header; }
            Row row = _rows[i];
            row.Root.anchoredPosition = new Vector2(0f, -top);
            top += RowHeight;

            float lit = row.Id == _cursor.Selected ? 1f : 0f;
            moving |= row.Lit != lit;
            row.Lit = Mathf.MoveTowards(row.Lit, lit, deltaTime / 0.09f);
            row.Back.color = Color.Lerp(Palette.Raised, Palette.Bone, row.Lit);
            row.Title.color = row.Lit > 0.5f ? Palette.Ink : Palette.Text;
            if (row.Face.sprite == null && Traders.Picture(_tasks[i].TraderId) is { } picture)
            {
                row.Face.sprite = picture;
                row.Face.color = Color.white;
                row.Face.preserveAspect = true;
                PdaScreen.Set(row.Initial, "");
            }

            if (row.Id == _cardTask)
            {
                float height = _card.Height * unfolded;
                _card.Place(top, height);
                top += height;
            }
            top += Gap;
        }
        for (int i = groups; i < _groups.Count; i++) _groups[i].Root.gameObject.SetActive(false);
        _card.Update(deltaTime);
        IsMoving = moving || _open != openBefore;

        _scroll = Mathf.Lerp(_scroll, _cursor.Scroll, 1f - Mathf.Exp(-16f * deltaTime));
        _content.anchoredPosition = new Vector2(Side, _scroll);
        float most = _cursor.MostScroll, part = _view / (_view + most);
        _scrollBar.gameObject.SetActive(most > 0f);
        if (most <= 0f) return;
        _scrollBar.sizeDelta = new Vector2(2.2f, _view * part);
        _scrollBar.anchoredPosition = new Vector2(_scrollBar.anchoredPosition.x, -Mathf.Clamp01(_scroll / most) * _view * (1f - part));
    }

    private void PlaceGroup(int n, int first, float top)
    {
        if (n == _groups.Count)
        {
            RectTransform root = PdaScreen.Place(_content, 0f, 0f, _width, Header);
            _groups.Add(new Group(root, _screen.Text(root, 2f, 2f, _width, Header - 2f, 12f, Palette.Ash, TextAlignmentOptions.Left),
                PdaScreen.Box(root, 0f, Header / 2f + 1f, 10f, 0.8f, Palette.Line)));
        }
        Group group = _groups[n];
        group.Root.gameObject.SetActive(true);
        group.Root.anchoredPosition = new Vector2(0f, -top);
        int kind = _where[first];
        string name = (kind == 0 ? Traders.Place(_location) : kind == 1 ? "Any map" : "Other maps") + $", {_where.Count(w => w == kind)}";
        if (group.Name.text == name) return;
        group.Name.text = name;
        group.Name.color = kind == 0 ? Palette.Brass : Palette.Ash;
        float x = 2f + group.Name.GetPreferredValues(name).x + 8f;
        group.Line.rectTransform.anchoredPosition = new Vector2(x, group.Line.rectTransform.anchoredPosition.y);
        group.Line.rectTransform.sizeDelta = new Vector2(_width - x, 0.8f);
    }

    private static string Where(PdaTask task)
    {
        string trader = Traders.Name(task.TraderId), map = Traders.MapName(task.LocationId);
        return trader.Length > 0 && map.Length > 0 ? $"{trader}, {map}" : trader + map;
    }

    private Row NewRow()
    {
        RectTransform root = PdaScreen.Place(_content, 0f, 0f, _width, RowHeight);
        Image back = PdaScreen.Box(root, 0f, 0f, _width, RowHeight, Palette.Raised), face = PdaScreen.Box(root, 0f, 0f, RowHeight, RowHeight, Palette.Ink);
        TextMeshProUGUI title = _screen.Text(root, RowHeight + 10f, 0f, _width - RowHeight - 16f, RowHeight, 15.5f, Palette.Text, TextAlignmentOptions.Left);
        title.overflowMode = TextOverflowModes.Ellipsis;
        return new Row
        {
            Root = root, Back = back, Face = face, Title = title,
            Initial = _screen.Text(root, 0f, 0f, RowHeight, RowHeight, 16f, Palette.Ash, TextAlignmentOptions.Center),
        };
    }
}
