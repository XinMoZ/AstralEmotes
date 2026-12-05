using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
namespace AstralEmotes;

public static class CardMessagePreview
{
    // The resolved local card preserves upgrades; no extra network payload or name lookup.
    public static TextPart Name(CardModel card) => new(card.Title, card.Pool.DeckEntryCardColor, (owner, show) =>
    {
        NHoverTipSet.Remove(owner);
        if (show)
        {
            var tip = NHoverTipSet.CreateAndShow(owner, new CardHoverTip(card), HoverTipAlignment.Left);
            if (tip != null) PreviewLayer.Raise(tip);
            tip?.SetFollowOwner();
        }
    });
}
