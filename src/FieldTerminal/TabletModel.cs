using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace FieldTerminal;

/// <summary>
/// The tablet's mesh and textures, made by assets/model/build_tablet.py and stored inside the plugin. They are put
/// together here with the game's own shader, so no asset bundle is needed.
/// </summary>
internal sealed class TabletModel
{
    /// <summary>The glass lies a little deeper than the frame around it.</summary>
    public const float GlassFront = 0.0098f;

    private Mesh? _mesh;
    private Texture2D? _color, _normal, _gloss;
    private Material? _material;

    public void Load()
    {
        try
        {
            _mesh = ReadMesh("pda_tablet.mesh");
            _color = ReadTexture("T_PDA_DiffuseSpec.png", linear: false);
            _normal = ReadTexture("T_PDA_NormalPacked.png", linear: true);
            _gloss = ReadTexture("T_PDA_Gloss.png", linear: true);
            Plugin.Logger.LogInfo($"Tablet model: {_mesh.vertexCount} points, textures {_color.width} and {_gloss.width}");
        }
        catch (Exception e) { Plugin.Logger.LogError($"The tablet model could not be loaded: {e}"); }
    }

    /// <summary>Returns false when there is no model to show.</summary>
    public bool AddTo(Transform device)
    {
        if (_mesh == null || _color == null || _normal == null || _gloss == null) return false;
        if (_material == null)
        {
            Shader? shader = Shader.Find("p0/Reflective/Bumped Specular SMap");
            bool game = shader != null;
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) return false;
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
            }
            else _material.EnableKeyword("_NORMALMAP");
            Plugin.Logger.LogInfo($"Tablet shader: {shader.name}");
        }

        var body = new GameObject("Tablet");
        body.transform.SetParent(device, false);
        body.AddComponent<MeshFilter>().sharedMesh = _mesh;
        body.AddComponent<MeshRenderer>().sharedMaterial = _material;
        return true;
    }

    /// <summary>Points (position, normal, texture place: 8 floats each) and 16-bit triangle corners.</summary>
    private static Mesh ReadMesh(string name)
    {
        using var reader = new BinaryReader(Open(name));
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

        var mesh = new Mesh { name = "FieldTerminal tablet", hideFlags = HideFlags.DontUnloadUnusedAsset };
        mesh.vertices = new Il2CppStructArray<Vector3>(positions);
        mesh.normals = new Il2CppStructArray<Vector3>(normals);
        mesh.uv = new Il2CppStructArray<Vector2>(places);
        mesh.triangles = new Il2CppStructArray<int>(triangles);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    private static Texture2D ReadTexture(string name, bool linear)
    {
        using Stream stream = Open(name);
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear)
        {
            name = name, hideFlags = HideFlags.DontUnloadUnusedAsset, anisoLevel = 8, filterMode = FilterMode.Trilinear,
        };
        if (!ImageConversion.LoadImage(texture, new Il2CppStructArray<byte>(bytes), false)) throw new InvalidDataException($"{name} is not a picture");
        texture.Compress(true);
        texture.Apply(false, true);
        return texture;
    }

    private static Stream Open(string name) => typeof(TabletModel).Assembly.GetManifestResourceStream(name)
        ?? throw new FileNotFoundException($"{name} is not in the plugin");
}
