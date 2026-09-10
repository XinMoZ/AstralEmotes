using Godot;
using MegaCrit.Sts2.Core.Nodes.Rewards;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Map;
namespace AstralEmotes;

public static class PingTargets
{
    public static RunState? Run => RunManager.Instance.IsInProgress && !RunManager.Instance.IsCleaningUp ? RunManager.Instance.DebugOnlyGetState() : null;
    public static ulong Local => SessionContext.Service?.NetId ?? 0;
    public static ulong Context => Run is { } r ? PingSignal.Hash($"{r.CurrentActIndex}:{r.TotalFloor}:{r.RunLocation}") : 0;
    public static ulong ModelKey(AbstractModel model) => PingSignal.Hash(model is CardModel c ? $"{c.Id}:{c.CurrentUpgradeLevel}" : model.Id.ToString());
    public static IEnumerable<Node> Walk(Node node)
    {
        yield return node;
        foreach (var child in node.GetChildren()) foreach (var descendant in Walk(child)) yield return descendant;
    }
    public static PingSignal[] At(Control? hovered)
    {
        if (Run is not { } run || hovered == null) return [];
        var ancestors = new List<Node>();
        for (Node? n = hovered; n != null; n = n.GetParent()) ancestors.Add(n);
        if (ancestors.OfType<NRewardButton>().FirstOrDefault() is { Reward: { } reward })
        {
            var kind = reward switch { PotionReward => PingKind.RewardPotion, RelicReward => PingKind.RewardRelic, CardRemovalReward => PingKind.RewardRemoval, _ => (PingKind)0 };
            ulong model = reward switch { PotionReward { Potion: { } p } => ModelKey(p), RelicReward { Relic: { } r } => ModelKey(r), _ => 0 };
            return kind != 0 && RewardTargets.Find(Local, kind, model, reward) != null ? One(kind, model) : [];
        }
        // The original NPower hover control defines the hit area (including its enlarged icon).
        if (ancestors.OfType<NPower>().FirstOrDefault()?.Model is { } power)
        {
            if (power.Owner.IsMonster && power.Owner.CombatId is { } powerOwner)
                return Many([PingKind.EnemyPower], powerOwner, ModelKey(power));
            if (ReferenceEquals(power.Owner, run.GetPlayer(Local)?.Creature)) return One(PingKind.SelfPower, ModelKey(power));
            return [];
        }
        // Shop slots must win over their child card/relic images.
        if (ancestors.OfType<NMerchantSlot>().FirstOrDefault() is { } slot)
        {
            return slot.Entry switch
            {
                MerchantCardRemovalEntry removal when removal.IsStocked => One(PingKind.ShopRemoval, 0),
                MerchantCardEntry c when c.IsStocked && c.CreationResult?.Card is { } card => One(PingKind.ShopCard, ModelKey(card)),
                MerchantPotionEntry p when p.Model != null => One(PingKind.ShopPotion, ModelKey(p.Model)),
                MerchantRelicEntry r when r.Model != null => One(PingKind.ShopRelic, ModelKey(r.Model)),
                _ => []
            };
        }
        foreach (Node ancestor in ancestors)
        {
            Node n = ancestor switch
            {
                NCardHolder { CardNode: { } cardNode } => cardNode,
                NPotionHolder { Potion: { } potionNode } => potionNode,
                NRelicInventoryHolder holder => holder.Relic,
                NRelicBasicHolder holder => holder.Relic,
                NTreasureRoomRelicHolder holder => holder.Relic,
                _ => ancestor
            };
            if (n is NMapPoint map) return Many(new[] { PingKind.MapCaution, PingKind.MapLike, PingKind.MapMove, PingKind.MapFight }, MapKey(map.Point.coord));
            if (n is NMultiplayerPlayerState player && Contains(player.Hitbox, hovered.GetGlobalMousePosition()))
                return Many(new[] { PingKind.Heal, PingKind.Cards, PingKind.Energy }, player.Player.NetId);
            if (n is NCreature creature && creature.Entity.IsMonster && creature.Entity.CombatId is { } id)
                return Many(new[] { PingKind.EnemyCaution, PingKind.EnemySolve, PingKind.EnemyFocus }, id, ModelKey(creature.Entity.Monster!));
            if (n is NEventOptionButton option) return One(PingKind.EventOption, PingSignal.Hash(option.Option.TextKey));
            if (n is NCard { Model: { } card })
            {
                if (card.IsMutable && card.Owner != null && card.Owner.NetId != Local) return [];
                var me = run.GetPlayer(Local);
                if (ancestors.OfType<NCardRewardSelectionScreen>().Any())
                    return CombatRewardTargets.Find(Local, ModelKey(card), card) != null ? One(PingKind.RewardCard, ModelKey(card)) : [];
                if (ancestors.OfType<NCardPileScreen>().FirstOrDefault() is { } pileScreen)
                {
                    var kind = pileScreen.Pile.Type switch
                    {
                        MegaCrit.Sts2.Core.Entities.Cards.PileType.Draw => PingKind.DrawCard,
                        MegaCrit.Sts2.Core.Entities.Cards.PileType.Discard => PingKind.DiscardCard,
                        MegaCrit.Sts2.Core.Entities.Cards.PileType.Exhaust => PingKind.ExhaustCard,
                        _ => (PingKind)0
                    };
                    return kind != 0 ? One(kind, ModelKey(card)) : [];
                }
                if (me?.Deck.Cards.Any(c => ModelKey(c) == ModelKey(card)) == true && (ancestors.Any(a => a.GetType().Name == "NDeckViewScreen") || card.Pile?.Type == MegaCrit.Sts2.Core.Entities.Cards.PileType.Deck)) return One(PingKind.DeckCard, ModelKey(card));
                if (ancestors.Any(a => a is NHandCardHolder) && me?.PlayerCombatState?.Hand.Cards.Any(c => ModelKey(c) == ModelKey(card)) == true) return One(PingKind.HandCard, ModelKey(card));
            }
            if (n is NPotion { Model: { } potion }) return One(PingKind.Potion, ModelKey(potion));
            if (n is NRelic { Model: { } relic }) return One(run.CurrentRoom is TreasureRoom && RunManager.Instance.TreasureRoomRelicSynchronizer.CurrentRelics?.Contains(relic) == true ? PingKind.TreasureRelic : PingKind.Relic, ModelKey(relic));
            var direct = n.GetType().Name switch
            {
                "NTopBarGold" => PingKind.Gold, "NDrawPileButton" => PingKind.Draw,
                "NDiscardPileButton" => PingKind.Discard, "NExhaustPileButton" => PingKind.Exhaust,
                _ => (PingKind)0
            };
            if (direct != 0) return One(direct, 0);
            if (n.GetType().Name is "NTopBarPortrait" or "NTopBarHp") return Many(new[] { PingKind.Heal, PingKind.Cards, PingKind.Energy }, Local);
        }
        return [];
    }
    private static bool Contains(Control c, Vector2 point) => c.IsVisibleInTree() && c.GetGlobalRect().HasPoint(point);
    private static PingSignal[] One(PingKind kind, ulong model) => [new(kind, Local, Context, model)];
    private static PingSignal[] Many(IEnumerable<PingKind> kinds, ulong target, ulong model = 0) => kinds.Select(k => new PingSignal(k, target, Context, model)).ToArray();
    public static ulong MapKey(MapCoord coord) => (uint)coord.col | ((ulong)(uint)coord.row << 32);
    public static MapCoord MapCoord(ulong key) => new(unchecked((int)(uint)key), unchecked((int)(uint)(key >> 32)));
    public static void SendMapEffect(PingSignal ping) => RunManager.Instance.FlavorSynchronizer.SendMapPing(MapCoord(ping.Target));
    public static string? Resolve(ulong sender, PingSignal ping) => Describe(sender, ping)?.Plain;
    public static PingText? Describe(ulong sender, PingSignal ping)
    {
        if (Run is not { } run || ping.Context != Context || run.GetPlayer(sender) is not { } player) return null;
        var combat = player.Creature.CombatState;
        var pcs = player.PlayerCombatState;
        if (ping.Kind is >= PingKind.EnemyCaution and <= PingKind.EnemyFocus)
        {
            var enemy = combat?.Enemies.FirstOrDefault(e => e.CombatId == ping.Target && e.IsAlive && e.Monster != null && ModelKey(e.Monster) == ping.Model);
            if (enemy == null) return null;
            // CombatId is assigned monotonically by the game and remains stable across clients.
            string target = combat!.Enemies.Count(e => e.IsAlive) <= 1 ? enemy.Name : $"{enemy.Name}{enemy.CombatId}";
            return new(ping.Kind switch { PingKind.EnemyCaution => "小心", PingKind.EnemySolve => "我来解决", _ => "集火" }, target, "", Colors.Red);
        }
        if (ping.Kind is >= PingKind.MapCaution and <= PingKind.MapFight)
        {
            if (ping.Model != 0 || !run.Map.HasPoint(MapCoord(ping.Target))) return null;
            string action = ping.Kind switch { PingKind.MapCaution => "小心", PingKind.MapLike => "赞", PingKind.MapMove => "移动到这里", _ => "战" };
            string place = run.Map.GetPoint(MapCoord(ping.Target))!.PointType switch
            {
                MapPointType.Treasure => "宝箱", MapPointType.Unknown => "问号", MapPointType.Shop => "商店",
                MapPointType.RestSite => "篝火", MapPointType.Monster => "敌人", MapPointType.Elite => "精英",
                MapPointType.Boss => "首领", MapPointType.Ancient => "先古之民", _ => "地点"
            };
            return new(action + "（", place, "）");
        }
        if (ping.Kind is PingKind.Heal or PingKind.Cards or PingKind.Energy)
        {
            if (ping.Model != 0 || run.GetPlayer(ping.Target) is not { } target) return null;
            if (sender == ping.Target) return ping.Kind switch { PingKind.Heal => "请求治疗", PingKind.Cards => "请求给牌", _ => "请求能量" };
            string name = PlatformUtil.GetPlayerNameRaw(SessionContext.Service!.Platform, target.NetId);
            if (ping.Kind == PingKind.Heal) return new("准备治疗", name, "", target.Character.MapDrawingColor);
            if (target.PlayerCombatState is not { } targetState) return null;
            string count = ping.Kind == PingKind.Cards ? targetState.Hand.Cards.Count.ToString() : targetState.Energy.ToString();
            return new PingText("") { Parts = [new(name, target.Character.MapDrawingColor), new("有"), new(count, PingText.Yellow), new(ping.Kind == PingKind.Cards ? "手牌" : "能量")] };
        }
        if (ping.Kind is PingKind.SelfPower or PingKind.EnemyPower)
        {
            var owner = ping.Kind == PingKind.SelfPower ? (ping.Target == sender ? player.Creature : null) : combat?.Enemies.FirstOrDefault(e => e.IsAlive && e.CombatId == ping.Target);
            var power = owner?.Powers.FirstOrDefault(p => ModelKey(p) == ping.Model);
            if (owner == null || power == null) return null;
            string amount = power.StackType == PowerStackType.Counter ? $"{power.DisplayAmount}层" : "";
            string ownerName = owner.IsMonster ? (combat!.Enemies.Count(e => e.IsAlive) <= 1 ? owner.Name : $"{owner.Name}{owner.CombatId}") : "我";
            return new PingText("") { Parts = [new(ownerName, owner.IsMonster ? Colors.Red : null), new("有"), new(amount + power.Title.GetFormattedText(), PingText.Yellow)] };
        }
        if (ping.Target != sender) return null;
        AbstractModel? model = null;
        string prefix = "我有";
        switch (ping.Kind)
        {
            case PingKind.Gold: return ping.Model == 0 ? new("我有", player.Gold.ToString(), "金币") : null;
            case PingKind.Draw: return ping.Model == 0 && pcs != null ? new("抽牌堆中有", pcs.DrawPile.Cards.Count.ToString(), "张牌") : null;
            case PingKind.Discard: return ping.Model == 0 && pcs != null ? new("弃牌堆中有", pcs.DiscardPile.Cards.Count.ToString(), "张牌") : null;
            case PingKind.Exhaust: return ping.Model == 0 && pcs != null ? new("消耗堆中有", pcs.ExhaustPile.Cards.Count.ToString(), "张牌") : null;
            case PingKind.DrawCard: model = pcs?.DrawPile.Cards.FirstOrDefault(c => ModelKey(c) == ping.Model); prefix = "抽牌堆中有"; break;
            case PingKind.DiscardCard: model = pcs?.DiscardPile.Cards.FirstOrDefault(c => ModelKey(c) == ping.Model); prefix = "弃牌堆中有"; break;
            case PingKind.ExhaustCard: model = pcs?.ExhaustPile.Cards.FirstOrDefault(c => ModelKey(c) == ping.Model); prefix = "消耗堆中有"; break;
            case PingKind.RewardCard: model = CombatRewardTargets.Find(sender, ping.Model); prefix = "卡牌奖励中有"; break;
            case PingKind.RewardPotion: case PingKind.RewardRelic: case PingKind.RewardRemoval:
                var reward = RewardTargets.Find(sender, ping.Kind, ping.Model);
                if (reward is CardRemovalReward) return new("奖励中有", "删除卡牌");
                model = reward switch { PotionReward p => p.Potion, RelicReward r => r.Relic, _ => null }; prefix = "奖励中有"; break;
            case PingKind.ShopRemoval:
                if (ping.Model != 0 || run.CurrentRoom is not MerchantRoom merchant) return null;
                var removal = merchant.Inventories.FirstOrDefault(i => i.Player.NetId == sender)?.CardRemovalEntry;
                return removal is { IsStocked: true } ? new PingText("") { Parts = [new("售卖"), new("删除卡牌", PingText.Yellow), new("（"), new($"{removal.Cost}金币", PingText.Yellow), new("）")] } : null;
            case PingKind.HandCard: model = pcs?.Hand.Cards.FirstOrDefault(c => ModelKey(c) == ping.Model); break;
            case PingKind.DeckCard: model = player.Deck.Cards.FirstOrDefault(c => ModelKey(c) == ping.Model); prefix = "牌组中有"; break;
            case PingKind.Potion: model = player.Potions.FirstOrDefault(c => ModelKey(c) == ping.Model); break;
            case PingKind.Relic: model = player.Relics.FirstOrDefault(c => ModelKey(c) == ping.Model); break;
            case PingKind.EventOption:
                if (run.CurrentRoom is not EventRoom) return null;
                var option = RunManager.Instance.EventSynchronizer.GetEventForPlayer(player).CurrentOptions.FirstOrDefault(o => PingSignal.Hash(o.TextKey) == ping.Model);
                return option == null ? null : new("注意“", option.Title.GetFormattedText(), "”");
            case PingKind.TreasureRelic:
                if (run.CurrentRoom is not TreasureRoom) return null;
                model = RunManager.Instance.TreasureRoomRelicSynchronizer.CurrentRelics?.FirstOrDefault(r => ModelKey(r) == ping.Model); prefix = "注意"; break;
            case PingKind.ShopCard: case PingKind.ShopPotion: case PingKind.ShopRelic:
                if (run.CurrentRoom is not MerchantRoom shop) return null;
                var inventory = shop.Inventories.FirstOrDefault(i => i.Player.NetId == sender);
                if (inventory == null) return null;
                IEnumerable<MerchantEntry> entries = ping.Kind switch
                {
                    PingKind.ShopCard => inventory.CardEntries,
                    PingKind.ShopPotion => inventory.PotionEntries,
                    _ => inventory.RelicEntries
                };
                foreach (var entry in entries.Where(e => e.IsStocked))
                {
                    var item = entry switch { MerchantCardEntry c => (AbstractModel?)c.CreationResult?.Card, MerchantPotionEntry p => p.Model, MerchantRelicEntry r => r.Model, _ => null };
                    if (item == null || ModelKey(item) != ping.Model) continue;
                    string title = item switch { CardModel c => c.Title, PotionModel p => p.Title.GetFormattedText(), RelicModel r => r.Title.GetFormattedText(), _ => "" };
                    return new PingText("") { Parts = [new("售卖"), new(title, item is CardModel card ? card.Pool.DeckEntryCardColor : PingText.Yellow), new("（"), new($"{entry.Cost}金币", PingText.Yellow), new("）")] };
                }
                return null;
        }
        return model switch { CardModel c => new(prefix, c.Title, "", c.Pool.DeckEntryCardColor), PotionModel p => new(prefix, p.Title.GetFormattedText()), RelicModel r => new(prefix, r.Title.GetFormattedText()), _ => null };
    }
}
