using EFT.Weather;
using FieldTerminal.Core;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace FieldTerminal;

/// <summary>A place on the front of the case where a drop can lie.</summary>
internal readonly record struct CaseSpot(Vector3 At, Vector3 Normal, Vector2 Place);

/// <summary>
/// Rain and snow on the PDA. The game says how hard it falls and whether the player stands under the open sky. The drops are
/// small domes with the game's own shader, so they glint in its light, and each one shows the page behind it upside down, as a lens does.
/// </summary>
internal sealed class DeviceWeather
{
    private const int OnGlass = 90;
    // How far in front of the glass they start, so that they never flicker with it.
    private const float Before = 0.00012f;

    private readonly WetGlass _glass;
    private readonly Area _screen;
    private readonly WetCase _case;
    private readonly BeadMesh _drops, _beads, _flakes;
    private readonly IReadOnlyList<CaseSpot> _spots;
    private readonly DeviceModel _model;
    private readonly Vector3 _middle;
    private readonly Shake _shake = new();
    private float _next, _falls, _paint;
    private Vector3 _way = Vector3.down;
    private Vector2 _tail = Vector2.up;
    private bool _snow, _failed, _told;

    /// <summary>0 to 1: how much of the screen is hard to read.</summary>
    public float Cover => _glass.Cover;
    public bool IsSnow => _snow;

    /// <param name="middle">The middle of the glass on the PDA.</param>
    public DeviceWeather(Transform device, Vector3 middle, DeviceModel model, Texture page)
    {
        (_middle, _model, _spots, _screen) = (middle, model, model.Spots, model.Unit.Screen);
        _glass = new WetGlass(OnGlass, _screen.Width / 2f, _screen.Height / 2f);
        _case = new WetCase(Math.Max(1, _spots.Count));
        Texture2D white = Texture2D.whiteTexture, black = Texture2D.blackTexture;
        _drops = new BeadMesh("Drops", device, OnGlass, Glass.Water(black, page, 0.55f, new Color(0.05f, 0.05f, 0.05f)));
        _beads = new BeadMesh("Beads", device, _spots.Count, Glass.Water(model.Colour ?? white, black, 1f, new Color(0.8f, 0.8f, 0.8f)));
        _flakes = new BeadMesh("Flakes", device, 2 * OnGlass + _spots.Count, Glass.Water(white, black, 0.05f, new Color(0.62f, 0.65f, 0.70f)));
    }

    /// <summary>Every frame while the PDA is out.</summary>
    public void Update(Vector3 position, Quaternion rotation, float seconds)
    {
        if (_failed) return;
        try
        {
            bool on = Plugin.Settings.Weather.Value;
            if (Time.time >= _next) { _next = Time.time + 0.25f; Read(on); }
            if (!on) { if (!_glass.IsDry || !_case.IsDry) Clear(); return; }
            Quaternion back = Quaternion.Inverse(rotation);
            // A PDA held up to the sky catches more than one held upright, and one turned away or face down nothing at all.
            float catches = Mathf.Clamp01(0.45f + 1.1f * Vector3.Dot(rotation * Vector3.forward, _way));
            System.Numerics.Vector3 pull = _shake.Update(new(position.x, position.y, position.z), seconds);
            Vector3 down = back * new Vector3(pull.X, pull.Y, pull.Z);
            if (down.x * down.x + down.y * down.y > 0.01f) _tail = -new Vector2(down.x, down.y).normalized;
            var weather = new Weather(_falls * catches, _snow, down.x, down.y);
            _glass.Update(weather, seconds);
            _case.Update(weather, seconds);
            Draw();
        }
        catch (Exception e)
        {
            _failed = true;
            Plugin.Logger.LogWarning($"The PDA stays dry in rain and snow: {e}");
        }
    }

    private void Read(bool on)
    {
        float hard = on && RainController.IsCameraUnderRain ? Mathf.Clamp01(RainController.Intensity) : 0f;
        _snow = Seasons.Controller is { } seasons && seasons.Season == ESeason.Winter;
        // Even a light rain can be seen on it.
        _falls = hard > 0.02f ? 0.18f + 0.82f * hard : 0f;
        // With the wind.
        if (_falls > 0f && RainController.FallingVectorV3 is { sqrMagnitude: > 0.0001f } way) _way = way.normalized;
        if (_falls > 0f == _told) return;
        _told = _falls > 0f;
        ActionLog.Did(_told ? $"{(_snow ? "snow" : "rain")} falls on the PDA, {hard:P0}" : "nothing falls on the PDA any more");
    }

    /// <param name="glove">In metres from the middle of the PDA.</param>
    public void Wipe(in Glove glove) => _glass.Wipe(glove.Moved(-_screen.X, -_screen.Y));

    /// <summary>It was put away, and dried on the way.</summary>
    public void Clear()
    {
        _glass.Clear();
        _case.Clear();
        _shake.Reset();
        Draw();
    }

    /// <summary>Draws all of them once with nothing on them, so the game has their shaders ready.</summary>
    public void Warm(bool on) { _drops.Warm(on); _beads.Warm(on); _flakes.Warm(on); }

    private void Draw()
    {
        for (int i = 0; i < OnGlass; i++)
        {
            if (!_glass.Changed[i]) continue;
            _glass.Changed[i] = false;
            Bead b = _glass.Beads[i];
            var at = new Vector3(_middle.x + b.X, _middle.y + b.Y, _middle.z - Before);
            var place = new Vector2(b.X / _screen.Width + 0.5f, b.Y / _screen.Height + 0.5f);
            // While it melts the flake gets smaller, and the water under it bigger.
            float water = b.Ice > 0f ? 0.7f * (1f - b.Ice) : 1f;
            // It hits the glass flat and wide, and draws together.
            float splash = b.Ice > 0f ? 0f : Mathf.Clamp01(1f - b.Age / WetGlass.Splash);
            _drops.Dome(i, at, Vector3.back, b.R * water * (1f + 0.55f * splash * splash), 1f + Mathf.Min(0.7f, b.Speed * 14f), 0.45f * (1f - 0.7f * splash), _tail, place, new Vector2(1f / _screen.Width, 1f / _screen.Height), 2.6f);
            _flakes.Flake(i, at + Vector3.back * 0.0002f, Vector3.back, b.R * Mathf.Sqrt(b.Ice), b.Turn);
            // The sky in the drop: a small spot near its top, as bright as the light around the player.
            float r = b.R * water;
            _flakes.Flake(OnGlass + _spots.Count + i, at + new Vector3(-0.36f * r, 0.40f * r, -0.42f * r), Vector3.back, r < 0.0005f ? 0f : 0.20f * r, b.Turn);
        }
        for (int i = 0; i < _spots.Count; i++)
        {
            if (!_case.Changed[i]) continue;
            _case.Changed[i] = false;
            (float size, float ice) = _case.Spots[i];
            CaseSpot spot = _spots[i];
            _beads.Dome(i, spot.At, spot.Normal, 0.0012f * size * (1f - ice), 1f, 0.5f, Vector2.up, spot.Place, Vector2.zero, 0f);
            _flakes.Flake(OnGlass + i, spot.At + spot.Normal * 0.0002f, spot.Normal, 0.0022f * size * Mathf.Sqrt(ice), i * 0.377f % 1f);
        }
        _drops.Send();
        _beads.Send();
        _flakes.Send();
        if (Mathf.Abs(_case.Wet - _paint) > 0.02f || _case.Wet == 0f && _paint != 0f) _model.Wet(_paint = _case.Wet);
    }

    public void Destroy()
    {
        _drops.Destroy();
        _beads.Destroy();
        _flakes.Destroy();
    }
}

/// <summary>Many small drops or flakes in one mesh. Only what changed is written, into arrays that the game keeps.</summary>
internal sealed class BeadMesh
{
    private const int Around = 10, Points = 1 + 2 * Around;
    private static readonly Vector2[] Ring = Enumerable.Range(0, Around).Select(k => new Vector2(Mathf.Cos(k * 2f * Mathf.PI / Around), Mathf.Sin(k * 2f * Mathf.PI / Around))).ToArray();

    private readonly Il2CppStructArray<Vector3> _at, _normals;
    private readonly Il2CppStructArray<Vector4> _tangents;
    private readonly Il2CppStructArray<Vector2> _places;
    private readonly GameObject _holder;
    private readonly Mesh _mesh;
    private readonly MeshRenderer _renderer;
    private readonly Material _material;
    private readonly bool[] _shown;
    private int _count;
    private bool _changed;

    public BeadMesh(string name, Transform device, int most, Material material)
    {
        _material = material;
        _shown = new bool[most];
        int points = Math.Max(1, most) * Points;
        (_at, _normals, _tangents, _places) = (new(points), new(points), new(points), new(points));
        for (int i = 0; i < points; i++) (_normals[i], _tangents[i]) = (Vector3.back, new Vector4(1f, 0f, 0f, -1f));
        var corners = new int[Math.Max(1, most) * Around * 9];
        for (int b = 0, i = 0; b < Math.Max(1, most); b++)
        for (int k = 0; k < Around; k++)
        {
            int first = b * Points, inner = first + 1 + k, next = first + 1 + (k + 1) % Around;
            // Seen from outside, clockwise.
            foreach (int c in (int[])[first, next, inner, inner, next, next + Around, inner, next + Around, inner + Around]) corners[i++] = c;
        }
        _mesh = new Mesh { name = "FieldTerminal " + name, hideFlags = HideFlags.DontUnloadUnusedAsset };
        _mesh.MarkDynamic();
        _mesh.vertices = _at;
        _mesh.normals = _normals;
        _mesh.tangents = _tangents;
        _mesh.uv = _places;
        _mesh.triangles = new Il2CppStructArray<int>(corners);
        _mesh.bounds = new Bounds(Vector3.zero, new Vector3(0.32f, 0.17f, 0.06f));
        GameObject holder = _holder = new GameObject(name);
        holder.transform.SetParent(device, false);
        holder.AddComponent<MeshFilter>().sharedMesh = _mesh;
        _renderer = holder.AddComponent<MeshRenderer>();
        _renderer.sharedMaterial = material;
        _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
        _renderer.enabled = false;
    }

    /// <summary>A drop.</summary>
    /// <param name="tall">Longer than wide, while it runs.</param>
    /// <param name="tail">Where its thin end points while it runs.</param>
    /// <param name="high">Its height as a part of its radius.</param>
    /// <param name="place">The place of its middle in the picture.</param>
    /// <param name="perMetre">How much of the picture a metre is.</param>
    /// <param name="lens">How far from its middle it shows the picture, turned upside down.</param>
    public void Dome(int bead, Vector3 at, Vector3 normal, float radius, float tall, float high, Vector2 tail, Vector2 place, Vector2 perMetre, float lens)
    {
        if (!Begin(bead, radius)) return;
        (Vector3 right, Vector3 up) = Sides(normal);
        int i = bead * Points;
        Write(i++, at + normal * (radius * high), normal, place);
        for (int ring = 0; ring < 2; ring++)
        {
            float wide = ring == 0 ? 0.62f : 1f, rise = ring == 0 ? 0.72f : 0f, lean = ring == 0 ? 0.55f : 1.15f, shows = ring == 0 ? -0.35f * lens : -lens;
            foreach (Vector2 way in Ring)
            {
                // Heavy at the bottom, thin at the top.
                float along = way.x * tail.x + way.y * tail.y, across = way.x * tail.y - way.y * tail.x;
                if (along > 0f) (along, across) = (along * (2f * tall - 1f), across * (1f - 0.45f * (tall - 1f) * along));
                float x = along * tail.x + across * tail.y, y = along * tail.y - across * tail.x;
                Vector3 side = right * way.x + up * way.y;
                Write(i++, at + (right * x + up * y) * (radius * wide) + normal * (radius * high * rise), (normal * Mathf.Cos(lean) + side * Mathf.Sin(lean)).normalized,
                    place + new Vector2(way.x * perMetre.x, way.y * perMetre.y) * (radius * shows));
            }
        }
    }

    /// <summary>A flake: a small uneven clump.</summary>
    public void Flake(int bead, Vector3 at, Vector3 normal, float radius, float turn)
    {
        if (!Begin(bead, radius)) return;
        (Vector3 right, Vector3 up) = Sides(normal);
        int i = bead * Points;
        Write(i++, at + normal * (radius * 0.35f), normal, new Vector2(0.5f, 0.5f));
        for (int ring = 0; ring < 2; ring++)
            for (int k = 0; k < Around; k++)
            {
                float rough = Rough(k + ring * Around, turn);
                Vector3 side = right * Ring[k].x + up * Ring[k].y;
                Write(i++, at + side * (radius * (ring == 0 ? 0.40f + 0.2f * rough : 0.62f + 0.42f * rough)) + normal * (ring == 0 ? radius * (0.18f + 0.2f * rough) : 0f), (normal + side * (ring == 0 ? 0.5f * rough : 0.7f)).normalized, new Vector2(0.5f, 0.5f));
            }
    }

    /// <summary>From 0 to 1, always the same for the same corner of the same flake.</summary>
    private static float Rough(int corner, float turn)
    {
        float far = Mathf.Sin(corner * 12.99f + turn * 78.23f) * 437.58f;
        return far - Mathf.Floor(far);
    }

    private static (Vector3 Right, Vector3 Up) Sides(Vector3 normal)
    {
        Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
        return (Vector3.Cross(up, normal), up);
    }

    /// <summary>False: there is nothing to draw, and it is taken away if it was there.</summary>
    private bool Begin(int bead, float radius)
    {
        bool shown = radius > 0.00005f;
        if (!shown && !_shown[bead]) return false;
        _changed = true;
        if (shown != _shown[bead]) { _shown[bead] = shown; _count += shown ? 1 : -1; }
        if (!shown) for (int k = 0; k < Points; k++) _at[bead * Points + k] = Vector3.zero;
        return shown;
    }

    private void Write(int i, Vector3 at, Vector3 normal, Vector2 place) => (_at[i], _normals[i], _places[i]) = (at, normal, place);

    public void Warm(bool on) => _renderer.enabled = on || _count > 0;

    public void Send()
    {
        if (!_changed) return;
        _changed = false;
        if (_renderer.enabled != _count > 0) _renderer.enabled = _count > 0;
        if (_count == 0) return;
        _mesh.vertices = _at;
        _mesh.normals = _normals;
        _mesh.uv = _places;
    }

    public void Destroy()
    {
        if (_holder != null) UnityEngine.Object.Destroy(_holder);
        UnityEngine.Object.Destroy(_mesh);
        UnityEngine.Object.Destroy(_material);
    }
}
