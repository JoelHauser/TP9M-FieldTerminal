using System.Reflection;
using DynamicMaps.UI;
using HarmonyLib;
using UnityEngine;

namespace FieldTerminal;

/// <summary>The only class that touches Dynamic Maps. Do not call it when Plugin.HasDynamicMaps is false.</summary>
internal static class DynamicMapsBridge
{
    private static ModdedMapScreen? _screen;

    /// <summary>Shows the live map inside host, zoomed in and following the player. Returns false while Dynamic Maps is not ready or refuses.</summary>
    public static bool TryShow(RectTransform host)
    {
        if (_screen == null)
        {
            var found = Resources.FindObjectsOfTypeAll<ModdedMapScreen>();
            if (found.Length == 0) return false;
            _screen = found[0];
        }

        return _screen.TryRegisterExternalMap(Plugin.Id, host, "Mini");
    }

    // Dynamic Maps gives every screen of another mod its own view, but offers no function to zoom it. Changing
    // that view leaves the player's own map and its settings alone.
    private static float _wanted, _zoom;
    private static bool _zoomFailed;

    /// <summary>Zooms in (positive) or out by notches of the mouse wheel. Returns false at the end of the range.</summary>
    public static bool Zoom(float notches)
    {
        if (View() is not { } view) return false;
        float before = _wanted > 0f ? _wanted : view.Now;
        if (_wanted <= 0f) _zoom = before;
        _wanted = Mathf.Clamp(before * Mathf.Pow(1.22f, notches), view.Least, view.Most);
        return !Mathf.Approximately(before, _wanted);
    }

    /// <summary>Glides to the wanted zoom, and keeps it when the PDA is taken out again.</summary>
    public static void UpdateZoom(float deltaTime)
    {
        if (_wanted <= 0f || View() is not { } view) return;
        _wanted = Mathf.Clamp(_wanted, view.Least, view.Most); // another map has another range
        _zoom = Mathf.Lerp(_zoom, _wanted, 1f - Mathf.Exp(-14f * deltaTime));
        if (!Mathf.Approximately(view.Now, _zoom)) view.Set(_zoom);
    }

    public static bool IsZooming => _wanted > 0f && Mathf.Abs(_zoom / _wanted - 1f) > 0.002f;

    /// <summary>0 is all the way out, 1 all the way in. Null when it cannot be known.</summary>
    public static float? ZoomLevel => View() is { } view ? Mathf.Clamp01(Mathf.Log(view.Now / view.Least) / Mathf.Log(view.Most / view.Least)) : null;

    private readonly record struct ZoomView(float Now, float Least, float Most, Action<float> Set);

    private static ZoomView? View()
    {
        if (_zoomFailed || !IsVisible) return null;
        try
        {
            object? registration = Get(_screen!, "_displayedExternalMap"), controller = registration == null ? null : Get(registration, "MiniController");
            object? viewport = controller == null ? null : Get(controller, "_viewport");
            if (viewport == null || Get(viewport, "Initialized") is not true) return null;
            float least = (float)Get(viewport, "ZoomMin")!, most = (float)Get(viewport, "ZoomMax")!;
            if (least <= 0f || most <= least) return null;
            return new ZoomView((float)Get(Get(viewport, "State")!, "Zoom")!, least, most, value => _setZoom!.Invoke(viewport, [value]));
        }
        catch (Exception e)
        {
            _zoomFailed = true;
            Plugin.Logger.LogWarning($"This version of Dynamic Maps cannot be zoomed from the PDA: {e.Message}");
            return null;
        }
    }

    private static readonly Dictionary<(Type, string), MemberInfo> Members = [];
    private static MethodInfo? _setZoom;

    private static object? Get(object from, string name)
    {
        Type type = from.GetType();
        if (!Members.TryGetValue((type, name), out MemberInfo? member))
        {
            member = (MemberInfo?)AccessTools.Field(type, name) ?? AccessTools.Property(type, name) ?? throw new MissingMemberException(type.Name, name);
            Members[(type, name)] = member;
            if (name == "ZoomMin") _setZoom = AccessTools.Method(type, "SetZoom") ?? throw new MissingMethodException(type.Name, "SetZoom");
        }
        return member is FieldInfo field ? field.GetValue(from) : ((PropertyInfo)member).GetValue(from);
    }

    public static bool IsVisible => _screen != null && _screen.IsExternalMapVisible(Plugin.Id);

    public static void Hide()
    {
        if (_screen != null) _screen.UnregisterExternalMap(Plugin.Id);
    }
}
