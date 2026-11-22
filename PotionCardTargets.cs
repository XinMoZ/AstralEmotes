using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;

namespace AstralEmotes;

internal static class PotionCardTargets
{
    private sealed record Selection(Task Completion, Dictionary<CardModel, PingSignal> Cards);
    private sealed class RoomOffers
    {
        public readonly Dictionary<ulong, Selection> Active = [];
        public readonly Dictionary<(ulong Player, PingSignal Ping), (PotionModel Potion, CardModel Card, string Template)> Seen = [];
    }
    private static readonly ConditionalWeakTable<AbstractRoom, RoomOffers> rooms = new();

    private static void Track(PotionModel potion, Player player, IEnumerable<CardModel> cards, Task completion, string template)
    {
        if (PingTargets.Run?.CurrentRoom is not { } room || completion.IsFaulted || completion.IsCanceled) return;
        var offers = rooms.GetOrCreateValue(room);
        var active = new Dictionary<CardModel, PingSignal>(ReferenceEqualityComparer.Instance);
        ulong context = PingTargets.Context;
        ulong potionId = PingTargets.ModelKey(potion);
        foreach (var card in cards)
        {
            var ping = new PingSignal(PingKind.PotionCard, potionId, context, PingTargets.ModelKey(card));
            active[card] = ping;
            offers.Seen[(player.NetId, ping)] = (potion, card, template);
        }
        offers.Active[player.NetId] = new(completion, active);
    }

    public static PingSignal? At(ulong player, CardModel card)
    {
        if (PingTargets.Run?.CurrentRoom is { } room && rooms.TryGetValue(room, out var offers)
            && offers.Active.TryGetValue(player, out var selection) && !selection.Completion.IsCompleted
            && selection.Cards.TryGetValue(card, out var ping)) return ping;
        return null;
    }

    public static PingText? Describe(ulong player, PingSignal ping)
    {
        if (PingTargets.Run?.CurrentRoom is not { } room || !rooms.TryGetValue(room, out var offers)
            || !offers.Seen.TryGetValue((player, ping), out var offer)) return null;
        return LocalText.Message(offer.Template, ("potion", PotionMessagePreview.Name(offer.Potion)),
            ("card", CardMessagePreview.Name(offer.Card)));
    }

    [HarmonyPatch(typeof(CardSelectCmd), nameof(CardSelectCmd.FromChooseACardScreen))]
    private static class GeneratedCards
    {
        private static void Postfix(PlayerChoiceContext context, IReadOnlyList<CardModel> cards, Player player, Task<CardModel?> __result)
        {
            if (context.LastInvolvedModel is PotionModel potion) Track(potion, player, cards, __result, "ping.PotionCard");
        }
    }

    [HarmonyPatch(typeof(CardSelectCmd), nameof(CardSelectCmd.FromCombatPile),
        [typeof(PlayerChoiceContext), typeof(CardPile), typeof(Player), typeof(CardSelectorPrefs)])]
    private static class PileCards
    {
        private static void Postfix(PlayerChoiceContext context, CardPile pile, Player player, Task<IEnumerable<CardModel>> __result)
        {
            if (context.LastInvolvedModel is PotionModel potion) Track(potion, player, pile.Cards, __result, "ping.PotionCardTarget");
        }
    }

    [HarmonyPatch(typeof(CardSelectCmd), nameof(CardSelectCmd.FromHand))]
    private static class HandCards
    {
        private static void Postfix(Player player, Func<CardModel, bool>? filter, AbstractModel source, Task<IEnumerable<CardModel>> __result)
        {
            if (source is PotionModel potion && player.PlayerCombatState?.Hand is { } hand)
                Track(potion, player, filter == null ? hand.Cards : hand.Cards.Where(filter), __result, "ping.PotionCardTarget");
        }
    }
}
