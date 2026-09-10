using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Models;
using System.Reflection;
namespace AstralEmotes;

// Sharing an offer is informational: receiving it does not require the offer to remain unclaimed.
public static class RewardTargets
{
    private sealed record Offer(ulong Context, ulong Player, PingKind Kind, ulong Model, Reward Reward);
    private static readonly List<Offer> offers = [];
    private static readonly FieldInfo? specialCard = typeof(SpecialCardReward).GetField("_card", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? specialSource = typeof(SpecialCardReward).GetField("_customDescriptionEncounterSourceId", BindingFlags.NonPublic | BindingFlags.Instance);
    public static CardModel? StolenCard(Reward reward) => reward is SpecialCardReward &&
        specialSource?.GetValue(reward) is ModelId source && source.Entry == "THIEVING_HOPPER_WEAK"
        ? specialCard?.GetValue(reward) as CardModel : null;
    public static (PingKind Kind, ulong Model) Identify(Reward reward) => reward switch
    {
        PotionReward { Potion: { } p } => (PingKind.RewardPotion, PingTargets.ModelKey(p)),
        RelicReward { Relic: { } r } => (PingKind.RewardRelic, PingTargets.ModelKey(r)),
        CardRemovalReward => (PingKind.RewardRemoval, 0),
        GoldReward g when g.Amount >= 0 => (PingKind.RewardGold, (ulong)g.Amount),
        CardReward => (PingKind.RewardCardOffer, 0),
        SpecialCardReward s when StolenCard(s) is { } c => (PingKind.RewardStolenCard, PingTargets.ModelKey(c)),
        _ => (0, 0)
    };
    public static void Track(RewardsSet set)
    {
        offers.RemoveAll(x => x.Context != PingTargets.Context);
        foreach (var reward in Expand(set.Rewards))
        {
            var (kind, model) = Identify(reward);
            if (kind != 0) offers.Add(new(PingTargets.Context, set.Player.NetId, kind, model, reward));
        }
    }
    private static IEnumerable<Reward> Expand(IEnumerable<Reward> rewards)
    {
        foreach (var reward in rewards)
        {
            if (!reward.IsPopulated) continue;
            if (reward is LinkedRewardSet linked)
            {
                foreach (var child in Expand(linked.Rewards)) yield return child;
            }
            else yield return reward;
        }
    }
    public static Reward? Find(ulong player, PingKind kind, ulong model, Reward? exact = null)
    {
        offers.RemoveAll(x => x.Context != PingTargets.Context);
        return offers.LastOrDefault(x => x.Player == player && x.Kind == kind && x.Model == model &&
            (exact == null || (ReferenceEquals(exact,x.Reward) && !exact.SuccessfullySelected)))?.Reward;
    }
}
