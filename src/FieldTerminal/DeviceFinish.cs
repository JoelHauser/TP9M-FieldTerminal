using System.IO.Compression;
using FieldTerminal.Core;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace FieldTerminal;

/// <summary>
/// What a case is made of: the pictures of a metal one, what it mirrors, and the stones set into it. All of it is worked out on another thread and handed
/// to the game piece by piece, so nothing stutters when another one is picked.
/// </summary>
internal sealed class DeviceFinish(DeviceUnit unit)
{
    /// <summary>The same shader as the case has.</summary>
    private const string ShaderName = "p0/Reflective/Bumped Specular SMap";

    private sealed record Metal(PdaCase Of, Finish Finish, DeviceModel.Picture Picture, DeviceModel.Picture Gloss, Color32[][]? Room);
    private sealed record Set(float[]? Points, int[]? Corners, byte[] Colour, byte[] Facing, Color32[][]? Room);

    // The same for all devices.
    private static readonly Dictionary<Mirrored.Room, RenderTexture> Rooms = [];

    private Task<Metal>? _making;
    private PdaCase? _wanted, _shown;
    private Finish? _finish;
    private Texture2D? _picture, _gloss;
    private Material? _case;

    private Task<Set>? _setting;
    private PdaStones _stones, _stonesWanted;
    private Mesh? _mesh;
    private Material? _cut;
    private Texture2D? _cutPicture, _cutFacing;
    private MeshRenderer? _renderer;
    private MeshFilter? _filter;
    private float _strength = -1f, _light = 0.3f;
    private bool _failed;

    public bool IsMetal => _finish != null;
    /// <summary>Of a metal case. Null: it is painted.</summary>
    public Texture2D? Picture => _picture;

    /// <summary>Every frame. True: the case looks different now.</summary>
    /// <param name="material">Of the case, or null before there is one.</param>
    public bool Step(Material? material, PdaCase paint, PdaStones stones)
    {
        _case = material;
        bool changed = false;
        try
        {
            changed = StepCase(paint);
            StepStones(stones);
            Shine();
        }
        catch (Exception e)
        {
            // The painted case is always there.
            if (!_failed) Plugin.Logger.LogError($"The case of the {unit.Name} could not be made: {e}");
            _failed = true;
        }
        return changed;
    }

    private bool StepCase(PdaCase paint)
    {
        if (_wanted != paint)
        {
            _wanted = paint;
            _failed = false;
            // One that is still being made for the case before is left alone, nobody waits for it.
            Finish? finish = Finish.Of(paint);
            _making = finish == null ? null : Task.Run(() => Make(paint, finish));
            if (finish == null) { Bare(); _shown = paint; return true; }
        }
        if (_making is not { IsCompleted: true } done || _shown == paint) return false;
        _making = null;
        _shown = paint;
        Metal made = done.Result;
        Texture2D picture = DeviceModel.Make(made.Picture.Name, made.Picture.Width, made.Picture.Height, true, made.Picture.Data, false), gloss = DeviceModel.Make(made.Gloss.Name, made.Gloss.Width, made.Gloss.Height, false, made.Gloss.Data, true);
        Keep(RoomOf(made.Finish), made.Room);
        (Texture2D? before, Texture2D? glossBefore) = (_picture, _gloss);
        (_picture, _gloss, _finish, _strength) = (picture, gloss, made.Finish, -1f);
        // The material gets the new ones right after this, in the same frame.
        if (before != null) UnityEngine.Object.Destroy(before);
        if (glossBefore != null) UnityEngine.Object.Destroy(glossBefore);
        ActionLog.Did($"the case is {Themes.Words(paint.ToString()).ToLowerInvariant()} now");
        return true;
    }

    private void Bare()
    {
        if (_picture != null) UnityEngine.Object.Destroy(_picture);
        if (_gloss != null) UnityEngine.Object.Destroy(_gloss);
        (_picture, _gloss, _finish) = (null, null, null);
    }

    private static Mirrored.Room RoomOf(Finish finish) => finish.Rainbow ? Mirrored.Room.Rainbow : Mirrored.Room.Plain;

    private Metal Make(PdaCase paint, Finish finish)
    {
        DeviceModel.Picture picture = DeviceModel.ReadPicture(unit.Pictures + "_DiffuseSpec.tex"), gloss = DeviceModel.ReadPicture(unit.Pictures + "_Gloss.tex");
        var mask = new byte[picture.Width * picture.Height];
        using (var unpacked = new DeflateStream(new MemoryStream(DeviceModel.Bytes(unit.Pictures + ".mask")), CompressionMode.Decompress)) unpacked.ReadExactly(mask);
        (byte[] metal, byte[] sharp) = FinishPaint.Make(picture.Data, gloss.Data, mask, picture.Width, gloss.Width, finish);
        return new Metal(paint, finish, picture with { Name = "FieldTerminal metal", Data = metal }, gloss with { Name = "FieldTerminal metal gloss", Data = sharp }, Faces(RoomOf(finish)));
    }

    /// <summary>Gives the material of the case what belongs to it now.</summary>
    public void Put(Material material, Texture2D painted, Texture2D paintedGloss)
    {
        bool metal = _finish != null;
        material.mainTexture = metal ? _picture! : painted;
        if (!material.HasProperty("_SpecMap")) return;
        material.SetTexture("_SpecMap", metal ? _gloss! : paintedGloss);
        // A metal shines in its own colour and with all its strength. FinishPaint makes up for it where there is no metal.
        material.SetColor("_SpecColor", metal ? new Color(_finish!.Tint.X, _finish.Tint.Y, _finish.Tint.Z, 1f) : new Color(0.5f, 0.5f, 0.5f, 1f));
        material.SetVector("_SpecVals", metal ? new Vector4(2f, 0.3f, 0f, 0f) : new Vector4(1f, 1f, 0f, 0f));
        material.SetFloat("_NormalIntensity", metal ? _finish!.Grain : 1f);
        if (metal && Rooms.TryGetValue(RoomOf(_finish!), out RenderTexture? room)) material.SetTexture("_Cube", room);
        else material.SetColor("_ReflectColor", Color.black);
        _strength = -1f;
    }

    /// <summary>What is mirrored is as bright as it is around the player.</summary>
    private void Shine()
    {
        if (_finish == null && _stones == PdaStones.None) return;
        _light = Mathf.Lerp(_light, Mirrored.Strength(RoomLight.Stops), 1f - Mathf.Exp(-3f * Time.deltaTime));
        if (Mathf.Abs(_light - _strength) < 0.01f * _light) return;
        _strength = _light;
        if (_finish != null && _case != null && _case.HasProperty("_SpecMap"))
        {
            // The strength of the shine is in the picture and its colour is this one.
            float all = Mirrored.Most * _light;
            _case.SetColor("_ReflectColor", new Color(_finish.Tint.X * all, _finish.Tint.Y * all, _finish.Tint.Z * all, 1f));
        }
        if (_cut == null) return;
        (System.Numerics.Vector3 shine, _) = Stones.Of(_stones);
        float bright = Mirrored.Most * _light;
        _cut.SetColor("_ReflectColor", new Color(shine.X * bright, shine.Y * bright, shine.Z * bright, 1f));
    }

    // ------------------------------------------------------------ what is mirrored

    private static Color32[][]? Faces(Mirrored.Room room)
    {
        lock (Rooms) if (Rooms.ContainsKey(room)) return null;
        return Enumerable.Range(0, 6).Select(face => Mirrored.Face(room, face).Select(c => (Color32)new Color(c.X, c.Y, c.Z, 1f)).ToArray()).ToArray();
    }

    // The 5.0 game cannot fill an ordinary cube picture, so every side comes from a flat one.
    private static void Keep(Mirrored.Room room, Color32[][]? faces)
    {
        if (faces == null) return;
        lock (Rooms)
        {
            if (Rooms.ContainsKey(room)) return;
            var cube = new RenderTexture(Mirrored.Size, Mirrored.Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = "FieldTerminal room", dimension = UnityEngine.Rendering.TextureDimension.Cube, useMipMap = false, hideFlags = HideFlags.DontUnloadUnusedAsset, filterMode = FilterMode.Bilinear };
            cube.Create();
            var side = new Texture2D(Mirrored.Size, Mirrored.Size, TextureFormat.RGBA32, false, true);
            for (int face = 0; face < 6; face++)
            {
                side.SetPixels32(new Il2CppStructArray<Color32>(faces[face]));
                side.Apply(false, false);
                Graphics.CopyTexture(side, 0, 0, cube, face, 0);
            }
            UnityEngine.Object.Destroy(side);
            Rooms[room] = cube;
        }
    }

    // ------------------------------------------------------------ stones

    /// <summary>The place for the stones on a device in the hand. Empty until there are some.</summary>
    public GameObject AddStones(Transform device)
    {
        var body = new GameObject("Stones");
        body.transform.SetParent(device, false);
        _filter = body.AddComponent<MeshFilter>();
        _renderer = body.AddComponent<MeshRenderer>();
        _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _renderer.enabled = false;
        Seat();
        return body;
    }

    private void Seat()
    {
        if (_renderer == null || _filter == null) return;
        bool on = _stones != PdaStones.None && _mesh != null && _cut != null;
        if (on) (_filter.sharedMesh, _renderer.sharedMaterial) = (_mesh, _cut);
        _renderer.enabled = on;
    }

    private void StepStones(PdaStones stones)
    {
        if (_stonesWanted != stones)
        {
            _stonesWanted = stones;
            _failed = false;
            bool mesh = _mesh == null;
            _setting = stones == PdaStones.None ? null : Task.Run(() => Cut(stones, mesh));
            if (stones == PdaStones.None) { _stones = stones; Seat(); return; }
        }
        if (_setting is not { IsCompleted: true } done) return;
        _setting = null;
        Set set = done.Result;
        if (_mesh == null && set.Points != null) _mesh = DeviceModel.MakeMesh("stones", set.Points, set.Corners!);
        Keep(Mirrored.Room.Sparks, set.Room);
        Loose();
        Shader? shader = Shader.Find(ShaderName);
        if (shader == null || _mesh == null) return; // no stones are better than dull ones
        (_cutPicture, _cutFacing) = (Small("stone", set.Colour, false), Small("stone facets", set.Facing, true));
        _cut = new Material(shader) { name = "FieldTerminal stones", hideFlags = HideFlags.DontUnloadUnusedAsset, mainTexture = _cutPicture };
        (System.Numerics.Vector3 shine, _) = Stones.Of(stones);
        _cut.SetTexture("_BumpMap", _cutFacing);
        _cut.SetTexture("_SpecMap", Texture2D.whiteTexture);
        _cut.SetTexture("_Cube", Rooms[Mirrored.Room.Sparks]);
        _cut.SetColor("_Color", Color.white);
        _cut.SetColor("_SpecColor", new Color(shine.X, shine.Y, shine.Z, 1f));
        _cut.SetVector("_SpecVals", new Vector4(2f, 0f, 0f, 0f));
        _cut.SetVector("_DefVals", new Vector4(1f, 0f, 0f, 0f));
        _cut.SetFloat("_Glossness", 1f);
        _cut.SetFloat("_Specularness", 0.93f);
        // As the case has it, see DeviceModel.
        _cut.SetFloat("_StencilType", 2f);
        (_stones, _strength) = (stones, -1f);
        Seat();
        ActionLog.Did($"stones in the case: {Themes.Words(stones.ToString()).ToLowerInvariant()}");
    }

    private Set Cut(PdaStones stones, bool mesh)
    {
        (float[] Points, int[] Corners)? cut = null;
        if (mesh)
        {
            using var reader = new BinaryReader(new MemoryStream(DeviceModel.Bytes(Path.ChangeExtension(unit.Mesh, ".stones"))));
            var seats = new StoneSeat[reader.ReadInt32()];
            System.Numerics.Vector3 Three() => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (int i = 0; i < seats.Length; i++) seats[i] = new StoneSeat(Three(), Three(), reader.ReadSingle());
            cut = Stones.Mesh(seats);
        }
        (byte[] colour, byte[] facing) = Stones.Picture(stones);
        return new Set(cut?.Points, cut?.Corners, colour, facing, Faces(Mirrored.Room.Sparks));
    }

    private static Texture2D Small(string name, byte[] data, bool linear)
    {
        var texture = new Texture2D(Stones.Wide, Stones.High, TextureFormat.RGBA32, true, linear) { name = "FieldTerminal " + name, hideFlags = HideFlags.DontUnloadUnusedAsset, anisoLevel = 4, filterMode = FilterMode.Trilinear };
        Compat.FullSize.Keep(texture);
        var points = new Il2CppStructArray<Color32>(data.Length / 4);
        Compat.Bulk.Copy(data, points);
        texture.SetPixels32(points);
        texture.Apply(true, true);
        return texture;
    }

    private void Loose()
    {
        foreach (Texture2D? texture in (Texture2D?[])[_cutPicture, _cutFacing]) if (texture != null) UnityEngine.Object.Destroy(texture);
        if (_cut != null) UnityEngine.Object.Destroy(_cut);
        (_cut, _cutPicture, _cutFacing) = (null, null, null);
    }

    /// <summary>Another device has taken its place.</summary>
    public void Destroy()
    {
        Bare();
        Loose();
        if (_mesh != null) UnityEngine.Object.Destroy(_mesh);
        (_mesh, _making, _setting, _wanted, _shown, _stones, _stonesWanted, _case, _renderer, _filter) = (null, null, null, null, null, PdaStones.None, PdaStones.None, null, null, null);
    }
}
