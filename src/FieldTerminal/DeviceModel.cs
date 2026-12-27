using System.IO.Compression;
using System.Text;
using FieldTerminal.Core;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace FieldTerminal;

/// <summary>
/// The meshes and textures of one device, made by assets/model/build_*.py and stored inside the plugin. They are put
/// together here with the game's own shader, so no asset bundle is needed. The files are read and unpacked on another thread, without
/// the game, and handed to the game one at a time, so that changing the device does not make it stutter.
/// </summary>
internal sealed class DeviceModel(DeviceUnit unit)
{
    private sealed record Part(string Name, Vector3 Pivot, Mesh Mesh);

    private readonly List<Part> _parts = [];
    private Texture2D? _color, _normal, _gloss;
    private Material? _material;
    private Lamp? _red, _green;

    /// <summary>A texture as the graphics card wants it, and a mesh as the file has it: plain numbers.</summary>
    private sealed record Picture(string Name, int Width, int Height, bool Alpha, byte[] Data);
    private sealed record Shape(string Name, float[] Pivot, float[] Points, int[] Corners);

    private Task<(Shape[] Shapes, Picture[] Pictures)>? _files;
    private int _step;

    public DeviceUnit Unit => unit;
    /// <summary>Nothing more is to come. If it failed there is a plain box instead.</summary>
    public bool IsReady { get; private set; }

    /// <summary>Starts to read the files, on another thread.</summary>
    public void Begin() => _files ??= Task.Run(() => (ReadShapes(unit.Mesh), new[] { "_DiffuseSpec", "_NormalPacked", "_Gloss" }.Select(p => ReadPicture(unit.Pictures + p + ".tex")).ToArray()));

    /// <summary>Every frame until it is ready: gives the game one more thing.</summary>
    public void Step()
    {
        if (IsReady) return;
        Begin();
        if (!_files!.IsCompleted) return;
        try
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            (Shape[] shapes, Picture[] pictures) = _files.Result;
            if (_step < 3)
            {
                Texture2D made = Make(pictures[_step], linear: _step > 0);
                if (_step == 0) _color = made; else if (_step == 1) _normal = made; else _gloss = made;
            }
            else MakePart(shapes[_step - 3]);
            _most = Math.Max(_most, watch.Elapsed.TotalMilliseconds);
            if (++_step < 3 + shapes.Length) return;
            Plugin.Logger.LogInfo($"Model of the {unit.Name}: {string.Join(", ", _parts.Select(p => $"{p.Name} {p.Mesh.vertexCount}"))} points, textures {_color!.width} and {_gloss!.width}, at most {_most:F1} ms at a time");
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"The model of the {unit.Name} could not be loaded: {e}");
            Destroy(); // half of it is of no use
        }
        IsReady = true;
        _files = null;
    }

    private double _most;

    /// <summary>All that is left at once: the PDA is needed now.</summary>
    public void Finish()
    {
        Begin();
        try { _files?.Wait(); } catch (AggregateException) { /* Step tells what happened. */ }
        while (!IsReady) Step();
    }

    /// <summary>Another device has taken its place.</summary>
    public void Destroy()
    {
        foreach (Part part in _parts) UnityEngine.Object.Destroy(part.Mesh);
        _parts.Clear();
        foreach (Texture2D? texture in (Texture2D?[])[_color, _normal, _gloss]) if (texture != null) UnityEngine.Object.Destroy(texture);
        if (_material != null) UnityEngine.Object.Destroy(_material);
        _red?.Destroy();
        _green?.Destroy();
        (_color, _normal, _gloss, _material, _paint, _red, _green) = (null, null, null, null, null, null, null);
    }

    private PdaCase? _paint;
    private float _wet;
    private Color _colour = Color.white;

    /// <summary>The picture of the case.</summary>
    public Texture? Colour => _color;
    /// <summary>Places on its front, around the screen, where a drop can lie.</summary>
    public List<CaseSpot> Spots { get; } = [];

    /// <summary>Wet plastic is a little darker and shines more.</summary>
    public void Wet(float wet)
    {
        _wet = wet;
        if (_material == null) return;
        float dark = 1f - 0.16f * wet;
        _material.SetColor("_Color", new Color(_colour.r * dark, _colour.g * dark, _colour.b * dark, 1f));
        _material.SetFloat("_Glossness", 1f + 0.8f * wet);
    }

    /// <summary>The colour of the case. Wear, labels and shine stay.</summary>
    public void Paint(PdaCase paint)
    {
        if (_material == null || _paint == paint) return;
        _paint = paint;
        (float red, float green, float blue) = Themes.Paint(paint);
        _colour = new Color(red, green, blue);
        Wet(_wet);
    }

    /// <summary>Returns null when there is no model to show.</summary>
    public DeviceBody? AddTo(Transform device)
    {
        if (_parts.Count == 0 || _color == null || _normal == null || _gloss == null) return null;
        if (_material == null)
        {
            Shader? shader = Shader.Find("p0/Reflective/Bumped Specular SMap");
            bool game = shader != null;
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) return null;
            _material = new Material(shader) { hideFlags = HideFlags.DontUnloadUnusedAsset, mainTexture = _color };
            _material.SetTexture("_BumpMap", _normal);
            if (game)
            {
                // Strength of the shine is the colour's alpha, its sharpness the gloss picture.
                _material.SetTexture("_SpecMap", _gloss);
                _material.SetColor("_Color", Color.white);
                _material.SetFloat("_Glossness", 1f);
                _material.SetFloat("_Specularness", 1f);
                _material.SetColor("_ReflectColor", Color.black);
                _material.SetVector("_SpecVals", new Vector4(1f, 1f, 0f, 0f));
                // The mark the game gives to hands. In winter it covers everything with snow that has no mark.
                _material.SetFloat("_StencilType", 2f);
            }
            else _material.EnableKeyword("_NORMALMAP");
            Plugin.Logger.LogInfo($"PDA shader: {shader.name}");
        }
        _red ??= Lamp.Make(new Color(0.62f, 0.05f, 0.03f));
        _green ??= Lamp.Make(new Color(0.07f, 0.52f, 0.10f));

        Transform? power = null, pad = null, ok = null;
        var keys = new Transform?[4];
        var all = new List<GameObject>();
        Renderer? red = null, green = null;
        foreach (Part part in _parts)
        {
            var body = new GameObject(part.Name);
            all.Add(body);
            body.transform.SetParent(device, false);
            body.transform.localPosition = part.Pivot;
            body.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
            MeshRenderer renderer = body.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            switch (part.Name)
            {
                case "Power": power = body.transform; break;
                case "Pad": pad = body.transform; break;
                case "Ok": ok = body.transform; break;
                case "KeyUp": keys[0] = body.transform; break;
                case "KeyDown": keys[1] = body.transform; break;
                case "KeyLeft": keys[2] = body.transform; break;
                case "KeyRight": keys[3] = body.transform; break;
                case "LedRed": red = renderer; break;
                case "LedGreen": green = renderer; break;
            }
        }
        return power == null || pad == null || ok == null || red == null || green == null
            ? throw new InvalidDataException("the PDA model has no buttons")
            : new DeviceBody(unit, all, power, pad, ok, keys, red, _red, green, _green, _material);
    }

    /// <summary>
    /// Number of parts, then for each: name, pivot, and points (position, normal, texture place: 8 floats each) with
    /// 16-bit triangle corners.
    /// </summary>
    private static Shape[] ReadShapes(string name)
    {
        using var reader = new BinaryReader(new MemoryStream(Bytes(name)));
        var shapes = new Shape[reader.ReadInt32()];
        for (int p = 0; p < shapes.Length; p++)
        {
            string part = Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
            float[] pivot = [reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()];
            var points = new float[reader.ReadInt32() * 8];
            var corners = new int[reader.ReadInt32()];
            for (int i = 0; i < points.Length; i++) points[i] = reader.ReadSingle();
            for (int i = 0; i < corners.Length; i++) corners[i] = reader.ReadUInt16();
            shapes[p] = new Shape(part, pivot, points, corners);
        }
        return shapes;
    }

    private void MakePart(Shape shape)
    {
        float[] from = shape.Points;
        int points = from.Length / 8;
        var positions = new Vector3[points];
        var normals = new Vector3[points];
        var places = new Vector2[points];
        for (int i = 0, k = 0; i < points; i++, k += 8)
            (positions[i], normals[i], places[i]) = (new Vector3(from[k], from[k + 1], from[k + 2]), new Vector3(from[k + 3], from[k + 4], from[k + 5]), new Vector2(from[k + 6], from[k + 7]));
        var pivot = new Vector3(shape.Pivot[0], shape.Pivot[1], shape.Pivot[2]);
        if (shape.Name == "Body") FindSpots(positions, normals, places, shape.Corners, pivot);

        var mesh = new Mesh { name = "FieldTerminal " + shape.Name, hideFlags = HideFlags.DontUnloadUnusedAsset };
        mesh.vertices = new Il2CppStructArray<Vector3>(positions);
        mesh.normals = new Il2CppStructArray<Vector3>(normals);
        mesh.uv = new Il2CppStructArray<Vector2>(places);
        mesh.triangles = new Il2CppStructArray<int>(shape.Corners);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        _parts.Add(new Part(shape.Name, pivot, mesh));
    }

    /// <summary>Written by tools/model/pack_textures.py: width, height, with or without alpha, then all sizes of it in the graphics card's own format.</summary>
    private static Picture ReadPicture(string name)
    {
        using var reader = new BinaryReader(new MemoryStream(Bytes(name)));
        int width = reader.ReadInt32(), height = reader.ReadInt32();
        bool alpha = reader.ReadInt32() == 1;
        var data = new byte[reader.ReadInt32()];
        using var unpacked = new DeflateStream(reader.BaseStream, CompressionMode.Decompress);
        unpacked.ReadExactly(data);
        return new Picture(name, width, height, alpha, data);
    }

    private static Texture2D Make(Picture picture, bool linear)
    {
        var texture = new Texture2D(picture.Width, picture.Height, picture.Alpha ? TextureFormat.DXT5 : TextureFormat.DXT1, true, linear)
        {
            name = picture.Name, hideFlags = HideFlags.DontUnloadUnusedAsset, anisoLevel = 8, filterMode = FilterMode.Trilinear,
        };
        texture.LoadRawTextureData(new Il2CppStructArray<byte>(picture.Data));
        texture.Apply(false, true);
        return texture;
    }

    private static byte[] Bytes(string name)
    {
        using Stream stream = Open(name);
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>Spread over the front by its area. Not where the screen or the buttons are.</summary>
    private void FindSpots(Vector3[] at, Vector3[] normals, Vector2[] places, int[] corners, Vector3 pivot)
    {
        var random = new System.Random(7);
        var front = new List<(int First, float Until)>();
        float area = 0f;
        for (int i = 0; i < corners.Length; i += 3)
        {
            Vector3 a = at[corners[i]], b = at[corners[i + 1]], c = at[corners[i + 2]];
            if ((normals[corners[i]] + normals[corners[i + 1]] + normals[corners[i + 2]]).z > -2.1f) continue;
            front.Add((i, area += Vector3.Cross(b - a, c - a).magnitude));
        }
        for (int tries = 0; tries < 2000 && Spots.Count < 70 && front.Count > 0; tries++)
        {
            float pick = (float)random.NextDouble() * area, u = (float)random.NextDouble(), v = (float)random.NextDouble() * (1f - u), w = 1f - u - v;
            int low = 0, high = front.Count - 1;
            while (low < high) { int middle = (low + high) / 2; if (front[middle].Until < pick) low = middle + 1; else high = middle; }
            int i = front[low].First, a = corners[i], b = corners[i + 1], c = corners[i + 2];
            Vector3 spot = at[a] * u + at[b] * v + at[c] * w + pivot;
            if (unit.Screen.Covers(spot.x, spot.y, 0.002f) || unit.Busy.Any(b => b.Covers(spot.x, spot.y)) || Spots.Any(s => (s.At - spot).sqrMagnitude < 0.0000090f)) continue;
            Spots.Add(new CaseSpot(spot, (normals[a] * u + normals[b] * v + normals[c] * w).normalized, places[a] * u + places[b] * v + places[c] * w));
        }
    }

    /// <summary>Reads one of the pictures stored inside the plugin.</summary>
    internal static Texture2D ReadTexture(string name, bool linear, bool mips = true)
    {
        byte[] bytes = Bytes(name);
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, mips, linear)
        {
            name = name, hideFlags = HideFlags.DontUnloadUnusedAsset, anisoLevel = 8, filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear,
        };
        if (!ImageConversion.LoadImage(texture, new Il2CppStructArray<byte>(bytes), false)) throw new InvalidDataException($"{name} is not a picture");
        texture.Compress(true);
        texture.Apply(false, true);
        return texture;
    }

    private static Stream Open(string name) => typeof(DeviceModel).Assembly.GetManifestResourceStream(name)
        ?? throw new FileNotFoundException($"{name} is not in the plugin");
}

/// <summary>What a status light looks like while it is lit.</summary>
internal sealed record Lamp(Material Lit)
{
    public static Lamp? Make(Color color)
    {
        // The same shader as the glass: it needs no light from outside.
        Shader? shader = Shader.Find("Unlit/Texture") ?? Shader.Find("UI/Default");
        if (shader == null) return null;
        var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontUnloadUnusedAsset };
        for (int i = 0; i < 16; i++) texture.SetPixel(i % 4, i / 4, color);
        texture.Apply();
        return new Lamp(new Material(shader) { hideFlags = HideFlags.DontUnloadUnusedAsset, mainTexture = texture });
    }

    public void Destroy()
    {
        if (Lit == null) return;
        UnityEngine.Object.Destroy(Lit.mainTexture);
        UnityEngine.Object.Destroy(Lit);
    }
}

/// <summary>The parts of a PDA in the hand that move or light up.</summary>
internal sealed class DeviceBody(DeviceUnit unit, IReadOnlyList<GameObject> all, Transform power, Transform pad, Transform ok, Transform?[] keys, Renderer red, Lamp? redLamp, Renderer green, Lamp? greenLamp, Material dark)
{
    private readonly Vector3 _power = power.localPosition, _pad = pad.localPosition, _ok = ok.localPosition;
    private readonly Vector3[] _keys = keys.Select(k => k != null ? k.localPosition : Vector3.zero).ToArray();
    private bool _redLit, _greenLit;

    /// <summary>Buttons go down exactly as far as the thumbs are on them.</summary>
    public void Move(ButtonPress left, PadThumb right)
    {
        power.localPosition = _power + new Vector3(0f, 0f, unit.PowerTravel * left.Depth);
        float down = right.Depth, aside = Mathf.Min(1f, Mathf.Sqrt(right.X * right.X + right.Y * right.Y));
        ok.localPosition = _ok + new Vector3(0f, 0f, down * Mathf.Lerp(unit.OkTravel, unit.PadSink, aside));
        if (unit.Pad == PadKind.Keys)
        {
            // Only the key under the thumb goes in, and OK stays up beside it.
            ok.localPosition = _ok + new Vector3(0f, 0f, down * unit.OkTravel * (1f - aside));
            for (int i = 0; i < 4; i++)
                if (keys[i] is { } key) key.localPosition = _keys[i] + new Vector3(0f, 0f, down * unit.PadSink * Mathf.Clamp01(i switch { 0 => right.Y, 1 => -right.Y, 2 => -right.X, _ => right.X }));
            return;
        }
        // The side under the thumb goes away from the player, a little already when the thumb only leans on it.
        float lean = Mathf.Max(down, right.Push * 0.35f) * unit.PadTilt;
        pad.localRotation = ok.localRotation = Quaternion.Euler(right.Y * lean, -right.X * lean, 0f);
        // A stick goes down as a whole when it is pressed.
        pad.localPosition = unit.Pad == PadKind.Stick ? _pad + (ok.localPosition - _ok) : _pad + new Vector3(0f, 0f, unit.PadSink * down * aside);
    }

    /// <summary>Another case takes its place.</summary>
    public void Destroy() { foreach (GameObject part in all) if (part != null) UnityEngine.Object.Destroy(part); }

    /// <summary>Red: something new in the diary. Green: it is on.</summary>
    public void Light(ScreenState state, float since, bool unread)
    {
        bool on = state is ScreenState.On or ScreenState.Starting;
        Set(red, redLamp, ref _redLit, on && unread && since % 1.6f < 0.18f);
        Set(green, greenLamp, ref _greenLit, on);
    }

    private void Set(Renderer light, Lamp? lamp, ref bool lit, bool on)
    {
        if (lit == on || lamp == null) return;
        lit = on;
        light.sharedMaterial = on ? lamp.Lit : dark;
    }
}
