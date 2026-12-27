using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;

namespace FieldTerminal;

/// <summary>
/// Hears about healing, weapon changes and reloads before the game starts them. The PDA then either goes away at once
/// or holds the action back for a moment, until the left hand is free.
/// </summary>
internal static class HandRequests
{
    public static void Patch(Harmony harmony)
    {
        // One by one: if a game update changes one of these, the others and the rest of the PDA still work.
        Try(harmony, typeof(Player), nameof(Player.TryProceed), nameof(BeforeTake));
        Type gun = typeof(Player.FirearmController);
        Try(harmony, gun, nameof(Player.FirearmController.ReloadMag), nameof(BeforeReloadMag));
        Try(harmony, gun, nameof(Player.FirearmController.QuickReloadMag), nameof(BeforeQuickReloadMag));
        // The game's own player controller has this one built in, so it does not come past the line above.
        Try(harmony, typeof(ClientFirearmController), nameof(ClientFirearmController.QuickReloadMag), nameof(BeforeQuickReloadMag));
        Try(harmony, gun, nameof(Player.FirearmController.ReloadCylinderMagazine), nameof(BeforeReloadCylinder));
        Try(harmony, gun, nameof(Player.FirearmController.ReloadWithAmmo), nameof(BeforeReloadWithAmmo));
        Try(harmony, gun, nameof(Player.FirearmController.ReloadBarrels), nameof(BeforeReloadBarrels));
    }

    private static void Try(Harmony harmony, Type type, string method, string prefix)
    {
        try { harmony.Patch(AccessTools.DeclaredMethod(type, method), new HarmonyMethod(typeof(HandRequests), prefix)); }
        catch (Exception e) { Plugin.Logger.LogWarning($"Cannot listen to {method}, the PDA will react a little later: {e.Message}"); }
    }

    /// <summary>False: the game must not start it now, because the PDA starts it itself in a moment.</summary>
    private static bool Ask(Func<PdaController, bool> ask)
    {
        try { return PdaController.Instance is not { } pda || ask(pda); }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"Checking a hand action failed, letting it through: {e}");
            return true;
        }
    }

    private static bool BeforeTake(Player __instance, Item item, Callback<IHandsController> completeCallback, bool scheduled) =>
        Ask(pda => pda.MayTake(__instance, item, () => __instance.TryProceed(item, completeCallback, scheduled)));

    private static bool BeforeReloadMag(Player.FirearmController __instance, Magazine magazine, ItemAddress itemAddress, Callback callback) =>
        Ask(pda => pda.MayReload(__instance, () => __instance.ReloadMag(magazine, itemAddress, callback)));

    private static bool BeforeQuickReloadMag(Player.FirearmController __instance, Magazine magazine, Callback callback) =>
        Ask(pda => pda.MayReload(__instance, () => __instance.QuickReloadMag(magazine, callback)));

    private static bool BeforeReloadCylinder(Player.FirearmController __instance, AmmoPack ammoPack, Callback callback, bool quickReload) =>
        Ask(pda => pda.MayReload(__instance, () => __instance.ReloadCylinderMagazine(ammoPack, callback, quickReload)));

    private static bool BeforeReloadWithAmmo(Player.FirearmController __instance, AmmoPack ammoPack, Callback callback) =>
        Ask(pda => pda.MayReload(__instance, () => __instance.ReloadWithAmmo(ammoPack, callback)));

    private static bool BeforeReloadBarrels(Player.FirearmController __instance, AmmoPack ammoPack, ItemAddress placeToPutContainedAmmoMagazine, Callback callback) =>
        Ask(pda => pda.MayReload(__instance, () => __instance.ReloadBarrels(ammoPack, placeToPutContainedAmmoMagazine, callback)));
}
