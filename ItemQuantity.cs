using MegaCrit.Sts2.Core.Models;

namespace AstralEmotes;

internal static class ItemQuantity
{
    internal static int Potions(IEnumerable<PotionModel> inventory, PotionModel selected)
    {
        int count = 0;
        foreach (var potion in inventory)
            if (potion.Id == selected.Id) count++;
        return count;
    }

    internal static int Relics(IReadOnlyList<RelicModel> inventory, RelicModel selected)
    {
        int count = 0;
        for (int i = 0; i < inventory.Count; i++)
        {
            var relic = inventory[i];
            if (relic.Id == selected.Id) count += relic.StackCount;
        }
        return count;
    }

    internal static string Title(string title, int count) => count > 1 ? $"{title}x{count}" : title;
}
