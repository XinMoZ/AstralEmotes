using MegaCrit.Sts2.Core.Rewards;
namespace AstralEmotes;

// Sharing an offer is informational: receiving it does not require the offer to remain unclaimed.
public static class RewardTargets
{
    private sealed record Offer(ulong Context, ulong Player, PingKind Kind, ulong Model, Reward Reward);
    private static readonly List<Offer> offers = [];
    public static void Track(RewardsSet set)
    {
        offers.RemoveAll(x => x.Context != PingTargets.Context);
        foreach (var reward in Expand(set.Rewards))
        {
            var kind = reward switch { PotionReward => PingKind.RewardPotion, RelicReward => PingKind.RewardRelic, CardRemovalReward => PingKind.RewardRemoval, _ => (PingKind)0 };
            ulong model = reward switch { PotionReward { Potion: { } p } => PingTargets.ModelKey(p), RelicReward { Relic: { } r } => PingTargets.ModelKey(r), _ => 0 };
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
