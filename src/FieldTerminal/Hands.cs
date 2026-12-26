using EFT;
using EFT.InventoryLogic;
using FieldTerminal.Core;

namespace FieldTerminal;

/// <summary>What the player holds and carries, and changing it through the game's own weapon switching.</summary>
internal sealed class Hands(Player player)
{
    private Item? _stowed;

    public PlayerContext Read()
    {
        Item? held = Held(), carried = Holstered();
        bool handgun = IsHandgun(held);
        return new PlayerContext(
            HasHandgun: handgun || IsHandgun(carried),
            HoldingHandgun: handgun,
            HoldingOtherItem: held != null && !handgun,
            ShortAction: player.HandsController?.TryCast<Player.FirearmController>()?.IsInReloadOperation() ?? false,
            LongAction: player.IsInventoryOpened,
            Alive: true);
    }

    public bool AreEmpty => Held() == null;

    /// <summary>Puts away whatever is held and remembers it.</summary>
    public void Empty()
    {
        Item? held = Held();
        if (held == null) return;
        _stowed = held;
        Plugin.Logger.LogInfo("Two hands: putting the weapon away");
        player.SetEmptyHands(null!);
    }

    public void TakeHandgun()
    {
        Item? handgun = Holstered();
        if (!IsHandgun(handgun)) handgun = IsHandgun(_stowed) ? _stowed : null;
        if (handgun == null) return;
        Plugin.Logger.LogInfo("One hand: taking the handgun");
        player.TryProceed(handgun, null!, true);
    }

    /// <summary>
    /// Takes the remembered weapon back, unless the player already took something else.
    /// Returns false while that weapon is still on its way out of the hands: try again later.
    /// </summary>
    public bool Restore()
    {
        if (_stowed == null) return true;
        Item? held = Held();
        if (held != null && held.Pointer == _stowed.Pointer) return false;
        _stowed = null;
        if (held != null) return true;
        Plugin.Logger.LogInfo("Taking the weapon back");
        player.TrySetLastEquippedWeapon(true);
        return true;
    }

    private Item? Held()
    {
        var hands = player.HandsController;
        return hands == null || hands.TryCast<Player.EmptyHandsController>() != null ? null : hands.Item;
    }

    private Item? Holstered() => player.Equipment.GetSlot(EquipmentSlot.Holster)?.ContainedItem;

    private static bool IsHandgun(Item? item) =>
        item != null && (item.TryCast<Pistol>() != null || item.TryCast<RevolverPistol>() != null);
}
