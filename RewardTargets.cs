using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
namespace AstralEmotes;

// Reward windows can also be opened by relics, with no room attached to the set.
public static class RewardTargets
{
    private static readonly List<(ulong Context, WeakReference<RewardsSet> Set)> sets = [];
    public static void Track(RewardsSet set)
    {
        sets.RemoveAll(x => x.Context != PingTargets.Context || !x.Set.TryGetTarget(out _));
        sets.Add((PingTargets.Context, new(set)));
    }
    private static IEnumerable<Reward> Expand(IEnumerable<Reward> rewards)
    {
        foreach (var reward in rewards)
        {
            if (!reward.IsPopulated || reward.SuccessfullySelected) continue;
            if (reward is LinkedRewardSet linked)
            {
                foreach (var child in Expand(linked.Rewards)) yield return child;
            }
            else yield return reward;
        }
    }
    public static Reward? Find(ulong player, PingKind kind, ulong model, Reward? exact = null)
    {
        foreach (var entry in sets)
        {
            if (entry.Context != PingTargets.Context || !entry.Set.TryGetTarget(out var set) || set.Player.NetId != player || RunManager.Instance.RewardsSetSynchronizer.IsRewardsSetCompleted(set)) continue;
            foreach (var reward in Expand(set.Rewards))
            {
                if (!reward.IsPopulated || reward.SuccessfullySelected || (exact != null && !ReferenceEquals(exact, reward))) continue;
                bool matches = (kind, reward) switch
                {
                    (PingKind.RewardPotion, PotionReward { Potion: { } p }) => PingTargets.ModelKey(p) == model,
                    (PingKind.RewardRelic, RelicReward { Relic: { } r }) => PingTargets.ModelKey(r) == model,
                    (PingKind.RewardRemoval, CardRemovalReward) => model == 0,
                    _ => false
                };
                if (matches) return reward;
            }
        }
        return null;
    }
}
