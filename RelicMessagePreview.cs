using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
namespace AstralEmotes;

public static class RelicMessagePreview
{
    public static TextPart Name(RelicModel relic) => Name(relic, relic.StackCount);
    internal static TextPart Name(RelicModel relic, int count) => new(ItemQuantity.Title(relic.Title.GetFormattedText(), count), PingText.Yellow, (owner, show) =>
    {
        NHoverTipSet.Remove(owner);
        if (!show) return;
        // Keep the native dynamic description (including used-up state) and keyword tips.
        var original = relic.HoverTip;
        var primary = new HoverTip(relic.Title, original.Description, relic.Icon);
        primary.SetCanonicalModel(relic.CanonicalInstance);
        var tips = new IHoverTip[] { primary }.Concat(relic.HoverTipsExcludingRelic);
        var popup = NHoverTipSet.CreateAndShow(owner, tips, HoverTipAlignment.Left);
        if (popup != null) PreviewLayer.Raise(popup);
        popup?.SetFollowOwner();
    });
}
