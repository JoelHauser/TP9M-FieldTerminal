using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Bootstrap;
using FieldTerminal.Core;
using HarmonyLib;
using UnityEngine;

namespace FieldTerminal;

[BepInPlugin(Id, "Maximozev-FieldTerminal", "1.1.0")]
[BepInDependency(DynamicMapsId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(SatelliteId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(MagazineLoading.Id, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(Compat.StanceOverhaul.Id, BepInDependency.DependencyFlags.SoftDependency)]
public sealed partial class Plugin : BaseUnityPlugin
{
    public const string Id = "com.maximozev.fieldterminal";
    public const string DynamicMapsId = "com.mpstark.dynamicmaps";
    public const string SatelliteId = "com.fums.satellite";

    internal static new ManualLogSource Logger = null!;
    internal static Settings Settings = null!;

    private void Awake()
    {
        Logger = base.Logger;
        Settings = new Settings(Config);
        Settings.KeepSaved();
        PdaMap.Begin(Config);
        var pda = gameObject.AddComponent<PdaController>();
        var harmony = new Harmony(Id);
        Undo(harmony, pda);
        harmony.PatchAll(typeof(Plugin).Assembly);
        HandRequests.Patch(harmony);
        PdaMouse.Patch(harmony);
        MagazineLoading.Patch(harmony);
        PdaInInventory.Patch(harmony);
        Compat.StanceOverhaul.Patch(harmony);
        Logger.LogInfo($"Loaded. Dynamic Maps found: {Chainloader.PluginInfos.ContainsKey(DynamicMapsId)}, Satellite found: {Chainloader.PluginInfos.ContainsKey(SatelliteId)}");
    }
}
