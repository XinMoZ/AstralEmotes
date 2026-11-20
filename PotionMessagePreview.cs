using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.HoverTips;

namespace AstralEmotes;

public static class PotionMessagePreview
{
    public static TextPart Name(PotionModel potion) => Name(potion, 1);
    internal static TextPart Name(PotionModel potion, int count) => new(ItemQuantity.Title(potion.Title.GetFormattedText(), count), PingText.Yellow, (owner, show) =>
    {
        NHoverTipSet.Remove(owner);
        if (!show) return;

        var primary = new HoverTip(potion.Title, potion.HoverTip.Description, potion.Image);
        primary.SetCanonicalModel(potion.CanonicalInstance);
        var tips = new IHoverTip[] { primary }.Concat(potion.ExtraHoverTips);
        var popup = NHoverTipSet.CreateAndShow(owner, tips, HoverTipAlignment.Left);
        if (popup == null) return;
        PreviewLayer.Raise(popup);
        popup.SetFollowOwner();
    });
}
