using Godot;
namespace AstralEmotes
{
 public static class Entry { }
 public static class SessionContext
 {
  public static object Key => MegaCrit.Sts2.Core.Runs.RunManager.Instance.State;
  public static MegaCrit.Sts2.Core.Runs.NetService Service => MegaCrit.Sts2.Core.Runs.RunManager.Instance.NetService;
  public static MegaCrit.Sts2.Core.Runs.Character Character(ulong id) => MegaCrit.Sts2.Core.Runs.RunManager.Instance.State.Player.Character;
 }
 public sealed class EmoteTransport : IDisposable
 {
  public event Action<ulong,int>? Emote;
  public event Action<ulong,PingSignal>? Ping;
  public int PeerCount => ConnectedPeers.Length;
  public ulong[] ConnectedPeers { get; set; } = [2,3];
  public void Tick(double time) { }
  public event Action<ulong,string>? Chat;
  public bool PublishChat(string text) { Chat?.Invoke(1,text); return true; }
  public bool Publish(int id) { Emote?.Invoke(1,id); return true; }
  public bool Publish(PingSignal ping) { Ping?.Invoke(1,ping); return true; }
  public void Dispose() { }
 }
 public static class PingEffects { public static void Show(ulong sender,PingSignal ping) { } }
 public static class PingTargets
 {
  public static object Run { get; } = new();
  public static ulong Local => 1;
  public static PingSignal[] TestOptions = [];
  public static PingSignal[] At(Control? c) => TestOptions;
  public static string Resolve(ulong sender,PingSignal ping) => ping.Kind switch { PingKind.Heal => "请求治疗", PingKind.Cards=>"请求给牌", PingKind.Energy=>"请求能量", PingKind.EnemyCaution=>"小心墨宝（1）", PingKind.EnemySolve=>"我来解决墨宝（1）", PingKind.EnemyFocus=>"集火墨宝（1）", _=>"移动到这里" };
  public static PingText Describe(ulong sender,PingSignal ping) => new("小心", "墨宝（1）", "", Colors.Red);
  public static void SendMapEffect(PingSignal ping) { }
 }
}
namespace MegaCrit.Sts2.Core.Platform
{
 public static class PlatformUtil { public static string GetPlayerNameRaw(int platform,ulong id) => $"测试玩家 {id} / Player"; }
}
namespace MegaCrit.Sts2.Core.Runs
{
 public sealed class Character
 {
  public Color MapDrawingColor => new("CB282B");
  public Texture2D? IconTexture { get; set; }
 }
 public sealed class Player { public Character Character { get; } = new(); }
 public sealed class RunState { public Player Player { get; } = new(); public Player GetPlayer(ulong id) => Player; }
 public sealed class NetService { public int Platform => 0; public MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType Type { get; set; } = MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType.Host; }
 public sealed class RunManager
 {
  public static RunManager Instance { get; } = new();
  public bool IsInProgress => true; public bool IsCleaningUp => false;
  public NetService NetService { get; } = new();
  public RunState State { get; } = new(); public RunState DebugOnlyGetState() => State;
 }
}
namespace MegaCrit.Sts2.Core.Nodes
{
 public sealed class TopBar { public Control Map { get; } = new Button { Text="MAP",Position=new(1760,10),Size=new(70,60) }; public Control Pause { get; } = new Button { Text="SETTINGS",Position=new(1840,10),Size=new(80,60) }; }
 public sealed class GlobalUI { public TopBar TopBar { get; } = new(); }
 public sealed class NRun { public static NRun Instance { get; } = new(); public GlobalUI GlobalUi { get; } = new(); }
}
namespace MegaCrit.Sts2.Core.Multiplayer.Game
{
 public enum NetGameType { Singleplayer, Host, Client }
 public static class NetGameTypeExtensions { public static bool IsMultiplayer(this NetGameType type) => type is NetGameType.Host or NetGameType.Client; }
}

namespace Typing { public partial class ChatPanel : Godot.CanvasLayer { } }
