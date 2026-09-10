using AstralEmotes;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
namespace MegaCrit.Sts2.Core.Models
{
    public record AbstractModel(ulong Key);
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
    public class LinkedRewardSet : Reward { public List<Reward> Rewards = []; }
    public class RewardsSet { public Player Player = new() { NetId = 1 }; public List<Reward> Rewards = []; }
}
namespace AstralEmotes
{
    public static class PingTargets { public static ulong Context = 77; public static ulong ModelKey(MegaCrit.Sts2.Core.Models.AbstractModel model) => model.Key; }
}
public static class RewardRegression
{
    public static void Run()
    {
        void Check(bool value) { if(!value) throw new Exception("reward provenance regression"); }
        var potion = new PotionReward { Potion = new(42) };
        var relic = new RelicReward { Relic = new(43) };
        var removal = new CardRemovalReward();
        var linked = new LinkedRewardSet { Rewards = [relic] };
        var set = new RewardsSet { Rewards = [potion,linked,removal] };
        RewardTargets.Track(set);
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
