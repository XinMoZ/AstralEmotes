using HarmonyLib;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Multiplayer.Game;
namespace AstralEmotes;

// Only sets associated with a completed combat, never generic card-selection screens.
[HarmonyPatch(typeof(RewardsSetSynchronizer), nameof(RewardsSetSynchronizer.BeginRewardsSet))]
public static class CombatRewardTargets
{
    private static readonly List<WeakReference<RewardsSet>> sets = [];
    private static void Postfix(RewardsSet set)
    {
        RewardTargets.Track(set);
        sets.RemoveAll(x => !x.TryGetTarget(out var s) || !ReferenceEquals(s.Room, PingTargets.Run?.CurrentRoom));
        if (set.Room is CombatRoom) sets.Add(new(set));
    }
    public static CardModel? Find(ulong player, ulong model, CardModel? exact = null)
    {
        foreach (var reference in sets)
            if (reference.TryGetTarget(out var set) && set.Player.NetId == player && set.Room is CombatRoom && ReferenceEquals(set.Room, PingTargets.Run?.CurrentRoom) && !RunManager.Instance.RewardsSetSynchronizer.IsRewardsSetCompleted(set))
                foreach (var reward in set.Rewards.OfType<CardReward>().Where(r => r.IsPopulated && !r.SuccessfullySelected))
                    if (reward.Cards.FirstOrDefault(c => PingTargets.ModelKey(c) == model && (exact == null || ReferenceEquals(exact, c))) is { } card) return card;
        return null;
    }
}
