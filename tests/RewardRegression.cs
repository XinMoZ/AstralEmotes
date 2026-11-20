using AstralEmotes;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
namespace MegaCrit.Sts2.Core.Models
{
    public record AbstractModel(ulong Key);
    public record CardModel(ulong Key) : AbstractModel(Key);
    public record RelicModel(ulong Key, int StackCount = 1) : AbstractModel(Key) { public ulong Id => Key; }
    public record PotionModel(ulong Key) : AbstractModel(Key) { public ulong Id => Key; }
    public record ModelId(string Entry);
}
namespace MegaCrit.Sts2.Core.Runs
{
    public class RewardTestSynchronizer { public HashSet<RewardsSet> Completed = []; public bool IsRewardsSetCompleted(RewardsSet set) => Completed.Contains(set); }
}
namespace MegaCrit.Sts2.Core.Rewards
{
    public class Reward { public bool IsPopulated = true; public bool SuccessfullySelected; }
    public class PotionReward : Reward { public MegaCrit.Sts2.Core.Models.AbstractModel? Potion; }
    public class RelicReward : Reward { public MegaCrit.Sts2.Core.Models.AbstractModel? Relic; }
    public class CardRemovalReward : Reward { }
    public class GoldReward : Reward { public int Amount; }
    public class CardReward : Reward { public List<MegaCrit.Sts2.Core.Models.CardModel> Cards = []; public event Action? AfterGenerated; public void Generate() => AfterGenerated?.Invoke(); }
    public class SpecialCardReward(MegaCrit.Sts2.Core.Models.CardModel card, string source) : Reward
    {
        private readonly MegaCrit.Sts2.Core.Models.CardModel _card = card;
        private readonly MegaCrit.Sts2.Core.Models.ModelId _customDescriptionEncounterSourceId = new(source);
    }
    public class LinkedRewardSet : Reward { public List<Reward> Rewards = []; }
    public class RewardsSet { public object Room = new MegaCrit.Sts2.Core.Rooms.CombatRoom(); public Player Player = new() { NetId = 1 }; public List<Reward> Rewards = []; }
}
namespace AstralEmotes
{
    public static class PingTargets { public static ulong Context = 77; public static RewardTestRun Run = new(); public static ulong ModelKey(MegaCrit.Sts2.Core.Models.AbstractModel model) => model.Key; }
}
public static class RewardRegression
{
    public static void Run()
    {
        void Check(bool value) { if(!value) throw new Exception("reward provenance regression"); }
        var potion = new PotionReward { Potion = new(42) };
        var relic = new RelicReward { Relic = new(43) };
        var removal = new CardRemovalReward();
        var gold = new GoldReward { Amount = 23 };
        var cards = new CardReward();
        var stolen = new SpecialCardReward(new(44), "THIEVING_HOPPER_WEAK");
        var eventCard = new SpecialCardReward(new(45), "NONE");
        var linked = new LinkedRewardSet { Rewards = [relic] };
        var set = new RewardsSet { Rewards = [potion,linked,removal,gold,cards,stolen,eventCard] };
        RewardTargets.Track(set);
        Check(RewardTargets.Find(1,PingKind.RewardGold,23,gold)==gold);
        Check(RewardTargets.Find(1,PingKind.RewardGold,24)==null);
        Check(RewardTargets.Find(1,PingKind.RewardCardOffer,0,cards)==cards);
        Check(RewardTargets.Find(1,PingKind.RewardStolenCard,44,stolen)==stolen);
        Check(RewardTargets.Find(1,PingKind.RewardStolenCard,45)==null);
        Check(RewardTargets.StolenCard(eventCard)==null);
        foreach (var item in new Reward[] { gold,cards,stolen }) item.SuccessfullySelected = true;
        Check(RewardTargets.Find(1,PingKind.RewardGold,23)==gold);
        Check(RewardTargets.Find(1,PingKind.RewardCardOffer,0)==cards);
        Check(RewardTargets.Find(1,PingKind.RewardStolenCard,44)==stolen);
        Check(RewardTargets.Find(1,PingKind.RewardGold,23,gold)==null);
        Check(RewardTargets.Find(1,PingKind.RewardPotion,42,potion)==potion);
        Check(RewardTargets.Find(1,PingKind.RewardRelic,43,relic)==relic);
        Check(RewardTargets.Find(1,PingKind.RewardRemoval,0)==removal);
        Check(RewardTargets.Find(2,PingKind.RewardPotion,42)==null);
        Check(RewardTargets.Find(1,PingKind.RewardPotion,43)==null);
        Check(RewardTargets.Find(1,PingKind.RewardRemoval,1)==null);
        Check(RewardTargets.Find(1,PingKind.RewardPotion,42,new PotionReward { Potion=new(42) })==null);
        potion.SuccessfullySelected=true;
        Check(RewardTargets.Find(1,PingKind.RewardPotion,42)==potion);
        linked.SuccessfullySelected=true;
        linked.Rewards.Clear();
        Check(RewardTargets.Find(1,PingKind.RewardRelic,43)==relic);
        RunManager.Instance.RewardsSetSynchronizer.Completed.Add(set);
        Check(RewardTargets.Find(1,PingKind.RewardRemoval,0)==removal);
        RunManager.Instance.RewardsSetSynchronizer.Completed.Clear();
        PingTargets.Context++;
        Check(RewardTargets.Find(1,PingKind.RewardRemoval,0)==null);
        Console.WriteLine("PASS: rewards validate owner, type, model, exact UI instance, linked rewards, post-claim delivery, completed/removed rewards and room context");
    }
}

namespace HarmonyLib { [AttributeUsage(AttributeTargets.Class)] public class HarmonyPatch(Type type, string method) : Attribute { public Type Target = type; public string Method = method; } }
namespace MegaCrit.Sts2.Core.Rooms { public class CombatRoom { } public class EventRoom { } }
namespace MegaCrit.Sts2.Core.Multiplayer.Game { public class RewardsSetSynchronizer { public void BeginRewardsSet() { } } }
namespace AstralEmotes { public class RewardTestRun { public object CurrentRoom = new MegaCrit.Sts2.Core.Rooms.EventRoom(); } }
public static class EventRewardRegression
{
    public static void Run()
    {
        void Check(bool value) { if (!value) throw new Exception("event card provenance regression"); }
        var card = new MegaCrit.Sts2.Core.Models.CardModel(801);
        CombatRewardTargets.TrackEvent(1, [card]);
        Check(ReferenceEquals(CombatRewardTargets.Find(1, 801, card), card));
        Check(CombatRewardTargets.Find(2, 801) == null);
        Check(CombatRewardTargets.Find(1, 802) == null);
        Check(CombatRewardTargets.Find(1, 801, new(801)) == null);
        PingTargets.Run.CurrentRoom = new MegaCrit.Sts2.Core.Rooms.CombatRoom();
        CombatRewardTargets.TrackEvent(1, [new(802)]);
        Check(CombatRewardTargets.Find(1, 802) == null);
        PingTargets.Context++;
        Check(CombatRewardTargets.Find(1, 801) == null);
        PingTargets.Run.CurrentRoom = new MegaCrit.Sts2.Core.Rooms.EventRoom();
        var reward = new CardReward();
        var set = new RewardsSet { Room = PingTargets.Run.CurrentRoom, Rewards = [reward] };
        typeof(CombatRewardTargets).GetMethod("Prefix", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.Invoke(null, [set]);
        reward.Cards.Add(card); reward.Generate();
        Check(CombatRewardTargets.Find(1, 801, card) == card);
        reward.SuccessfullySelected = true;
        Check(CombatRewardTargets.Find(1, 801) == card);
        PingTargets.Context++; reward.Generate();
        Check(CombatRewardTargets.Find(1, 801) == null);
        Console.WriteLine("PASS: event reward cards validate player, model, exact instance, room, generation timing and delayed delivery");
    }
}
