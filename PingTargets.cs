using Godot;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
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
using MegaCrit.Sts2.Core.Nodes.Orbs;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.sts2.Core.Nodes.TopBar;
namespace AstralEmotes;

public static class PingTargets
{
    public static RunState? Run => RunManager.Instance.IsInProgress && !RunManager.Instance.IsCleaningUp ? RunManager.Instance.DebugOnlyGetState() : null;
    public static ulong Local => SessionContext.Service?.NetId ?? 0;
    public static ulong Context => Run is { } r ? PingSignal.Hash($"{r.CurrentActIndex}:{r.TotalFloor}:{r.RunLocation}") : 0;
    public static ulong ModelKey(AbstractModel model) => PingSignal.Hash(model is CardModel c ? $"{c.Id}:{c.CurrentUpgradeLevel}" : model.Id.ToString());
    private static ulong? HandKey(CardModel card) => card.IsMutable && NetCombatCardDb.Instance.TryGetCardId(card, out var id) ? PingSignal.Hash($"hand:{id}:{ModelKey(card)}") : null;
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
            var (kind, model) = RewardTargets.Identify(reward);
            return kind != 0 && RewardTargets.Find(Local, kind, model, reward) != null ? One(kind, model) : [];
        }
        if (ancestors.OfType<NOrb>().FirstOrDefault()?.Model is { } orb)
            return Many([PingKind.Orb], orb.Owner.NetId, ModelKey(orb));
        if (ancestors.OfType<NRestSiteButton>().FirstOrDefault() is { } rest)
            return One(PingKind.RestOption, PingSignal.Hash(rest.Option.OptionId));
        if (ancestors.OfType<NTopBarBossIcon>().FirstOrDefault() is { } bossIcon)
        {
            bool second = bossIcon.Get("ShouldOnlyShowSecondBossIcon").AsBool();
            var secondIcon = bossIcon.Get("_secondBossIcon").AsGodotObject() as Control;
            if (secondIcon != null && Contains(secondIcon, hovered.GetGlobalMousePosition())) second = true;
            var boss = second ? run.Act.SecondBossEncounter : run.Act.BossEncounter;
            return boss == null ? [] : One(PingKind.Boss, ModelKey(boss));
        }
        // The original NPower hover control defines the hit area (including its enlarged icon).
        if (ancestors.OfType<NPower>().FirstOrDefault()?.Model is { } power)
        {
            if (power.Owner.IsEnemy && power.Owner.CombatId is { } powerOwner)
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
            if (n is NCreature { Entity.Player: { } spritePlayer })
                return Many([PingKind.Heal, PingKind.Cards, PingKind.Energy], spritePlayer.NetId);
            if (n is NCreature creature && creature.Entity.IsMonster && creature.Entity.CombatId is { } id)
                return Many(creature.Entity.IsEnemy ? [PingKind.EnemyCaution, PingKind.EnemySolve, PingKind.EnemyFocus] : [PingKind.Ally], id, ModelKey(creature.Entity.Monster!));
            if (n is NEventOptionButton option) return One(PingKind.EventOption, PingSignal.Hash(option.Option.TextKey));
            if (n is NCard { Model: { } card })
            {
                if (card.IsMutable && card.Owner != null && card.Owner.NetId != Local) return [];
                if (ancestors.Any(x => x is NChooseACardSelectionScreen or NCombatPileCardSelectScreen or NHandCardHolder)
                    && PotionCardTargets.At(Local, card) is { } potionPing) return [potionPing];
                var me = run.GetPlayer(Local);
                if (ancestors.Any(x => x is NCardRewardSelectionScreen or NSimpleCardSelectScreen))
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
                if (ancestors.Any(a => a is NHandCardHolder) && me?.PlayerCombatState?.Hand.Cards.Contains(card) == true && HandKey(card) is { } handKey) return One(PingKind.HandCardInstance, handKey);
            }
            if (n is NPotion { Model: { } potion }) return One(PingKind.Potion, ModelKey(potion));
            if (n is NRelic { Model: { } relic }) return One(run.CurrentRoom is TreasureRoom && RunManager.Instance.TreasureRoomRelicSynchronizer.CurrentRelics?.Contains(relic) == true ? PingKind.TreasureRelic : PingKind.Relic, ModelKey(relic));
            var direct = n.GetType().Name switch
            {
                "NTopBarGold" => PingKind.Gold, "NEnergyCounter" => PingKind.SelfEnergy, "NDrawPileButton" => PingKind.Draw,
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
    private static TextPart Named(string text, Color? color = null) => new(text, color ?? PingText.Yellow);
    private static PingText DescribeCardGroup(CardModel selected, IEnumerable<CardModel> pile, string template)
    {
        var sameModelLevels = pile.Where(c => c.Id == selected.Id).Select(c => c.CurrentUpgradeLevel);
        string title = CardGroupName.Format(selected.Title, selected.CurrentUpgradeLevel, sameModelLevels);
        // Change only displayed text. The hover callback still captures the selected card.
        return LocalText.Message(template, ("name", CardMessagePreview.Name(selected) with { Text = title }));
    }
    private static string PlayerName(Player player) => PlatformUtil.GetPlayerNameRaw(SessionContext.Service!.Platform, player.NetId);
    public static PingText? Describe(ulong sender, PingSignal ping)
    {
        if (Run is not { } run || ping.Context != Context || run.GetPlayer(sender) is not { } player) return null;
        var combat = player.Creature.CombatState;
        var pcs = player.PlayerCombatState;
        if (ping.Kind is >= PingKind.EnemyCaution and <= PingKind.EnemyFocus || ping.Kind == PingKind.Ally)
        {
            var candidates = ping.Kind == PingKind.Ally ? combat?.Allies : combat?.Enemies;
            var creature = candidates?.FirstOrDefault(e => e.CombatId == ping.Target && e.IsAlive && e.Monster != null && ModelKey(e.Monster) == ping.Model);
            if (creature == null || creature.IsPlayer) return null;
            string name = creature.IsEnemy ? EnemyNames.Display(creature.Name, creature.CombatId!.Value, combat!.Enemies.Where(e => e.IsAlive && e.CombatId.HasValue).Select(e => (e.CombatId!.Value, e.Name))) : creature.Name;
            return LocalText.Message("ping." + ping.Kind, ("name", Named(name, creature.IsEnemy ? Colors.Red : null)));
        }
        if (ping.Kind == PingKind.Orb)
        {
            var target = run.GetPlayer(ping.Target);
            var orb = target?.PlayerCombatState?.OrbQueue.Orbs.FirstOrDefault(o => ModelKey(o) == ping.Model);
            return orb == null || target == null ? null : LocalText.Message(sender == ping.Target ? "ping.Orb.self" : "ping.Orb",
                ("name", Named(PlayerName(target), target.Character.MapDrawingColor)), ("orb", Named(orb.Title.GetFormattedText())));
        }
        if (ping.Kind is >= PingKind.MapCaution and <= PingKind.MapFight)
        {
            if (ping.Model != 0 || !run.Map.HasPoint(MapCoord(ping.Target))) return null;
            string key = "map." + run.Map.GetPoint(MapCoord(ping.Target))!.PointType;
            string place = LocalText.Get(key);
            if (place == key) place = LocalText.Get("map.default");
            return LocalText.Message("ping." + ping.Kind, ("name", Named(place)));
        }
        if (ping.Kind is PingKind.Heal or PingKind.Cards or PingKind.Energy)
        {
            if (ping.Model != 0 || run.GetPlayer(ping.Target) is not { } target) return null;
            if (sender == ping.Target) return LocalText.Message("ping." + ping.Kind + ".self");
            var name = Named(PlayerName(target), target.Character.MapDrawingColor);
            if (ping.Kind == PingKind.Heal) return LocalText.Message("ping.Heal", ("name", name));
            if (target.PlayerCombatState is not { } state) return null;
            string count = ping.Kind == PingKind.Cards ? state.Hand.Cards.Count.ToString() : state.Energy.ToString();
            return LocalText.Message("ping." + ping.Kind, ("name", name), ("count", Named(count)));
        }
        if (ping.Kind is PingKind.SelfPower or PingKind.EnemyPower)
        {
            var owner = ping.Kind == PingKind.SelfPower ? (ping.Target == sender ? player.Creature : null) : combat?.Enemies.FirstOrDefault(e => e.IsAlive && e.CombatId == ping.Target);
            var power = owner?.Powers.FirstOrDefault(p => ModelKey(p) == ping.Model);
            if (owner == null || power == null) return null;
            string name = owner.IsEnemy ? EnemyNames.Display(owner.Name, owner.CombatId!.Value, combat!.Enemies.Where(e => e.IsAlive && e.CombatId.HasValue).Select(e => (e.CombatId!.Value, e.Name))) : owner.Name;
            return LocalText.Message("ping." + ping.Kind + (power.StackType == PowerStackType.Counter ? ".stacked" : ""),
                ("name", Named(name, Colors.Red)), ("count", Named(power.DisplayAmount.ToString())), ("power", Named(power.Title.GetFormattedText())));
        }
        if (ping.Kind == PingKind.PotionCard) return PotionCardTargets.Describe(sender, ping);
        if (ping.Target != sender) return null;
        AbstractModel? model = null;
        string template = "ping.Owned";
        switch (ping.Kind)
        {
            case PingKind.Gold: return ping.Model == 0 ? LocalText.Message("ping.Gold", ("count", Named(player.Gold.ToString()))) : null;
            case PingKind.SelfEnergy: return ping.Model == 0 && pcs != null ? LocalText.Message("ping.SelfEnergy", ("count", Named(pcs.Energy.ToString()))) : null;
            case PingKind.Draw: case PingKind.Discard: case PingKind.Exhaust:
                if (ping.Model != 0 || pcs == null) return null;
                var pile = ping.Kind == PingKind.Draw ? pcs.DrawPile : ping.Kind == PingKind.Discard ? pcs.DiscardPile : pcs.ExhaustPile;
                return LocalText.Message("ping." + ping.Kind, ("count", Named(pile.Cards.Count.ToString())));
            case PingKind.DrawCard: model = pcs?.DrawPile.Cards.FirstOrDefault(c => ModelKey(c) == ping.Model); template = "ping.DrawCard"; break;
            case PingKind.DiscardCard: model = pcs?.DiscardPile.Cards.FirstOrDefault(c => ModelKey(c) == ping.Model); template = "ping.DiscardCard"; break;
            case PingKind.ExhaustCard: model = pcs?.ExhaustPile.Cards.FirstOrDefault(c => ModelKey(c) == ping.Model); template = "ping.ExhaustCard"; break;
            case PingKind.RewardCard: model = CombatRewardTargets.Find(sender, ping.Model); template = "ping.RewardCard"; break;
            case PingKind.RewardPotion: case PingKind.RewardRelic: case PingKind.RewardRemoval:
            case PingKind.RewardGold: case PingKind.RewardCardOffer: case PingKind.RewardStolenCard:
                var reward = RewardTargets.Find(sender, ping.Kind, ping.Model);
                if (reward is CardRemovalReward) return LocalText.Message("ping.Reward", ("name", Named(LocalText.Get("name.removal"))));
                if (reward is CardReward) return LocalText.Message("ping.Reward", ("name", Named(LocalText.Get("name.card_reward"))));
                if (reward is GoldReward gold) return LocalText.Message("ping.RewardGold", ("count", Named(gold.Amount.ToString())));
                model = reward switch { PotionReward p => p.Potion, RelicReward r => r.Relic, SpecialCardReward c => RewardTargets.StolenCard(c), _ => null };
                template = ping.Kind == PingKind.RewardStolenCard ? "ping.RewardStolenCard" : "ping.Reward"; break;
            case PingKind.HandCard:
            case PingKind.HandCardInstance:
                var held = pcs?.Hand.Cards.FirstOrDefault(c => ping.Kind == PingKind.HandCardInstance ? HandKey(c) == ping.Model : ModelKey(c) == ping.Model);
                if (held == null) return null;
                return DescribeCardGroup(held, pcs!.Hand.Cards, "ping.Owned");
            case PingKind.DeckCard: model = player.Deck.Cards.FirstOrDefault(c => ModelKey(c) == ping.Model); template = "ping.DeckCard"; break;
            case PingKind.Potion: model = player.Potions.FirstOrDefault(c => ModelKey(c) == ping.Model); break;
            case PingKind.Relic: model = player.Relics.FirstOrDefault(c => ModelKey(c) == ping.Model); break;
            case PingKind.EventOption:
                if (run.CurrentRoom is not EventRoom) return null;
                var ev = RunManager.Instance.EventSynchronizer.GetEventForPlayer(player);
                var option = ev.CurrentOptions.FirstOrDefault(o => PingSignal.Hash(o.TextKey) == ping.Model);
                if (option == null) return null;
                return LocalText.Message(ev is AncientEventModel ? "ping.AncientOption" : "ping.EventOption",
                    ("ancient", Named(ev.Title.GetFormattedText())), ("name", Named(option.Title.GetFormattedText())));
            case PingKind.RestOption:
                if (run.CurrentRoom is not RestSiteRoom) return null;
                var rest = RunManager.Instance.RestSiteSynchronizer.GetOptionsForPlayer(sender).FirstOrDefault(o => PingSignal.Hash(o.OptionId) == ping.Model);
                return rest == null ? null : LocalText.Message("ping.RestOption", ("name", Named(rest.Title.GetFormattedText())));
            case PingKind.Boss:
                var boss = new[] { run.Act.BossEncounter, run.Act.SecondBossEncounter }.FirstOrDefault(b => b != null && ModelKey(b) == ping.Model);
                return boss == null ? null : LocalText.Message("ping.Boss", ("name", Named(boss.Title.GetFormattedText(), Colors.Red)));
            case PingKind.TreasureRelic:
                if (run.CurrentRoom is not TreasureRoom) return null;
                model = RunManager.Instance.TreasureRoomRelicSynchronizer.CurrentRelics?.FirstOrDefault(r => ModelKey(r) == ping.Model); template = "ping.TreasureRelic"; break;
            case PingKind.ShopCard: case PingKind.ShopPotion: case PingKind.ShopRelic: case PingKind.ShopRemoval:
                return MerchantOfferTargets.Find(sender, ping.Kind, ping.Model);
        }
        if (model is CardModel groupedCard)
        {
            IEnumerable<CardModel>? pile = ping.Kind switch
            {
                PingKind.DeckCard => player.Deck.Cards,
                PingKind.DrawCard => pcs?.DrawPile.Cards,
                PingKind.DiscardCard => pcs?.DiscardPile.Cards,
                PingKind.ExhaustCard => pcs?.ExhaustPile.Cards,
                _ => null
            };
            if (pile != null) return DescribeCardGroup(groupedCard, pile, template);
        }
        TextPart? title = model switch { CardModel c => CardMessagePreview.Name(c), PotionModel p => PotionMessagePreview.Name(p, ping.Kind == PingKind.Potion ? ItemQuantity.Potions(player.Potions, p) : 1),
            RelicModel r => RelicMessagePreview.Name(r, ping.Kind == PingKind.Relic ? ItemQuantity.Relics(player.Relics, r) : 1), _ => null };
        return title == null ? null : LocalText.Message(template, ("name", title));
    }
}
