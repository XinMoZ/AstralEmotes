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
  public int PeerCount => 2;
  public void Tick(double time) { }
  public bool Publish(int id) { Emote?.Invoke(1,id); return true; }
  public void Dispose() { }
 }
}
namespace MegaCrit.Sts2.Core.Platform
{
 public static class PlatformUtil { public static string GetPlayerNameRaw(int platform,ulong id) => "测试玩家 / Player"; }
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
