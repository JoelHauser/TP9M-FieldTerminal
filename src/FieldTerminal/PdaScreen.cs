using FieldTerminal.Core;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FieldTerminal;

/// <summary>
/// The PDA's screen: a small interface drawn by its own camera into a sharp picture.
/// Drawing it straight into the game world made the map soft and blocky.
/// </summary>
internal sealed class PdaScreen
{
    /// <summary>The glass: its size, and its middle seen from the middle of the PDA. Same as in assets/model/build_pda.py.</summary>
    public const float Width = 0.168f, Height = 0.1108f, Right = -0.0045f, Up = 0.0012f, Front = 0.0118f;
    private const int PixelsWide = 1480, PixelsHigh = 976, UiLayer = 5;
    private const float UiScale = 3.4f; // sets how large all texts are
    // The window for the pages, the bar beside it and the lines above and below, as tools/screen/make_chrome.py draws them.
    private const float Side = 5f, WindowTop = 45f, WindowBottom = 266f, WindowRight = 420f, BarLeft = 423f, BarRight = 430.3f;
    private const float TabTop = 3f, TabHeight = 21f, Slant = 8f, ContextTop = 27f, LineHeight = 15.5f, FootTop = 268.5f;
    private const float ViewWidth = WindowRight - Side, ViewHeight = WindowBottom - WindowTop;

    private readonly Shader _plain;
    private readonly Camera _camera;
    private readonly GameObject _root;
    private readonly RenderTexture _picture;
    private readonly HashSet<IntPtr> _outlined = [];
    private readonly ScreenRefresh _refresh = new();
    private bool _reported;

    private readonly TMP_FontAsset? _font;
    private readonly GameObject?[] _panels = new GameObject?[PdaPages.Count]; // the map has none
    private readonly Tab[] _tabs = new Tab[PdaPages.Count];
    private readonly Image _unread;
    private readonly TextMeshProUGUI _placeName, _raid, _clock, _raidName, _notice;
    private readonly ContextBar _context;
    private readonly FootBar _foot;
    private readonly SideBar _bar;
    private readonly MapPad _pad;
    private readonly RawImage? _rows;
    private readonly Transform _canvas;
    private readonly PowerView _power;
    private PdaPage _page;

    private static readonly (string Name, float Width)[] Tabs = [("Map", 50f), ("Tasks", 70f), ("Diary", 57f), ("Stats", 54f), ("Settings", 71f)];

    private sealed class Tab
    {
        public required Graphic?[] Back, Edges;
        public required Image Top;
        public required TextMeshProUGUI Text;
        public bool Over;
    }

    public PdaPage Page => _page;

    /// <summary>Everything that can be clicked. What was added later lies on top.</summary>
    public List<ScreenButton> Buttons { get; } = [];
    private ScreenButton? _hovered;

    public RectTransform Host { get; }

    public TaskListView Tasks { get; }
    public NoticeListView Notices { get; }
    public StatsView Stats { get; }
    public SettingsView Options { get; }

    private static Texture2D? _back, _lines, _scan, _arrow, _slantLeft, _slantRight, _slantLine, _icons;

    /// <summary>At the start of the game, so that taking the PDA out does not have to wait for it.</summary>
    public static void LoadPictures()
    {
        try
        {
            _back = DeviceModel.ReadTexture("chrome_back.png", true, false);
            _lines = DeviceModel.ReadTexture("chrome_line.png", true, false);
            _scan = DeviceModel.ReadTexture("glass.png", true, false);
            _arrow = DeviceModel.ReadTexture("pointer.png", true, false);
            _slantLeft = DeviceModel.ReadTexture("slant_left.png", true, false);
            _slantRight = DeviceModel.ReadTexture("slant_right.png", true, false);
            _slantLine = DeviceModel.ReadTexture("slant_line.png", true, false);
            _icons = DeviceModel.ReadTexture("icons.png", true, false);
            Glass.LoadPictures();
        }
        catch (Exception e) { Plugin.Logger.LogWarning($"The PDA's frame could not be loaded, the screen works without it: {e.Message}"); }
    }

    /// <param name="options">The lines of the settings page.</param>
    /// <param name="changed">Called when one of them was changed there.</param>
    public PdaScreen(Transform device, PdaActions actions, IReadOnlyList<PdaOption> options, Action changed)
    {
        Shader? shader = Shader.Find("Unlit/Texture") ?? Shader.Find("UI/Default");
        if (shader == null) throw new InvalidOperationException("No shader found for the PDA screen");
        _plain = shader;
        _picture = new RenderTexture(PixelsWide, PixelsHigh, 24, RenderTextureFormat.ARGB32)
        {
            name = "FieldTerminal screen", filterMode = FilterMode.Trilinear, useMipMap = true, autoGenerateMips = true, anisoLevel = 8,
        };
        _picture.Create();
        try { _picture.mipMapBias = -0.5f; }
        catch (Exception e) { Plugin.Logger.LogWarning($"The screen stays a little softer: {e.Message}"); }

        _root = new GameObject("FieldTerminal screen");
        _root.transform.position = new Vector3(0f, -5000f, 0f);
        Camera camera = _camera = _root.AddComponent<Camera>();
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.06f, 0.067f, 0.063f);
        camera.cullingMask = 1 << UiLayer;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 5f;
        camera.allowHDR = camera.allowMSAA = false;
        camera.targetTexture = _picture;
        camera.enabled = false; // it only draws when there is something new, see Draw

        var canvasObject = new GameObject("Canvas", Il2CppType.Of<RectTransform>()) { layer = UiLayer };
        canvasObject.transform.SetParent(_root.transform, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1f;
        canvas.scaleFactor = UiScale;
        var canvasRect = canvasObject.GetComponent<RectTransform>();
        float width = PixelsWide / UiScale, height = PixelsHigh / UiScale;
        _canvas = canvasRect;
        _font = FindFont();
        _colours = Plugin.Settings.Colours;
        Palette.Use(_colours, MeasureColours(camera, canvasRect));

        _notice = Text(canvasRect, Side, WindowTop + ViewHeight / 2f - 10f, ViewWidth, 20f, 14f, Palette.Ash, TextAlignmentOptions.Center);

        // The host has a fixed size, so Dynamic Maps can use it before the first layout pass.
        var hostObject = new GameObject("Map", Il2CppType.Of<RectTransform>()) { layer = UiLayer };
        hostObject.transform.SetParent(canvasObject.transform, false);
        Host = hostObject.GetComponent<RectTransform>();
        Host.sizeDelta = new Vector2(ViewWidth, ViewHeight);
        Host.anchoredPosition = new Vector2((Side + WindowRight - width) / 2f, (height - WindowTop - WindowBottom) / 2f);
        hostObject.AddComponent<RectMask2D>();

        // The other pages cover the map instead of replacing it, so Dynamic Maps keeps following the player.
        RectTransform Panel(PdaPage page)
        {
            RectTransform panel = Box(canvasRect, Side, WindowTop, ViewWidth, ViewHeight, Palette.Ink).rectTransform;
            _panels[(int)page] = panel.gameObject;
            panel.gameObject.AddComponent<RectMask2D>();
            return panel;
        }
        Tasks = new TaskListView(this, Panel(PdaPage.Tasks), ViewWidth, ViewHeight);
        Notices = new NoticeListView(this, Panel(PdaPage.Notices), ViewWidth, ViewHeight);
        Stats = new StatsView(this, Panel(PdaPage.Stats), ViewWidth, ViewHeight);
        Options = new SettingsView(this, Panel(PdaPage.Settings), Side, WindowTop, ViewWidth, options, () => _page == PdaPage.Settings, changed);

        Picture(canvasRect, _back, 0f, 0f, width, height, Palette.Case);
        _pad = new MapPad(this, canvasRect, WindowRight - MapPad.Size - 4f, WindowBottom - MapPad.Size - 4f, actions);
        Picture(canvasRect, _lines, 0f, 0f, width, height, Palette.Edge);
        _bar = new SideBar(this, canvasRect, BarLeft, WindowTop, BarRight - BarLeft, ViewHeight, part =>
        {
            switch (_page)
            {
                case PdaPage.Map: actions.ZoomTo(1f - part); break;
                case PdaPage.Tasks: Tasks.ScrollTo(part); break;
                case PdaPage.Notices: Notices.Scrolling.To(part); break;
                case PdaPage.Stats: Stats.Scrolling.To(part); break;
            }
        });

        _placeName = Text(canvasRect, Side + 3f, TabTop, 88f, TabHeight - 1f, 12.5f, Palette.Ash, TextAlignmentOptions.Left);
        _placeName.overflowMode = TextOverflowModes.Ellipsis;
        float x = 94f;
        for (int i = 0; i < Tabs.Length; i++)
        {
            (string name, float wide) = Tabs[i];
            var page = (PdaPage)i;
            Tab tab = _tabs[i] = new Tab
            {
                Back = [Picture(canvasRect, _slantLeft, x, TabTop, Slant, TabHeight, Palette.Raised), Box(canvasRect, x + Slant, TabTop, wide - 2f * Slant, TabHeight, Palette.Raised), Picture(canvasRect, _slantRight, x + wide - Slant, TabTop, Slant, TabHeight, Palette.Raised)],
                Edges = [Picture(canvasRect, _slantLine, x, TabTop, Slant, TabHeight, Palette.Edge), Picture(canvasRect, _slantLine, x + wide - Slant, TabTop, Slant, TabHeight, Palette.Edge)],
                Top = Box(canvasRect, x + Slant, TabTop, wide - Slant, 1.6f, Palette.Accent),
                Text = Text(canvasRect, x + 3f, TabTop + 0.5f, wide - 6f, TabHeight, 13f, Palette.Ash, TextAlignmentOptions.Center, name),
            };
            Buttons.Add(new ScreenButton(() => $"tab {name}", x + Slant / 2f, 0f, wide - Slant, TabTop + TabHeight, () => true, () => actions.Open(page)) { Hover = over => { tab.Over = over; ColourTabs(); } });
            if (page == PdaPage.Notices) _diaryEnd = x + wide - 13f;
            x += wide - Slant + 1.5f;
        }
        _unread = Box(canvasRect, _diaryEnd, TabTop + 4f, 4f, 4f, Palette.Rust);
        _unread.enabled = false;
        _clock = Text(canvasRect, BarRight - 62f, TabTop, 60f, TabHeight - 1f, 12.5f, Palette.Text, TextAlignmentOptions.Right);
        _context = new ContextBar(this, canvasRect, Side, ContextTop, BarRight - Side, LineHeight, actions);
        _foot = new FootBar(this, canvasRect, Side, FootTop, BarRight - Side, LineHeight);
        _raidName = Text(canvasRect, BarRight - 122f, FootTop, 74f, LineHeight, 11f, Palette.Ash, TextAlignmentOptions.Right, "Raid ends in");
        _raid = Text(canvasRect, BarRight - 48f, FootTop, 46f, LineHeight, 12.5f, Palette.Text, TextAlignmentOptions.Right);
        _pointer = Picture(canvasRect, _arrow, 0f, 0f, 13f, 13f, Color.white);
        _pointerPlace = _pointer?.rectTransform;
        if (_pointer != null) _pointer.enabled = false;
        _power = new PowerView(canvasRect, width, height);
        _rows = Picture(canvasRect, _scan, 0f, 0f, width, height, Color.black);
        camera.backgroundColor = Palette.Ink;
        // Lies over everything, so the map and the trader pictures keep their details. See Palette.Dim.
        _shade = Box(canvasRect, 0f, 0f, width, height, Color.black);
        SetLight(Plugin.Settings.Brightness.Value);
        Show(PdaPage.Map);

        _inFront = new Vector3(Right, Up, -Front);
        for (int i = 0; i < 2; i++)
        {
            var glass = new GameObject("Glass");
            glass.transform.SetParent(device, false);
            glass.transform.localPosition = _inFront;
            glass.AddComponent<MeshFilter>().sharedMesh = Glass.Pane(Width, Height);
            MeshRenderer renderer = glass.AddComponent<MeshRenderer>();
            _panes[i] = renderer;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            _glass[i] = glass.transform;
        }
        MakeGlass();
    }

    private readonly Image _shade;
    private float _light = -1f;

    /// <summary>1 is normal. Returns true when it changed.</summary>
    public bool SetLight(float light)
    {
        if (Mathf.Approximately(light, _light)) return false;
        _light = light;
        _shade.color = new Color(0f, 0f, 0f, 1f - Mathf.Clamp01(Palette.Light * light));
        return true;
    }

    private readonly MeshRenderer[] _panes = new MeshRenderer[2];
    private bool _mirrors;

    /// <summary>Without reflections the glass is a plain, unlit one, which is another material.</summary>
    private void MakeGlass()
    {
        _mirrors = Plugin.Settings.Reflections.Value > 0f;
        for (int i = 0; i < 2; i++)
        {
            Glass? before = _surface[i];
            _surface[i] = new Glass(_picture, _plain);
            _panes[i].sharedMaterial = _surface[i].Material;
            before?.Destroy();
        }
    }

    /// <summary>What the glass mirrors, with the light of this moment.</summary>
    public void UpdateGlass(Camera camera, float dt) { foreach (Glass surface in _surface) surface.Update(camera, dt); }

    private readonly Transform[] _glass = new Transform[2];
    private readonly Glass[] _surface = new Glass[2];
    private readonly Vector3 _inFront;
    private int _shownGlass;

    /// <summary>
    /// Upscaling and anti-aliasing build a picture partly from earlier ones. They follow the PDA, but cannot see
    /// that a text scrolls on it, so old lines stayed visible. There are two identical glasses, one of them far out
    /// of view. Changing them over makes the screen look new to the game, and it forgets the old picture.
    /// </summary>
    private void PlaceGlass(Vector3 right)
    {
        if (_refresh.IsFresh) _shownGlass = 1 - _shownGlass;
        _glass[_shownGlass].localPosition = _inFront;
        Transform hidden = _glass[1 - _shownGlass];
        hidden.position = _glass[_shownGlass].position + right * 3f;
    }

    /// <summary>Every frame, before the game draws: draws the page again when that is needed.</summary>
    /// <param name="changed">Something on it moves.</param>
    public void Draw(bool changed, Vector3 right, float dt)
    {
        bool live = _page == PdaPage.Map && !_notice.enabled || _page == PdaPage.Stats, due = _refresh.Step(changed, live, dt);
        if (_camera.enabled != due) _camera.enabled = due;
        Stats.Draw(due);
        PlaceGlass(right);
    }

    /// <summary>The page itself, for the drops on the glass.</summary>
    public Texture PageTexture => _picture;

    /// <summary>The middle of the glass on the PDA.</summary>
    public Vector3 Middle => _inFront;

    /// <summary>A place on the PDA, from its middle in metres, that lies on the glass.</summary>
    /// <param name="edge">Counts as much around it too.</param>
    public static bool Covers(float right, float up, float edge) => Mathf.Abs(right - Right) < Width / 2f + edge && Mathf.Abs(up - Up) < Height / 2f + edge;

    /// <summary>The PDA is put away: the screen is kept for the next time, and costs nothing until then.</summary>
    public void Rest()
    {
        _camera.enabled = false;
        Stats.Pause();
        Point(false, 0f, 0f);
        _outlined.Clear();
        _parts = 0;
        _refresh.Reset();
    }

    /// <summary>False after the game has removed it, at the end of a raid.</summary>
    public bool IsAlive => _root != null && _picture != null;

    /// <summary>The size of the page, which is also the area of the pointer.</summary>
    public const float PageWidth = PixelsWide / UiScale, PageHeight = PixelsHigh / UiScale;

    private readonly RawImage? _pointer;
    private readonly RectTransform? _pointerPlace;
    private readonly float _diaryEnd;

    /// <summary>Shows the pointer there, and lights up what is under it. Returns true when something changed.</summary>
    public bool Point(bool visible, float x, float y)
    {
        bool changed = false;
        if (_pointer != null && _pointer.enabled != visible) { _pointer.enabled = visible; changed = true; }
        var place = new Vector2(x - 0.8f, -(y - 0.8f)); // the tip of the arrow
        if (_pointerPlace != null && visible && _pointerPlace.anchoredPosition != place) { _pointerPlace.anchoredPosition = place; changed = true; }
        ScreenButton? under = visible ? ButtonAt(x, y) : null;
        if (under != _hovered)
        {
            _hovered?.Hover?.Invoke(false);
            _hovered = under;
            under?.Hover?.Invoke(true);
            changed = true;
        }
        Tasks.Pointed = visible && under == null && _page == PdaPage.Tasks && InWindow(x, y) ? Tasks.At(WindowY(y)) : -1;
        return changed;
    }

    public ScreenButton? ButtonAt(float x, float y)
    {
        for (int i = Buttons.Count - 1; i >= 0; i--)
            if (Buttons[i].Contains(x, y) && Buttons[i].Shown) return Buttons[i];
        return null;
    }

    public static bool InWindow(float x, float y) => x > Side && x < WindowRight && y > WindowTop && y < WindowBottom;

    /// <summary>The place on the page's own window: from its top left corner.</summary>
    public static float WindowY(float y) => y - WindowTop;

    /// <summary>The place on the page's own window: from its middle, up is positive.</summary>
    public static float FromMiddleX(float x) => x - (Side + WindowRight) / 2f;
    public static float FromMiddleY(float y) => (WindowTop + WindowBottom) / 2f - y;

    private void ColourTabs()
    {
        for (int i = 0; i < _tabs.Length; i++)
        {
            Tab tab = _tabs[i];
            bool shown = i == (int)_page;
            foreach (Graphic? back in tab.Back) if (back != null) back.color = shown ? Palette.Raised : tab.Over ? Palette.Panel : Palette.Case;
            foreach (Graphic? edge in tab.Edges) if (edge != null) edge.color = shown ? Palette.Edge : Palette.Line;
            tab.Top.enabled = shown;
            tab.Text.color = shown ? Palette.Bright : tab.Over ? Palette.Text : Palette.Ash;
        }
    }

    private PageColours _colours;

    /// <summary>Takes over what was changed in the settings, wherever that was. Returns true when the page looks different.</summary>
    public bool Follow(Settings settings)
    {
        bool changed = false;
        if (_mirrors != settings.Reflections.Value > 0f) { MakeGlass(); changed = true; }
        if (_rows != null && _rows.enabled != settings.Lines.Value) { _rows.enabled = settings.Lines.Value; changed = true; }
        Tasks.Filter(settings.TasksHere.Value, settings.TasksAny.Value, settings.TasksOther.Value);
        if (_colours == settings.Colours) return changed;
        _colours = settings.Colours;
        Color[] before = Palette.All;
        Palette.Use(_colours);
        _camera.backgroundColor = Palette.Ink; // behind the see-through parts of the map
        Recolour(_canvas, before, Palette.All);
        ColourTabs();
        return true;
    }

    /// <summary>Everything has one of the palette's colours, so each is changed for the new one. The map keeps its own.</summary>
    private void Recolour(Transform part, Color[] before, Color[] after)
    {
        if (part.Pointer == Host.Pointer) return;
        foreach (Graphic graphic in part.GetComponents<Graphic>())
        {
            Color now = graphic.color;
            int i = Array.FindIndex(before, c => Mathf.Abs(c.r - now.r) + Mathf.Abs(c.g - now.g) + Mathf.Abs(c.b - now.b) < 0.0005f);
            if (i >= 0) graphic.color = new Color(after[i].r, after[i].g, after[i].b, now.a);
        }
        for (int i = 0; i < part.childCount; i++) Recolour(part.GetChild(i), before, after);
    }

    public void Show(PdaPage page)
    {
        _page = page;
        for (int i = 0; i < PdaPages.Count; i++)
        {
            bool shown = i == (int)page;
            _panels[i]?.SetActive(shown);
        }
        ColourTabs();
    }

    /// <summary>A mark on the tab: something was finished and not looked at yet.</summary>
    public void MarkUnread(bool unread)
    {
        if (_unread.enabled == unread) return;
        _unread.enabled = unread;
        Touched = true;
    }

    /// <summary>Whether the screen's font can show this sign.</summary>
    internal bool Has(char sign)
    {
        try { return _font != null && _font.HasCharacter(sign, true, false); }
        catch (Exception) { return false; }
    }

    /// <summary>What the screen shows while it is switched on or off. Returns true while that moves.</summary>
    public bool SetPower(PowerSwitch power) => _power.Show(power.State, power.Progress);

    /// <summary>The lines around the window, and what lies on the map. Every frame.</summary>
    public void UpdateBars(in PageState now)
    {
        Set(_placeName, now.Place);
        Set(_tabs[(int)PdaPage.Tasks].Text, Tasks.Total == 0 ? "Tasks" : $"Tasks {Tasks.Total}");
        _context.Show(this, now);
        _foot.Show(this, now);
        _pad.Show(_page == PdaPage.Map && now.TwoHands && now.Zoom != null && Plugin.Settings.MapButtons.Value, now.Moved);
        switch (_page)
        {
            case PdaPage.Map when now.Zoom is { } zoom: _bar.Show(1f - zoom, 0.12f); break;
            case PdaPage.Tasks: _bar.Show(Tasks.Place, Tasks.Size); break;
            case PdaPage.Notices: _bar.Show(Notices.Scrolling.Place, Notices.Scrolling.Size); break;
            case PdaPage.Stats: _bar.Show(Stats.Scrolling.Place, Stats.Scrolling.Size); break;
            default: _bar.Show(0f, 1f); break;
        }
    }

    internal static void Set(TextMeshProUGUI label, string text)
    {
        if (label.text == text) return;
        label.text = text;
        Touched = true;
    }

    /// <summary>Something on the page looks different since this was last set back. See PlaceGlass.</summary>
    internal static bool Touched { get; set; }

    /// <summary>
    /// Interface colours can come out of the game much brighter than they were set: dark greys turned light green.
    /// This draws one known grey and looks at what arrives. Returns true when colours have to be converted first.
    /// </summary>
    private static bool? _bright;

    private bool MeasureColours(Camera camera, RectTransform canvas)
    {
        const float set = 0.2f;
        if (_bright is { } known) return known;
        try
        {
            Image probe = Box(canvas, 0f, 0f, 500f, 400f, new Color(set, set, set));
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = _picture;
            var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            pixel.ReadPixels(new Rect(PixelsWide / 2, PixelsHigh / 2, 1, 1), 0, 0);
            pixel.Apply();
            RenderTexture.active = before;
            float got = pixel.GetPixel(0, 0).g;
            UnityEngine.Object.DestroyImmediate(probe.gameObject);
            UnityEngine.Object.Destroy(pixel);
            bool bright = got is < 0.12f or > 0.33f; // too dark means nothing was drawn: go by what the raid video showed
            Plugin.Logger.LogInfo($"Screen colours: set {set:F2}, got {got:F2}, {(bright ? "correcting them" : "right as they are")}");
            _bright = bright;
            return bright;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"Screen colours could not be measured, correcting them: {e.Message}");
            return true;
        }
    }

    /// <summary>Shown where the map belongs while there is no map.</summary>
    public void SetNotice(string text)
    {
        Set(_notice, text);
        bool shown = text.Length > 0;
        if (_notice.enabled != shown) _notice.enabled = shown;
    }

    public void SetTimes(string raidLeft, bool late, string clock)
    {
        Set(_clock, clock);
        if (_raid.text == raidLeft) return;
        Set(_raid, raidLeft);
        _raid.color = late ? Palette.Rust : Palette.Text;
        _raidName.enabled = raidLeft.Length > 0;
        _raidName.rectTransform.anchoredPosition = new Vector2(BarRight - 82f - _raid.GetPreferredValues(raidLeft).x, _raidName.rectTransform.anchoredPosition.y);
    }

    /// <summary>The game's own font, which also has the letters of the game's other languages.</summary>
    private static TMP_FontAsset? FindFont()
    {
        if (_found != null) return _found; // looking through everything that is loaded takes long
        TMP_FontAsset[] fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
        string[] unwanted = ["bold", "italic", "light", "don't use"];
        TMP_FontAsset? font = fonts.Where(f => f.name.Contains("bender", StringComparison.OrdinalIgnoreCase)
                && !unwanted.Any(u => f.name.Contains(u, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(f => f.name.Length).FirstOrDefault() ?? TMP_Settings.defaultFontAsset;
        Plugin.Logger.LogInfo($"PDA font: {(font == null ? "none" : font.name)}, from: {string.Join(" | ", fonts.Select(f => f.name))}");
        return _found = font;
    }

    private static TMP_FontAsset? _found;

    /// <summary>Places something by its top left corner, measured from the parent's.</summary>
    internal static RectTransform Place(Transform parent, float x, float y, float width, float height)
    {
        var part = new GameObject("Part", Il2CppType.Of<RectTransform>()) { layer = UiLayer };
        part.transform.SetParent(parent, false);
        var rect = part.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, -y);
        return rect;
    }

    internal static Image Box(Transform parent, float x, float y, float width, float height, Color color)
    {
        var image = Place(parent, x, y, width, height).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    internal static RawImage? Picture(Transform parent, Texture2D? texture, float x, float y, float width, float height, Color color)
    {
        if (texture == null) return null;
        var image = Place(parent, x, y, width, height).gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>One of the small pictures. Null when they could not be loaded.</summary>
    internal static RawImage? Sign(Transform parent, Icon icon, float x, float y, float size, Color color)
    {
        RawImage? image = Picture(parent, _icons, x, y, size, size, color);
        if (image != null) SetIcon(image, icon);
        return image;
    }

    internal static void SetIcon(RawImage image, Icon icon) => image.uvRect = new Rect((int)icon % 4 / 4f, 0.75f - (int)icon / 4 / 4f, 0.25f, 0.25f);

    internal TextMeshProUGUI Text(Transform parent, float x, float y, float width, float height, float size, Color color, TextAlignmentOptions align, string text = "")
    {
        var label = Place(parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) label.font = _font;
        label.fontSize = size;
        label.color = color;
        label.alignment = align;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.text = text;
        return label;
    }

    /// <summary>The screen camera only sees the UI layer; markers that Dynamic Maps adds later must be on it too.</summary>
    public void ShowNewParts()
    {
        // Going through a whole map takes time, so only when something was added, and now and then for what was swapped.
        int parts = Host.hierarchyCount;
        if (parts == _parts && Time.time < _nextParts) return;
        (_parts, _nextParts) = (parts, Time.time + 3f);
        foreach (Transform part in Host.GetComponentsInChildren<Transform>(true))
        {
            GameObject thing = part.gameObject;
            if (thing.layer != UiLayer) thing.layer = UiLayer;
        }
        // Most labels are white on a nearly white map: a thick dark edge keeps them readable at arm's length.
        // Labels that are not active yet have no material and would throw, so they wait for a later pass.
        foreach (TMP_Text text in Host.GetComponentsInChildren<TMP_Text>(false))
        {
            if (_outlined.Contains(text.Pointer) || text.fontSharedMaterial == null) continue;
            _outlined.Add(text.Pointer);
            try
            {
                text.outlineColor = new Color32(0, 0, 0, 255);
                text.outlineWidth = 0.28f;
            }
            catch (Exception e)
            {
                if (_reported) continue;
                _reported = true;
                Plugin.Logger.LogWarning($"A map label kept its thin outline: {e.Message}");
            }
        }
    }

    private int _parts;
    private float _nextParts;

    public void Destroy()
    {
        if (_camera != null) _camera.targetTexture = null;
        if (_picture != null) { _picture.Release(); UnityEngine.Object.Destroy(_picture); }
        foreach (Glass? surface in _surface) surface?.Destroy();
        Stats.Destroy();
        if (_root != null) UnityEngine.Object.Destroy(_root);
    }
}
