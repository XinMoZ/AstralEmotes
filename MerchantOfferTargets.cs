using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
namespace AstralEmotes;

// Retain names and offer prices even when purchases clear or restock the original slot.
public static class MerchantOfferTargets
{
    private static readonly ConditionalWeakTable<MerchantInventory, Dictionary<(PingKind, ulong), PingText>> history = new();
    public static void Capture(MerchantInventory inventory)
    {
        var offers = history.GetOrCreateValue(inventory);
        foreach (var entry in inventory.AllEntries.Where(e => e.IsStocked))
        {
            var kind = entry switch { MerchantCardEntry => PingKind.ShopCard, MerchantPotionEntry => PingKind.ShopPotion, MerchantRelicEntry => PingKind.ShopRelic, MerchantCardRemovalEntry => PingKind.ShopRemoval, _ => (PingKind)0 };
            var item = entry switch { MerchantCardEntry c => (AbstractModel?)c.CreationResult?.Card, MerchantPotionEntry p => p.Model, MerchantRelicEntry r => r.Model, _ => null };
            if (kind == 0 || (item == null && kind != PingKind.ShopRemoval)) continue;
            string title = item switch { CardModel c => c.Title, PotionModel p => p.Title.GetFormattedText(), RelicModel r => r.Title.GetFormattedText(), _ => LocalText.Get("name.removal") };
            offers[(kind,item == null ? 0 : PingTargets.ModelKey(item))] = LocalText.Message("ping.Shop", ("name", item is CardModel card ? CardMessagePreview.Name(card) : new(title, PingText.Yellow)), ("price", new(entry.Cost.ToString(), PingText.Yellow)));
        }
    }
    public static PingText? Find(ulong player, PingKind kind, ulong model)
    {
        if (PingTargets.Run?.CurrentRoom is not MerchantRoom room) return null;
        var inventory = room.Inventories.FirstOrDefault(i => i.Player.NetId == player);
        if (inventory == null) return null;
        Capture(inventory);
        return history.GetOrCreateValue(inventory).GetValueOrDefault((kind,model));
    }
    private static void CaptureBeforePurchase(MerchantInventory? inventory)
    {
        if (inventory != null) Capture(inventory);
        else if (PingTargets.Run?.CurrentRoom is MerchantRoom room)
            foreach (var current in room.Inventories) Capture(current);
    }
    [HarmonyPatch(typeof(MerchantInventory), nameof(MerchantInventory.CreateForNormalMerchant))]
    private static class Created { private static void Postfix(MerchantInventory __result) => Capture(__result); }
    [HarmonyPatch(typeof(MerchantEntry), nameof(MerchantEntry.OnTryPurchaseWrapper))]
    private static class BeforePurchase { private static void Prefix(MerchantInventory? inventory) => CaptureBeforePurchase(inventory); }
    [HarmonyPatch(typeof(MerchantCardRemovalEntry), nameof(MerchantCardRemovalEntry.OnTryPurchaseWrapper))]
    private static class BeforeRemoval { private static void Prefix(MerchantInventory? inventory) => CaptureBeforePurchase(inventory); }
}
