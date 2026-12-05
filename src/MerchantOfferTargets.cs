using System.Runtime.CompilerServices;
using System.Reflection;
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
    // The property return type changed from IEnumerable to a concrete/read-only collection.
    private static readonly PropertyInfo allEntries = typeof(MerchantInventory).GetProperty("AllEntries")
        ?? throw new MissingMemberException("MerchantInventory.AllEntries");
    public static void Capture(MerchantInventory inventory)
    {
        var offers = history.GetOrCreateValue(inventory);
        foreach (var entry in ((IEnumerable<MerchantEntry>)allEntries.GetValue(inventory)!).Where(e => e.IsStocked))
        {
            var kind = entry switch { MerchantCardEntry => PingKind.ShopCard, MerchantPotionEntry => PingKind.ShopPotion, MerchantRelicEntry => PingKind.ShopRelic, MerchantCardRemovalEntry => PingKind.ShopRemoval, _ => (PingKind)0 };
            var item = entry switch { MerchantCardEntry c => (AbstractModel?)c.CreationResult?.Card, MerchantPotionEntry p => p.Model, MerchantRelicEntry r => r.Model, _ => null };
            if (kind == 0 || (item == null && kind != PingKind.ShopRemoval)) continue;
            TextPart name = item switch
            {
                CardModel card => CardMessagePreview.Name(card),
                PotionModel potion => PotionMessagePreview.Name(potion),
                RelicModel relic => RelicMessagePreview.Name(relic),
                _ => new(LocalText.Get("name.removal"), PingText.Yellow)
            };
            offers[(kind,item == null ? 0 : PingTargets.ModelKey(item))] = LocalText.Message("ping.Shop",
                ("name", name), ("price", new(entry.Cost.ToString(), PingText.Yellow)));
        }
    }
    public static PingText? Find(ulong player, PingKind kind, ulong model)
    {
        if (PingTargets.Run?.CurrentRoom is not MerchantRoom room) return null;
        var inventory = Inventories(room).FirstOrDefault(i => i.Player.NetId == player);
        if (inventory == null) return null;
        Capture(inventory);
        return history.GetOrCreateValue(inventory).GetValueOrDefault((kind,model));
    }
    private static void CaptureBeforePurchase(MerchantInventory? inventory)
    {
        if (inventory != null) Capture(inventory);
        else if (PingTargets.Run?.CurrentRoom is MerchantRoom room)
            foreach (var current in Inventories(room)) Capture(current);
    }
    private static readonly PropertyInfo? legacyInventories = typeof(MerchantRoom).GetProperty("Inventories");
    private static readonly PropertyInfo? merchantSynchronizer = typeof(MegaCrit.Sts2.Core.Runs.RunManager).GetProperty("MerchantSynchronizer");
    private static readonly MethodInfo? getInventoryFor = merchantSynchronizer?.PropertyType.GetMethod("GetInventoryFor");
    private static IEnumerable<MerchantInventory> Inventories(MerchantRoom room)
    {
        if (legacyInventories != null) return (IEnumerable<MerchantInventory>)legacyInventories.GetValue(room)!;
        var synchronizer = merchantSynchronizer?.GetValue(MegaCrit.Sts2.Core.Runs.RunManager.Instance);
        if (synchronizer == null || getInventoryFor == null) throw new MissingMemberException("MerchantSynchronizer.GetInventoryFor");
        return PingTargets.Run!.Players.Select(player => (MerchantInventory)getInventoryFor.Invoke(synchronizer, [player])!);
    }
    [HarmonyPatch(typeof(MerchantInventory), nameof(MerchantInventory.CreateForNormalMerchant))]
    private static class Created { private static void Postfix(MerchantInventory __result) => Capture(__result); }
    [HarmonyPatch]
    private static class BeforePurchase
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            // Newer builds unify normal purchases and removal in the unsynchronized entry method.
            var modern = AccessTools.DeclaredMethod(typeof(MerchantEntry), "OnTryPurchaseUnsynchronized");
            if (modern != null) return [modern];
            return new[] { typeof(MerchantEntry), typeof(MerchantCardRemovalEntry) }
                .Select(t => (MethodBase)(AccessTools.DeclaredMethod(t, "OnTryPurchaseWrapper")
                    ?? throw new MissingMethodException(t.FullName, "OnTryPurchaseWrapper"))).ToArray();
        }
        private static void Prefix(MerchantInventory? inventory) => CaptureBeforePurchase(inventory);
    }
}
