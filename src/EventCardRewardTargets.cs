using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
namespace AstralEmotes;

// This command runs on every peer, before the local-only selection window opens.
// Its reward-specific API excludes deck removal, upgrade and transform selections.
[HarmonyPatch(typeof(CardSelectCmd), nameof(CardSelectCmd.FromSimpleGridForRewards))]
public static class EventCardRewardTargets
{
    private static void Prefix(List<CardCreationResult> cards, Player player) =>
        CombatRewardTargets.TrackEvent(player.NetId, cards.Select(x => x.Card));
}
