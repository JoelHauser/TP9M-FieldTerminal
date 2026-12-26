using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace FieldTerminal;

/// <summary>
/// The game's own sounds of taking out and putting away a med, read from the installed game. The game only loads
/// them when a raid needs that med, so they are copied once from their bundle, which is then closed again.
/// A copy is needed: the game unloads the sound data of the originals before the raid, which left them silent.
/// </summary>
internal sealed class GameClips
{
    public const string Draw = "item_medkit_ai_00_draw", HeavyDraw = "item_medkit_grizzly_00_draw", PutAway = "item_medkit_ai_06_putaway";
    private static readonly string[] Bundles = ["item_medkit_ai", "item_medkit_grizzly"];

    private sealed record Samples(float[] Data, int Channels, int Rate);

    private readonly Dictionary<string, Samples> _samples = [];
    private readonly Dictionary<string, AudioClip> _clips = [];
    private readonly List<AudioClip> _originals = [];
    private readonly List<AssetBundle> _open = [];
    private bool _started;
    private float _closeAt;

    /// <summary>Call every frame. Starts in the menu, before a raid can want the same files.</summary>
    public void Update()
    {
        if (!_started)
        {
            _started = true;
            _closeAt = Time.realtimeSinceStartup + 10f;
            foreach (string name in Bundles) Open(name);
        }
        if (_open.Count == 0) return;
        bool loading = _originals.Any(c => c.loadState is AudioDataLoadState.Loading or AudioDataLoadState.Unloaded);
        if (loading && Time.realtimeSinceStartup < _closeAt) return;

        foreach (AudioClip original in _originals)
        {
            try { Copy(original); }
            catch (Exception e) { Plugin.Logger.LogWarning($"Could not copy the game sound {original.name}: {e.Message}"); }
        }
        _originals.Clear();
        foreach (AssetBundle bundle in _open) bundle.Unload(true);
        _open.Clear();
    }

    public AudioClip? Get(string name)
    {
        if (!_samples.TryGetValue(name, out Samples? s)) return null;
        // Made in the menu, these clips are empty by the time the raid starts, so check and make them again.
        if (!_clips.TryGetValue(name, out AudioClip? clip) || clip == null || clip.length < 0.01f)
        {
            _clips[name] = clip = AudioClip.Create(name, s.Data.Length / s.Channels, s.Channels, s.Rate, false);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            clip.SetData(new Il2CppStructArray<float>(s.Data), 0);
        }
        return clip;
    }

    private void Copy(AudioClip original)
    {
        var data = new Il2CppStructArray<float>(original.samples * original.channels);
        bool read = original.GetData(data, 0);
        float[] samples = data;
        float peak = samples.Max(Math.Abs);
        Plugin.Logger.LogInfo($"Game sound {original.name}: {original.length:F2} s, {original.loadState}, read {read}, peak {peak:F2}");
        if (read && peak > 0.001f) _samples[original.name] = new Samples(samples, original.channels, original.frequency);
    }

    private void Open(string name)
    {
        try
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Windows/assets/content/audio/weapons/usable_items", name + ".bundle");
            AssetBundle bundle = AssetBundle.LoadFromFile(path);
            if (bundle == null) { Plugin.Logger.LogWarning($"Could not open the game's {name} sounds"); return; }
            _open.Add(bundle);
            foreach (UnityEngine.Object asset in bundle.LoadAllAssets(Il2CppType.Of<AudioClip>()))
            {
                AudioClip? clip = asset.TryCast<AudioClip>();
                if (clip == null || clip.name is not (Draw or HeavyDraw or PutAway)) continue;
                clip.LoadAudioData();
                _originals.Add(clip);
            }
        }
        catch (Exception e) { Plugin.Logger.LogWarning($"Could not read the game's {name} sounds: {e.Message}"); }
    }
}
