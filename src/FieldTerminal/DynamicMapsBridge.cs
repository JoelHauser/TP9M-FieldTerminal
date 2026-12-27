using System.Collections;
using System.Reflection;
using BepInEx.Bootstrap;
using FieldTerminal.Core;
using TMPro;
using UnityEngine;

namespace FieldTerminal;

/// <summary>
/// The only class that uses Dynamic Maps. It does so by name and is not built against any version of it. The map
/// itself comes from its public functions for other mods. When an update takes something away, only that part of the
/// PDA stops, and the log says which.
/// </summary>
internal static partial class DynamicMapsBridge
{
    private static object? _screen;
    private static bool _cannotTell;

    /// <summary>This version of Dynamic Maps cannot give the PDA its map. Everything else keeps working.</summary>
    public static bool Failed { get; private set; }

    /// <summary>Shows the live map inside host, zoomed in and following the player. Returns false while Dynamic Maps is not ready or refuses.</summary>
    public static bool TryShow(RectTransform host)
    {
        if (Failed) return false;
        try
        {
            if (_screen is UnityEngine.Object gone && gone == null) _screen = null; // removed by the game since
            _screen ??= FindScreen();
            _host = host;
            _center = null;
            return _screen != null && Register("Mini");
        }
        catch (Exception e)
        {
            Failed = true;
            Report("the map on the PDA", e);
            return false;
        }
    }

    // "Mini" is always centred on the player. "Main" stays where it is put, so it takes over while the player looks elsewhere.
    private static bool Register(string kind) => LooseCall.Invoke(_screen!, "TryRegisterExternalMap", Plugin.Id, _host, kind) is true;

    /// <summary>Null as long as the game has not made the map screen yet.</summary>
    private static object? FindScreen()
    {
        Assembly mod = Chainloader.PluginInfos[Plugin.DynamicMapsId].Instance.GetType().Assembly;
        Type type = mod.GetTypes().FirstOrDefault(t => t.Name == "ModdedMapScreen")
            ?? mod.GetTypes().FirstOrDefault(t => t.GetMethod("TryRegisterExternalMap") is { IsStatic: false }) ?? throw new TypeLoadException("no map screen for other mods");
        MethodInfo find = typeof(Resources).GetMethods().First(m => m.Name == "FindObjectsOfTypeAll" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
        object? screen = find.MakeGenericMethod(type).Invoke(null, null) is IEnumerable found ? found.Cast<object?>().FirstOrDefault(s => s is UnityEngine.Object there && there != null) : null;
        return screen == null || LooseCall.Has(screen, "TryRegisterExternalMap") ? screen : Compat.BorrowedMap.Of((Component)screen); // 4.1: no release has that function yet
    }

    public static bool IsVisible
    {
        get
        {
            if (_screen == null || Failed) return false;
            if (_cannotTell) return true; // it accepted the PDA, so take it as shown
            try { return LooseCall.Invoke(_screen, "IsExternalMapVisible", Plugin.Id) is true; }
            catch (Exception e)
            {
                _cannotTell = true;
                Report("checking whether the map is shown", e);
                return true;
            }
        }
    }

    public static void Hide()
    {
        _center = null;
        if (_screen == null) return;
        try { LooseCall.Invoke(_screen, "UnregisterExternalMap", Plugin.Id); }
        catch (Exception e) { Report("giving the map back", e); }
        Paint(null); // at once: the mini map shows the same one
        Thin();
    }

    /// <summary>The place for the map has another size now. Dynamic Maps only looks at that when a map is new to it, and keeps zoom and place meanwhile.</summary>
    public static bool Refit()
    {
        if (_screen == null || _host == null) return false;
        try
        {
            LooseCall.Invoke(_screen, "UnregisterExternalMap", Plugin.Id);
            return Register(_center == null ? "Mini" : "Main");
        }
        catch (Exception e)
        {
            Report("fitting the map to another page", e);
            return false;
        }
    }

    private static readonly MapPaint _paint = new();
    private static bool _paintFailed;

    /// <summary>The map has the colours of the page, or gets them in a moment. MapPaint also gives the names their edges then.</summary>
    public static bool IsPainted => _paint.IsOn || !_paintFailed && Plugin.Settings.MapColours.Value;

    // The names with a thicker edge, and how thick it was. The player's own map shows the same ones.
    private static readonly Dictionary<IntPtr, (TMP_Text Text, float Width)> _thick = [];
    private static bool _thinReported;

    /// <summary>Most labels are white on a nearly white map: a thick dark edge keeps them readable at arm's length.</summary>
    public static void Thicken(TMP_Text text)
    {
        // Labels that are not active yet have no material and would throw, so they wait for a later pass.
        if (_thick.ContainsKey(text.Pointer) || text.fontSharedMaterial == null) return;
        try
        {
            _thick[text.Pointer] = (text, text.outlineWidth);
            text.outlineColor = new Color32(0, 0, 0, 255);
            text.outlineWidth = 0.28f;
        }
        catch (Exception e)
        {
            if (_thinReported) return;
            _thinReported = true;
            Plugin.Logger.LogWarning($"A map label kept its thin outline: {e.Message}");
        }
    }

    private static void Thin()
    {
        foreach ((TMP_Text text, float width) in _thick.Values)
            try { if (text != null && text.fontSharedMaterial != null) text.outlineWidth = width; }
            catch (Exception) { /* That one stays thick. */ }
        _thick.Clear();
    }

    /// <summary>Every frame, also while the PDA is away: draws the map in the colours of the page, and in its own again when it is shown elsewhere. Returns true when it looks different now.</summary>
    /// <param name="page">Null: its own colours.</param>
    public static bool Paint(PageColours? page)
    {
        if (_screen == null || _paintFailed || page == null && !_paint.IsOn) return false;
        if (page != null && _thick.Count > 0) Thin(); // before it looks what their own edges are
        try { return _paint.Update(_screen, page != null && IsVisible ? page : null); }
        catch (Exception e)
        {
            _paintFailed = true;
            _paint.Undo();
            Report("the map in the theme's colours", e);
            return true;
        }
    }

    private static void Report(string what, Exception e)
    {
        string version = "?";
        try { version = Chainloader.PluginInfos[Plugin.DynamicMapsId].Instance.GetType().Assembly.GetName().Version?.ToString() ?? version; }
        catch (Exception) { /* Only for the text. */ }
        Exception cause = e is TargetInvocationException { InnerException: { } inner } ? inner : e;
        Plugin.Logger.LogWarning($"Dynamic Maps {version} does not work with this PDA version for: {what}. The rest of the PDA is not affected. ({cause.GetType().Name}: {cause.Message})");
    }

    // Dynamic Maps gives every screen of another mod its own view, but offers no function to zoom or move it. Changing
    // that view leaves the player's own map and its settings alone.
    private static float _wanted, _zoom;
    private static bool _zoomFailed, _moveFailed, _renamed;
    private static object? _shownMap, _viewport;
    private static RectTransform? _host;
    private static Vector2? _center; // where the player has moved the map to; null: it follows the player
    private static Vector2 _focus; // stays where it is on the screen while zooming

    /// <summary>The map has been moved away from the player.</summary>
    public static bool IsMoved => _center != null;

    /// <summary>Zooms in (positive) or out by notches of the mouse wheel. Returns false at the end of the range.</summary>
    /// <param name="right">What to zoom at, from the middle of the map. Only when it has been moved: otherwise the player stays in the middle.</param>
    public static bool Zoom(float notches, float right = 0f, float up = 0f) => Zoom((now, _) => now * Mathf.Pow(1.22f, notches), right, up);

    /// <summary>0 is all the way out, 1 all the way in.</summary>
    public static bool ZoomTo(float level) => Zoom((_, view) => view.Least * Mathf.Pow(view.Most / view.Least, level), 0f, 0f);

    private static bool Zoom(Func<float, ZoomView, float> to, float right, float up)
    {
        if (View() is not { } view) return false;
        float before = _wanted > 0f ? _wanted : view.Now;
        if (_wanted <= 0f) _zoom = before;
        _wanted = Mathf.Clamp(to(before, view), view.Least, view.Most);
        if (_center is { } center)
        {
            try { _focus = center + Turned(view.Port, right / view.Now, up / view.Now); }
            catch (Exception e) { FailMove(e); }
        }
        return !Mathf.Approximately(before, _wanted);
    }

    /// <summary>Moves the map under the pointer, in units of the page. From then on it stays where it is.</summary>
    public static bool Pan(float right, float up)
    {
        if (_moveFailed || View() is not { } view) return false;
        try
        {
            bool started = _center == null;
            if (_center == null)
            {
                object state = LooseCall.Get(view.Port, "State")!;
                var from = (Vector2)LooseCall.Get(state, "Center")!;
                int level = (int)LooseCall.Get(state, "Level")!;
                if (!Register("Main")) return false;
                _center = _focus = from;
                if (_wanted <= 0f) _wanted = _zoom = view.Now;
                if (Viewport() is not { } port) { Follow(); return false; }
                LooseCall.Invoke(port, "SetZoom", _zoom);
                Write(port, from, level);
                view = view with { Port = port, Now = _zoom };
            }
            Vector2 before = _center.Value, after = (Vector2)LooseCall.Invoke(view.Port, "ClampCenter", before - Turned(view.Port, right / view.Now, up / view.Now))!;
            _center = after;
            _focus += after - before; // a zoom that still glides goes on at the same place on the screen
            Write(view.Port, after, null);
            if (started) Apply(view.Port);
            return true;
        }
        catch (Exception e)
        {
            FailMove(e);
            return false;
        }
    }

    /// <summary>Back to the player. Returns false when it is there already.</summary>
    public static bool Follow()
    {
        if (_center == null || _screen == null) return false;
        _center = null;
        try
        {
            Register("Mini");
            if (_wanted <= 0f || Viewport() is not { } port) return true;
            LooseCall.Invoke(port, "SetZoom", _zoom);
            Apply(port);
        }
        catch (Exception e) { FailZoom(e); }
        return true;
    }

    /// <summary>Glides to the wanted zoom, and keeps it and the place when the PDA is taken out again.</summary>
    public static void Update(float deltaTime)
    {
        if (_wanted <= 0f || View() is not { } view) return;
        _wanted = Mathf.Clamp(_wanted, view.Least, view.Most); // another map has another range
        float before = _zoom;
        _zoom = Mathf.Lerp(_zoom, _wanted, 1f - Mathf.Exp(-14f * deltaTime));
        try { if (!Mathf.Approximately(view.Now, _zoom)) LooseCall.Invoke(view.Port, "SetZoom", _zoom); }
        catch (Exception e) { FailZoom(e); }
        if (_center is not { } center) return;
        try
        {
            if (before > 0f && before != _zoom) _center = center = (Vector2)LooseCall.Invoke(view.Port, "ClampCenter", _focus + (center - _focus) * (before / _zoom))!;
            Write(view.Port, center, null); // also after the player has looked at the game's own map
        }
        catch (Exception e) { FailMove(e); }
    }

    public static bool IsZooming => !_zoomFailed && _wanted > 0f && Mathf.Abs(_zoom / _wanted - 1f) > 0.002f;

    /// <summary>0 is all the way out, 1 all the way in. Null when it cannot be known.</summary>
    public static float? ZoomLevel => View() is { } view ? Mathf.Clamp01(Mathf.Log(view.Now / view.Least) / Mathf.Log(view.Most / view.Least)) : null;

    private readonly record struct ZoomView(float Now, float Least, float Most, object Port);

    private static ZoomView? View()
    {
        if (_zoomFailed || !IsVisible) return null;
        try
        {
            if (Viewport() is not { } port || LooseCall.Get(port, "Initialized") is not true) return null;
            float least = (float)LooseCall.Get(port, "ZoomMin")!, most = (float)LooseCall.Get(port, "ZoomMax")!;
            if (least <= 0f || most <= least) return null;
            return new ZoomView((float)LooseCall.Get(LooseCall.Get(port, "State")!, "Zoom")!, least, most, port);
        }
        catch (Exception e)
        {
            FailZoom(e);
            return null;
        }
    }

    private static void FailZoom(Exception e)
    {
        _zoomFailed = true;
        Report("zooming the map", e);
    }

    private static void FailMove(Exception e)
    {
        _moveFailed = true;
        Report("moving the map", e);
        Follow();
    }

    /// <summary>Changing over draws the map with the other view's own zoom at once. This puts it right before anybody sees it.</summary>
    private static void Apply(object port)
    {
        try { LooseCall.Invoke(_screen!, "ApplyDisplayedViewportState", LooseCall.Get(port, "State")); }
        catch (MissingMethodException) { /* Then it is right in the next picture. */ }
    }

    /// <summary>A way on the screen as a way on the map, which can lie turned.</summary>
    private static Vector2 Turned(object port, float right, float up)
    {
        float turn = -(float)LooseCall.Get(LooseCall.Get(port, "Definition")!, "CoordinateRotation")! * Mathf.Deg2Rad, sin = Mathf.Sin(turn), cos = Mathf.Cos(turn);
        return new Vector2(right * cos - up * sin, right * sin + up * cos);
    }

    /// <summary>The place of a view is a value inside a value: change a copy and put it back.</summary>
    private static void Write(object port, Vector2 center, int? level)
    {
        object state = LooseCall.Get(port, "State")!;
        LooseCall.Set(state, "Center", center);
        if (level is { } shown) LooseCall.Set(state, "Level", shown);
        LooseCall.Set(port, "State", state);
    }

    /// <summary>The view of the map on the PDA, never the one of the player's own map screen.</summary>
    private static object? Viewport()
    {
        string kind = _center == null ? "Mini" : "Main";
        if (!_renamed || _center != null) try
        {
            object? map = LooseCall.Get(_screen!, "_displayedExternalMap"), controller = map == null ? null : LooseCall.Get(map, kind + "Controller");
            return controller == null ? null : LooseCall.Get(controller, "_viewport");
        }
        catch (MissingMemberException) when (_center == null) { _renamed = true; /* These are private names, and may change: look for what they stand for. */ }

        Assembly mod = _screen!.GetType().Assembly;
        bool Ours(Type t) => t.Assembly == mod;
        object? shown = LooseCall.FindPart(_screen, p => p.GetType().Name.EndsWith("Registration", StringComparison.Ordinal), Ours, 2);
        if (shown == null) throw new MissingMemberException("no map for other mods found");
        if (ReferenceEquals(shown, _shownMap)) return _viewport;
        _viewport = LooseCall.FindPart(shown, p => LooseCall.Has(p, "SetZoom") && p.GetType().Name.Contains(kind, StringComparison.Ordinal), Ours)
            ?? LooseCall.FindPart(shown, p => LooseCall.Has(p, "SetZoom"), Ours) ?? throw new MissingMemberException("no view to zoom found");
        _shownMap = shown;
        return _viewport;
    }
}
