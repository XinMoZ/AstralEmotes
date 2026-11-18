using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Multiplayer.Game;
namespace AstralEmotes;

[HarmonyPatch(typeof(RewardsSetSynchronizer), nameof(RewardsSetSynchronizer.BeginRewardsSet))]
public static class CombatRewardTargets
{
    private sealed record Offer(ulong Context, ulong Player, ulong Model, CardModel Card);
    private static readonly List<Offer> offers = [];
    private static void Prefix(RewardsSet set)
    {
        RewardTargets.Track(set);
        offers.RemoveAll(x => x.Context != PingTargets.Context);
        if (set.Room is not (CombatRoom or EventRoom)) return;
        ulong context = PingTargets.Context;
        foreach (var reward in set.Rewards.OfType<CardReward>())
        {
            void Capture()
            {
                if (context != PingTargets.Context) return;
                foreach (var card in reward.Cards)
                {
                    ulong model = PingTargets.ModelKey(card);
                    if (!offers.Any(x => x.Context == context && x.Player == set.Player.NetId && x.Model == model && ReferenceEquals(x.Card,card)))
                        offers.Add(new(context,set.Player.NetId,model,card));
                }
            }
            Capture(); reward.AfterGenerated += Capture;
        }
    }
    public static void TrackEvent(ulong player, IEnumerable<CardModel> cards)
    {
        if (PingTargets.Run?.CurrentRoom is not EventRoom) return;
        offers.RemoveAll(x => x.Context != PingTargets.Context);
        foreach (var card in cards)
        {
            if (!offers.Any(x => x.Context == PingTargets.Context && x.Player == player && ReferenceEquals(x.Card, card)))
                offers.Add(new(PingTargets.Context, player, PingTargets.ModelKey(card), card));
        }
    }
    public static CardModel? Find(ulong player, ulong model, CardModel? exact = null)
    {
        offers.RemoveAll(x => x.Context != PingTargets.Context);
        return offers.LastOrDefault(x => x.Player == player && x.Model == model && (exact == null || ReferenceEquals(exact,x.Card)))?.Card;
    }
}
