using System.Text;
using FieldTerminal.Core;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace FieldTerminal;

/// <summary>
/// The PDA's meshes and textures, made by assets/model/build_pda.py and stored inside the plugin. They are put
/// together here with the game's own shader, so no asset bundle is needed.
/// </summary>
internal sealed class DeviceModel
{
    private sealed record Part(string Name, Vector3 Pivot, Mesh Mesh);

    private readonly List<Part> _parts = [];
    private Texture2D? _color, _normal, _gloss;
    private Material? _material;
    private Lamp? _red, _green;

    public void Load()
    {
        try
        {
            ReadMeshes("pda.mesh");
            _color = ReadTexture("T_PDA_DiffuseSpec.png", linear: false);
            _normal = ReadTexture("T_PDA_NormalPacked.png", linear: true);
            _gloss = ReadTexture("T_PDA_Gloss.png", linear: true);
            Plugin.Logger.LogInfo($"PDA model: {string.Join(", ", _parts.Select(p => $"{p.Name} {p.Mesh.vertexCount}"))} points, textures {_color.width} and {_gloss.width}");
        }
        catch (Exception e) { Plugin.Logger.LogError($"The PDA model could not be loaded: {e}"); }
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
        Renderer? red = null, green = null;
        foreach (Part part in _parts)
        {
            var body = new GameObject(part.Name);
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
                case "LedRed": red = renderer; break;
                case "LedGreen": green = renderer; break;
            }
        }
        return power == null || pad == null || ok == null || red == null || green == null
            ? throw new InvalidDataException("the PDA model has no buttons")
            : new DeviceBody(power, pad, ok, red, _red, green, _green, _material);
    }

    /// <summary>
    /// Number of parts, then for each: name, pivot, and points (position, normal, texture place: 8 floats each) with
    /// 16-bit triangle corners.
    /// </summary>
    private void ReadMeshes(string name)
    {
        using var reader = new BinaryReader(Open(name));
        int parts = reader.ReadInt32();
        for (int p = 0; p < parts; p++)
        {
            string part = Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
            var pivot = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            _parts.Add(new Part(part, pivot, ReadMesh(reader, part, pivot)));
        }
    }

    private Mesh ReadMesh(BinaryReader reader, string name, Vector3 pivot)
    {
        int points = reader.ReadInt32(), corners = reader.ReadInt32();
        var positions = new Vector3[points];
        var normals = new Vector3[points];
        var places = new Vector2[points];
        for (int i = 0; i < points; i++)
        {
            positions[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            normals[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            places[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        }
        var triangles = new int[corners];
        for (int i = 0; i < corners; i++) triangles[i] = reader.ReadUInt16();
        if (name == "Body") FindSpots(positions, normals, places, triangles, pivot);

        var mesh = new Mesh { name = "FieldTerminal " + name, hideFlags = HideFlags.DontUnloadUnusedAsset };
        mesh.vertices = new Il2CppStructArray<Vector3>(positions);
        mesh.normals = new Il2CppStructArray<Vector3>(normals);
        mesh.uv = new Il2CppStructArray<Vector2>(places);
        mesh.triangles = new Il2CppStructArray<int>(triangles);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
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
            bool screen = PdaScreen.Covers(spot.x, spot.y, 0.002f), pad = spot.x > 0.082f && Mathf.Abs(spot.y - 0.01f) < 0.022f, power = Mathf.Abs(spot.x + 0.104f) < 0.009f && Mathf.Abs(spot.y - 0.008f) < 0.012f;
            if (screen || pad || power || Spots.Any(s => (s.At - spot).sqrMagnitude < 0.0000090f)) continue;
            Spots.Add(new CaseSpot(spot, (normals[a] * u + normals[b] * v + normals[c] * w).normalized, places[a] * u + places[b] * v + places[c] * w));
        }
    }

    /// <summary>Reads one of the pictures stored inside the plugin.</summary>
    internal static Texture2D ReadTexture(string name, bool linear, bool mips = true)
    {
        using Stream stream = Open(name);
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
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
}

/// <summary>The parts of a PDA in the hand that move or light up.</summary>
internal sealed class DeviceBody(Transform power, Transform pad, Transform ok, Renderer red, Lamp? redLamp, Renderer green, Lamp? greenLamp, Material dark)
{
    // How far the buttons go in, in metres. The thumb poses are made for these.
    private const float PowerTravel = 0.0014f, OkTravel = 0.0008f, PadSink = 0.0003f, PadTilt = 4.5f;

    private readonly Vector3 _power = power.localPosition, _pad = pad.localPosition, _ok = ok.localPosition;
    private bool _redLit, _greenLit;

    /// <summary>Buttons go down exactly as far as the thumbs are on them.</summary>
    public void Move(ButtonPress left, PadThumb right)
    {
        power.localPosition = _power + new Vector3(0f, 0f, PowerTravel * left.Depth);
        float down = right.Depth, aside = Mathf.Min(1f, Mathf.Sqrt(right.X * right.X + right.Y * right.Y));
        ok.localPosition = _ok + new Vector3(0f, 0f, down * Mathf.Lerp(OkTravel, PadSink, aside));
        // The side under the thumb goes away from the player, a little already when the thumb only leans on it.
        float lean = Mathf.Max(down, right.Push * 0.35f) * PadTilt;
        pad.localRotation = ok.localRotation = Quaternion.Euler(right.Y * lean, -right.X * lean, 0f);
        pad.localPosition = _pad + new Vector3(0f, 0f, PadSink * down * aside);
    }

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
