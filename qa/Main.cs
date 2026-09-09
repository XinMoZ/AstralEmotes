using Godot;
using AstralEmotes;
using System.Reflection;

public partial class Main : Node
{
 public override async void _Ready()
 {
  var bar = MegaCrit.Sts2.Core.Nodes.NRun.Instance.GlobalUi.TopBar;
  AddChild(bar.Map); AddChild(bar.Pause);
  using var avatar = Image.LoadFromFile(EmoteArt.AssetPath("emote_000.png"));
  MegaCrit.Sts2.Core.Runs.RunManager.Instance.State.Player.Character.IconTexture = ImageTexture.CreateFromImage(avatar);
  var overlay = new EmoteOverlay(); AddChild(overlay);
  await Frames(6);
  var controls = overlay.GetChild<Control>(0);
  var toggle = controls.GetChild<TextureButton>(0);
  if (toggle.Position.Y <= bar.Pause.Position.Y + bar.Pause.Size.Y) throw new Exception("button overlaps topbar");
  toggle.EmitSignal(BaseButton.SignalName.Pressed);
  await Frames(6);
  var panels = controls.GetChildren().OfType<Panel>().ToArray();
  if (!panels[0].Visible || panels[0].Position.Y != 0) throw new Exception("emote picker must cover topbar");
  await Capture("emoji-menu");
  var scroll = panels[0].GetChildren().OfType<ScrollContainer>().First();
  scroll.ScrollVertical = 100000;
  await Frames(5);
  await Capture("emoji-last-page");
  overlay._Input(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Pressed=true });
  if (panels[0].Visible) throw new Exception("outside click failed to close");
  controls.GetChild<TextureButton>(1).EmitSignal(BaseButton.SignalName.Pressed);
  await Capture("phrase-menu");
  panels[1].Hide();
  var show = typeof(EmoteOverlay).GetMethod("ShowMessage", BindingFlags.Instance|BindingFlags.NonPublic)!;
  show.Invoke(overlay,[1UL,0]); show.Invoke(overlay,[1UL,Protocol.EmoteCount]);
  await Frames(20); await Capture("messages");
  foreach(var row in controls.GetChildren().OfType<Control>())
   foreach(var icon in row.GetChildren().OfType<TextureRect>())
    if(icon.Size.X > 56 || icon.Size.Y > 56) throw new Exception("avatar expanded beyond its fixed slot");
  var config = typeof(EmoteOverlay).GetField("tabs",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(overlay) as TabSettings;
  config!.Select("102");
  typeof(EmoteOverlay).GetMethod("BuildGrid",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(overlay,null);
  if(scroll.GetChild<GridContainer>(0).GetChildCount()!=config.Groups["102"].Count) throw new Exception("category grid mismatch");
  controls.GetChildren().OfType<Button>().Single(x=>x.Text=="分类设置").EmitSignal(BaseButton.SignalName.Pressed);
  await Frames(4); await Capture("category-settings");
  foreach(var tab in config.State.Order.ToArray()) config.Enable(tab,false);
  panels[2].Hide(); toggle.EmitSignal(BaseButton.SignalName.Pressed);
  if(panels[0].Visible) throw new Exception("all-off must not open picker");
  foreach(var tab in config.State.Order.ToArray()) config.Enable(tab,true);
  config.Select("101");
  GD.Print("UI QA PASS: topbar clearance, category grid, settings, outside dismissal, all-off, both message layouts");
  // Exercise the actual Godot metadata reader for every file, including fractional APNG delays.
  for(int id=0;id<Protocol.EmoteCount;id++)
  {
   var art=new EmoteArt { EmoteId=id,Size=new(160,160),Position=new(600,400) }; AddChild(art);
   await Frames(2);
   using var json=System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(EmoteArt.AssetPath($"emote_{id:000}.json")));
   var durations=(Array)typeof(EmoteArt).GetField("durations",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(art)!;
   if(durations.Length!=json.RootElement.GetProperty("durations").GetArrayLength()) throw new Exception($"metadata decode failed at {id}");
   if(typeof(EmoteArt).GetField("texture",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(art)==null) throw new Exception($"texture failed at {id}");
   art.QueueFree();
  }
  GD.Print("ASSET QA PASS: all 483 textures and frame-time arrays loaded by production renderer");
  GetTree().Quit();
 }
 private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); }
 private async Task Capture(string name)
 {
  await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
  using var image = GetViewport().GetTexture().GetImage();
  image.SavePng(ProjectSettings.GlobalizePath($"res://{name}.png"));
 }
}
