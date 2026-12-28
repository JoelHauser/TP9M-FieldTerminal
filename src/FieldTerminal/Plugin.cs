using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using FieldTerminal.Core;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace FieldTerminal;

[BepInPlugin(Id, "Maximozev-FieldTerminal", "1.1.0")]
[BepInDependency(DynamicMapsId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(SatelliteId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(MagazineLoading.Id, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BasePlugin
{
    public const string Id = "com.maximozev.fieldterminal";
    public const string DynamicMapsId = "com.mpstark.dynamicmaps";
    public const string SatelliteId = "com.fums.satellite";

    internal static ManualLogSource Logger = null!;
    internal static Settings Settings = null!;

    public override void Load()
    {
        Logger = Log;
        Settings = new Settings(Config);
        Settings.KeepSaved();
        PdaMap.Begin(Config);
        // Before the first one is put on the PDA: a class of ours is unknown to the game until then.
        ClassInjector.RegisterTypeInIl2Cpp<GlassPasses>();
        AddComponent<PdaController>();
        var harmony = new Harmony(Id);
        harmony.PatchAll(typeof(Plugin).Assembly);
        HandRequests.Patch(harmony);
        PdaMouse.Patch(harmony);
        MagazineLoading.Patch(harmony);
        PdaInInventory.Patch(harmony);
        Logger.LogInfo($"Loaded. Dynamic Maps found: {IL2CPPChainloader.Instance.Plugins.ContainsKey(DynamicMapsId)}, Satellite found: {IL2CPPChainloader.Instance.Plugins.ContainsKey(SatelliteId)}");
    }
}
