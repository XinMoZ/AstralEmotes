using Godot;
using AstralEmotes;
using System.Reflection;

public partial class Main : Node
{
 public override async void _Ready()
 {
  if(OS.GetCmdlineUserArgs() is { Length: > 0 } args && !ProjectSettings.LoadResourcePack(args[0],false)) throw new Exception("Game fonts resource pack unavailable");
  var bar = MegaCrit.Sts2.Core.Nodes.NRun.Instance.GlobalUi.TopBar;
  AddChild(bar.Map); AddChild(bar.Pause);
  using var avatar = Image.LoadFromFile(EmoteArt.AssetPath("emote_000.png"));
  MegaCrit.Sts2.Core.Runs.RunManager.Instance.State.Player.Character.IconTexture = ImageTexture.CreateFromImage(avatar);
  var overlay = new EmoteOverlay(); AddChild(overlay);
  await Frames(6);
  var controls = overlay.GetChild<Control>(0);
  if (OS.GetCmdlineUserArgs().Contains("--chat-compat-test"))
  {
   var layer = new CanvasLayer { Name = "LanConnectRoomChatOverlay" };
   GetTree().Root.AddChild(layer);
   var panel = new Control { Name = "RoomChatOverlayRoot" };
   layer.AddChild(panel);
   if (!overlay.OtherChatOwnsEnter()) throw new Exception("LAN room chat lost Enter");
   panel.Hide();
   if (overlay.OtherChatOwnsEnter()) throw new Exception("inactive LAN chat captured Enter");
   var randomChat = new Typing.ChatPanel();
   AddChild(randomChat);
   if (!overlay.OtherChatOwnsEnter()) throw new Exception("Steam random match chat lost Enter");
   randomChat.Hide();
   if (overlay.OtherChatOwnsEnter()) throw new Exception("hidden chat captured Enter");
   GD.Print("CHAT COMPAT PASS: active and inactive LAN Connect and SteamRandomMatch panels");
   GetTree().Quit();
   return;
  }
  if (OS.GetCmdlineUserArgs().Contains("--perf-ui"))
  {
   // Exercise the production overlay with the QA session and transport, excluding frame waits/rendering.
   overlay.SetProcess(false);
   void MeasureOverlay(string state)
   {
    const int iterations = 600;
    var timings = new double[5];
    long allocated = 0;
    for (int i = 0; i < 60; i++) overlay._Process(1d / 60);
    for (int sample = 0; sample < timings.Length; sample++)
    {
     var bytes = GC.GetAllocatedBytesForCurrentThread();
     var start = System.Diagnostics.Stopwatch.GetTimestamp();
     for (int i = 0; i < iterations; i++) overlay._Process(1d / 60);
     timings[sample] = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMicroseconds / iterations;
     allocated += GC.GetAllocatedBytesForCurrentThread() - bytes;
    }
    Array.Sort(timings);
    GD.Print($"PERF overlay {state}: {timings[2]:F3} us/tick median, {allocated / (5d * iterations):F1} managed B/tick");
   }
   MeasureOverlay("picker closed");
   controls.GetChild<TextureButton>(0).EmitSignal(BaseButton.SignalName.Pressed);
   await Frames(3);
   MeasureOverlay("picker open");
   GetTree().Quit(); return;
  }
  if (OS.GetCmdlineUserArgs() is [_, "--settings-test", var shared])
  {
   var context = System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(typeof(Control).Assembly)!;
   var gameDir = System.IO.Path.GetDirectoryName(OS.GetCmdlineUserArgs()[0])!;
   string data = System.IO.Path.Combine(gameDir, "data_sts2_windows_x86_64");
   context.Resolving += (loader, name) =>
   {
    var path = System.IO.Path.Combine(data, name.Name + ".dll");
    return System.IO.File.Exists(path) ? loader.LoadFromAssemblyPath(path) : null;
   };
   context.LoadFromAssemblyPath(System.IO.Path.Combine(data, "sts2.dll"));
   context.LoadFromAssemblyPath(System.IO.Path.Combine(shared, "STS2-RitsuLib.Shared.dll"));
   var formAssembly = context.LoadFromAssemblyPath(System.IO.Path.Combine(shared, "STS2-RitsuLib.Settings.dll"));
   var builder = Activator.CreateInstance(formAssembly.GetType("STS2RitsuLib.Settings.ModSettingsPageBuilder", true)!, "AstralEmotes", null)!;
   typeof(RitsuSettings).GetMethod("Page",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,[builder]);
   var page = builder.GetType().GetMethod("Build")!.Invoke(builder,null)!;
   static object Property(object owner,string key) => owner.GetType().GetProperty(key)!.GetValue(owner)!;
   static IEnumerable<object> Items(object owner,string key) => ((System.Collections.IEnumerable)Property(owner,key)).Cast<object>();
   var sections = Items(page,"Sections").ToArray();
   if (!sections.Select(x => Property(x,"Id")).SequenceEqual(new[]{"general","categories","order"})) throw new Exception("native sections missing");
   var entries = sections.SelectMany(x=>Items(x,"Entries")).ToDictionary(x=>(string)Property(x,"Id"));
   void SetNative(string id,string type,object value)
   {
    var entry = entries[id];
    if(entry.GetType().Name != type+"ModSettingsEntryDefinition") throw new Exception("wrong native control: "+id);
    object binding = Property(entry,"Binding");
    binding.GetType().GetMethod("Write")!.Invoke(binding,[value]);
    binding.GetType().GetMethod("Save")!.Invoke(binding,null);
    if(!Equals(binding.GetType().GetMethod("Read")!.Invoke(binding,null),value)) throw new Exception("native readback: "+id);
   }
   SetNative("chat_key","KeyBinding","F9");
   SetNative("ping_key","KeyBinding","F8");
   SetNative("message_duration","Slider",8.5d);
   SetNative("enabled_102","Toggle",false);
   SetNative("position_102","IntSlider",1);
   var saved = new TabSettings(EmoteArt.AssetPath("catalog.data"),ProjectSettings.GlobalizePath("user://AstralEmotes/settings.json"));
   if(saved.State.ChatKey!="F9" || saved.State.PingKey!="F8" || saved.State.MessageDuration!=8.5 ||
      saved.State.Order[0]!="102" || !saved.State.Disabled.Contains("102")) throw new Exception("native settings not persisted");
   overlay._Input(new InputEventKey { Pressed = true, Keycode = Key.F9 });
   if(!controls.GetChildren().OfType<LineEdit>().Single().Visible) throw new Exception("hosted chat binding failed");
   overlay._Input(new InputEventKey { Pressed = true, Keycode = Key.Escape });
   controls.GetChild<TextureButton>(0).EmitSignal(BaseButton.SignalName.Pressed);
   var picker = controls.GetChildren().OfType<Panel>().First();
   var grid = picker.GetChildren().OfType<ScrollContainer>().First().GetChild<GridContainer>(0);
   var star = grid.GetChild<Control>(0).GetChildren().OfType<Button>().Single();
   if (star.Text != "☆") throw new Exception("unselected favorite button lost its original glyph");
   star.EmitSignal(BaseButton.SignalName.Pressed);
   if (!picker.Visible || star.Text != "★") throw new Exception("favorite click");
   var tab = picker.GetChildren().OfType<ScrollContainer>().Last().GetChild<VBoxContainer>(0).GetChild<Panel>(0);
   var tabIcon = tab.GetChildren().OfType<TextureRect>().Single();
   if (tabIcon.Texture == null || tabIcon.MouseFilter != Control.MouseFilterEnum.Ignore)
    throw new Exception("favorites tab icon missing or intercepting clicks");
   var tabLabel = tab.GetChildren().OfType<Label>().Single();
   if (tabIcon.GetRect().End.Y > tabLabel.Position.Y)
    throw new Exception("favorites tab icon overlaps its label");
   tab.EmitSignal(Control.SignalName.GuiInput,new InputEventMouseButton {ButtonIndex=MouseButton.Left,Pressed=false});
   grid = picker.GetChildren().OfType<ScrollContainer>().First().GetChild<GridContainer>(0);
   if(grid.GetChildCount()!=1) throw new Exception("favorite filter");
   grid.GetChild<Control>(0).GetChildren().OfType<Button>().Single().EmitSignal(BaseButton.SignalName.Pressed);
   if(picker.GetChildren().OfType<ScrollContainer>().First().GetChild<GridContainer>(0).GetChildCount()!=0) throw new Exception("unfavorite");
   GD.Print("SETTINGS UI PASS: RitsuLib builder, native sections, key bindings, sliders, toggles and persistent order, favorites toggle and filter");
   GetTree().Quit(); return;
  }
  if (OS.GetCmdlineUserArgs().Contains("--chat-test"))
  {
   overlay._Input(new InputEventKey { Keycode = Key.Enter, Pressed = true });
   var editor = controls.GetChildren().OfType<LineEdit>().Single();
   if (!editor.Visible || !editor.HasFocus()) throw new Exception("Enter did not focus chat");
   editor.Text = "[b]聊天";
   editor.EmitSignal(LineEdit.SignalName.TextSubmitted, editor.Text);
   var bubble = controls.GetChildren().OfType<Control>().SelectMany(row => row.GetChildren()).OfType<SpeechBubble>().Single();
   var row = bubble.GetParent<Control>();
   if (editor.Visible || row.GetChildren().OfType<RichTextLabel>().Single().GetParsedText() != editor.Text) throw new Exception("chat submission");
   await Frames(24);
   // Position the bubble under the pointer even on desktops that restrict cursor warping.
   row.GlobalPosition += bubble.GetGlobalMousePosition() - bubble.GetGlobalRect().GetCenter();
   overlay._Process(0);
   if (!Mathf.IsEqualApprox(row.Modulate.A, .3f)) throw new Exception("bubble hover");
   row.GlobalPosition += new Vector2(0, 200);
   overlay._Process(0);
   if (!Mathf.IsEqualApprox(row.Modulate.A, 1)) throw new Exception("bubble hover exit");
   overlay._Input(new InputEventKey { Keycode = Key.KpEnter, Pressed = true });
   overlay._Input(new InputEventKey { Keycode = Key.Escape, Pressed = true });
   if (editor.Visible) throw new Exception("Escape did not close chat");
   var openChat = controls.GetNode<TextureButton>("OpenChat");
   var pin = controls.GetChild<TextureButton>(2);
   if(openChat.Size != pin.Size || openChat.Position.Y <= pin.Position.Y + pin.Size.Y || openChat.TextureNormal == null)
    throw new Exception("chat toolbar layout");
   var point = openChat.GetGlobalRect().GetCenter();
   void ClickChatButton()
   {
    GetViewport().PushInput(new InputEventMouseMotion { Position = point, GlobalPosition = point }, true);
    foreach (bool pressed in new[]{true,false})
     GetViewport().PushInput(new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = pressed }, true);
   }
   ClickChatButton();
   if(!editor.Visible || !editor.HasFocus()) throw new Exception("chat button failed to focus editor");
   await Capture("chat-button");
   editor.Text = "draft";
   var rows = (List<Control>)typeof(EmoteOverlay).GetField("messages", BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(overlay)!;
   var count = rows.Count;
   ClickChatButton(); await Frames(2);
   if(editor.Visible || editor.HasFocus() || rows.Count != count) throw new Exception("click must close without sending draft");
   overlay._Input(new InputEventKey { Keycode = Key.Enter, Pressed = true });
   if(!editor.HasFocus()) throw new Exception("shortcut failed to reopen");
   ClickChatButton(); await Frames(2);
   if(editor.Visible) throw new Exception("button failed to close keyboard-opened chat");
   GD.Print("CHAT UI PASS: mouse toggle, keyboard-opened chat and unsent draft");
   GetTree().Quit();
   return;
  }
  var cover = new ColorRect { Position=new(800,400), Size=new(80,80), Color=Colors.Red }; controls.AddChild(cover);
  var preview = new ColorRect { Position=new(800,400), Size=new(80,80), Color=Colors.Green }; AddChild(preview);
  PreviewLayer.Raise(preview);
  var previewLayer = (CanvasLayer)preview.GetParent();
  await Frames(3);
  using(var shot=GetViewport().GetTexture().GetImage())
   if(shot.GetPixel(820,420).G < .9f) throw new Exception("preview obscured by message canvas layer");
  preview.QueueFree(); cover.QueueFree(); await Frames(3);
  if(GodotObject.IsInstanceValid(previewLayer)) throw new Exception("preview canvas layer leaked");
  GD.Print("PREVIEW LAYER QA PASS: renders above message canvas and cleans up on close");
  var toggle = controls.GetChild<TextureButton>(0);
  if (toggle.Position.Y <= bar.Pause.Position.Y + bar.Pause.Size.Y) throw new Exception("button overlaps topbar");
  toggle.EmitSignal(BaseButton.SignalName.Pressed);
  await Frames(6);
  var panels = controls.GetChildren().OfType<Panel>().ToArray();
  if (!panels[0].Visible || panels[0].Position.Y != 0) throw new Exception("emote picker must cover topbar");
  var peerStatus=(Label)typeof(EmoteOverlay).GetField("status",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(overlay)!;
  var roster = panels[0].GetNode<Label>("ConnectedPeerNames");
  void MovePointer(Vector2 position) => GetViewport().PushInput(new InputEventMouseMotion { Position=position, GlobalPosition=position }, true);
  MovePointer(peerStatus.GetGlobalRect().GetCenter()); await Frames(4);
  if(!roster.IsVisibleInTree() || !roster.Text.Split('\n').Skip(1).SequenceEqual(new[] { "测试玩家 2 / Player", "测试玩家 3 / Player" })) throw new Exception("connected names tooltip missing");
  await Capture("connected-roster");
  var peerTransport=(EmoteTransport)typeof(EmoteOverlay).GetField("transport",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(overlay)!;
  peerTransport.ConnectedPeers=[]; await Frames(2);
  if(!roster.IsVisibleInTree() || roster.Text!=LocalText.Get("ui.connected_none") || !peerStatus.Text.Contains("0")) throw new Exception("disconnected peer names remained in tooltip");
  peerTransport.ConnectedPeers=[2,3]; await Frames(2);
  MovePointer(peerStatus.GlobalPosition + new Vector2(5,50)); await Frames(4);
  if(roster.IsVisibleInTree()) throw new Exception("roster stayed visible after hover exit");
  GD.Print("PEER TOOLTIP QA PASS: visible names on hover, live roster update and dismissal");
  var tabScroll = panels[0].GetChildren().OfType<ScrollContainer>().Last();
  var tabPanel = tabScroll.GetChild<VBoxContainer>(0).GetChild<Panel>(1);
  var tabArt = tabPanel.GetChildren().OfType<EmoteArt>().Single();
  var tabName = tabPanel.GetChildren().OfType<Label>().Single();
  if(tabPanel.Size != new Vector2(64,82) || tabArt.Size != new Vector2(58,54) || tabName.Position.Y < tabArt.Position.Y + tabArt.Size.Y || tabName.GetThemeFontSize("font_size") != 12) throw new Exception("compact tab layout regressed");
  if(LocalText.Message("ping.Orb.self",("orb",new("闪电"))).Plain != "我有闪电充能球") throw new Exception("self orb message incorrect");
  await Capture("emoji-menu");
  var scroll = panels[0].GetChildren().OfType<ScrollContainer>().First();
  foreach(var targetScroll in new[] { tabScroll, scroll })
  {
   targetScroll.ScrollVertical=0; await Frames(2);
   var scrollbar=targetScroll.GetVScrollBar();
   var origin=scrollbar.GlobalPosition+new Vector2(scrollbar.Size.X/2,10);
   GetViewport().WarpMouse(origin); await Frames(2);
   GetViewport().PushInput(new InputEventMouseButton { Position=origin,GlobalPosition=origin,ButtonIndex=MouseButton.Left,Pressed=true,ButtonMask=MouseButtonMask.Left });
   if((bool)typeof(EmoteOverlay).GetField("dragging",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(overlay)!) throw new Exception("content drag captured native scrollbar");
   var end=origin+new Vector2(0,70); GetViewport().WarpMouse(end);
   GetViewport().PushInput(new InputEventMouseMotion { Position=end,GlobalPosition=end,Relative=new(0,70),ButtonMask=MouseButtonMask.Left });
   await Frames(2);
   GetViewport().PushInput(new InputEventMouseButton { Position=end,GlobalPosition=end,ButtonIndex=MouseButton.Left,Pressed=false });
   if(targetScroll.ScrollVertical==0) throw new Exception("scrollbar did not drag while pressed");
   int released=targetScroll.ScrollVertical;
   var hover=end+new Vector2(0,40); GetViewport().WarpMouse(hover);
   GetViewport().PushInput(new InputEventMouseMotion { Position=hover,GlobalPosition=hover,Relative=new(0,40) });
   await Frames(2);
   if(targetScroll.ScrollVertical!=released) throw new Exception("scrollbar still dragged after release");
  }
  tabScroll.ScrollVertical=0;
  GD.Print("SCROLLBAR QA PASS: native tab and emote drag, release, and passive hover");
  scroll.ScrollVertical = 100000;
  await Frames(5);
  await Capture("emoji-last-page");
  GetViewport().WarpMouse(new Vector2(100,500)); await Frames(2);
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
  overlay.OpenSettings();
  await Frames(4); await Capture("category-settings");
  foreach(var tab in config.State.Order.ToArray()) config.Enable(tab,false);
  panels[2].Hide(); toggle.EmitSignal(BaseButton.SignalName.Pressed);
  if(!panels[0].Visible || config.State.Selected != TabSettings.Starred) throw new Exception("favorites must remain accessible");
  panels[0].Hide();
  foreach(var tab in config.State.Order.ToArray()) config.Enable(tab,true);
  config.Select("101");
  panels[2].Hide();
  await Frames(3);
  var pingOverlay = controls.GetChildren().OfType<PingOverlay>().Single();
  typeof(PingOverlay).GetField("options",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(pingOverlay,new[] { new PingSignal(PingKind.EnemyCaution,1,1,1),new PingSignal(PingKind.EnemySolve,1,1,1),new PingSignal(PingKind.EnemyFocus,1,1,1) });
  typeof(PingOverlay).GetField("center",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(pingOverlay,new Vector2(960,540));
  pingOverlay.SetProcess(false);
  pingOverlay.UpdateRadial(new Vector2(960,445));
  if(pingOverlay.GetChild<RichTextLabel>(0).GetParsedText()!="小心墨宝（1）") throw new Exception("radial preview incorrect");
  pingOverlay.QueueRedraw(); await Frames(2); await Capture("enemy-radial");
  pingOverlay._Notification((int)Node.NotificationApplicationFocusOut);
  if(pingOverlay.Active) throw new Exception("focus loss did not cancel marking");
  pingOverlay.HandleInput(new InputEventKey { Keycode=Key.Alt,Pressed=true },false);
  if(pingOverlay.Active) throw new Exception("unfocused hotkey activated marking");
  pingOverlay.HandleInput(new InputEventKey { Keycode=Key.Alt,Pressed=true },true);
  if(!pingOverlay.Active) throw new Exception("focused hotkey failed");
  pingOverlay.HandleInput(new InputEventKey { Keycode=Key.Alt,Pressed=false },true);
  if(!pingOverlay.Active) throw new Exception("key release should keep marking active");
  pingOverlay.HandleInput(new InputEventKey { Keycode=Key.Alt,Pressed=true,Echo=true },true);
  if(!pingOverlay.Active) throw new Exception("repeat key toggled state");
  pingOverlay.HandleInput(new InputEventKey { Keycode=Key.Alt,Pressed=true },true);
  if(pingOverlay.Active) throw new Exception("second press should cancel");
  pingOverlay.HandleInput(new InputEventKey { Keycode=Key.Alt,Pressed=true },true);
  PingTargets.TestOptions=[];
  pingOverlay.HandleInput(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Pressed=true },true);
  if(pingOverlay.Active || !GetViewport().IsInputHandled()) throw new Exception("invalid target must cancel and consume click");
  pingOverlay.HandleInput(new InputEventMouseButton { ButtonIndex=MouseButton.Left,Pressed=false },true);
  config.State.PingKey="F8";
  pingOverlay.HandleInput(new InputEventKey { Keycode=Key.F8,Pressed=true },true);
  if(!pingOverlay.Active) throw new Exception("custom hotkey failed");
  pingOverlay.Cancel(); config.State.PingKey="Alt";
  var showCore = typeof(EmoteOverlay).GetMethod("ShowMessageCore",BindingFlags.Instance|BindingFlags.NonPublic)!;
  var colored = new PingText("我有", "打击+", "", new Color("db3434"));
  showCore.Invoke(overlay,[1UL,Protocol.EmoteCount,colored]);
  await Frames(4); await Capture("colored-message");
  var richMessage = controls.GetChildren().OfType<Control>().SelectMany(c=>c.GetChildren()).OfType<RichTextLabel>().Last(r=>r.GetParent() is not PingOverlay);
  if(richMessage.GetThemeFontSize("normal_font_size")!=22 || richMessage.GetParsedText()!="我有打击+") throw new Exception("ping typography/text mismatch");
  void CheckBubble(RichTextLabel text, bool minimum)
  {
   var bubble = text.GetParent().GetChildren().OfType<SpeechBubble>().Single();
   float glyph = text.GetThemeFont("normal_font").GetStringSize("字", HorizontalAlignment.Left, -1, 22).X;
   if(bubble.Size.X < 10*glyph-.1f || Math.Abs(text.Position.X-1.5f*glyph)>.1f || Math.Abs(bubble.Size.X-text.Size.X-3*glyph)>.1f) throw new Exception("bubble padding/minimum width mismatch");
   if(minimum && Math.Abs(bubble.Size.X-10*glyph)>.1f) throw new Exception("short bubble should be ten glyphs wide");
  }
  CheckBubble(richMessage,true);
  new PingText("准备治疗", "[color=red]用户名[/color]", "", Colors.Green).Fill(richMessage,Colors.Black);
  if(richMessage.GetParsedText().Replace("\n", "")!="准备治疗[color=red]用户名[/color]") throw new Exception("name was interpreted as markup");
  foreach (var text in new[] { new string('字', 27), new string('字', 45), new string('a', 41) })
  {
   var longMessage = new PingText("", text, "", Colors.Yellow);
   longMessage.Fill(richMessage, Colors.Black);
   if(richMessage.GetParsedText()!=string.Join("\n",longMessage.Lines)) throw new Exception("truncated styled text mismatch");
   showCore.Invoke(overlay,[1UL,Protocol.EmoteCount,longMessage]);
   CheckBubble(controls.GetChildren().OfType<Control>().SelectMany(c=>c.GetChildren()).OfType<RichTextLabel>().Last(r=>r.GetParent() is not PingOverlay),false);
  }
  var hoverLabel = PingText.Label(new(400,80)); AddChild(hoverLabel);
  int opened = 0, closed = 0;
  var hoverMessage = new PingText("") { Parts = [new("我有"), new("相信着你", Colors.Red, (_, show) => { if(show) opened++; else closed++; })] };
  hoverMessage.Fill(hoverLabel, Colors.Black, interactive:true);
  if(hoverLabel.GetParsedText()!="我有相信着你" || hoverLabel.MouseFilter!=Control.MouseFilterEnum.Pass) throw new Exception("card hover changed message text or ignored mouse");
  hoverLabel.EmitSignal(RichTextLabel.SignalName.MetaHoverStarted, 1);
  hoverLabel.EmitSignal(RichTextLabel.SignalName.MetaHoverEnded, 1);
  hoverLabel.EmitSignal(RichTextLabel.SignalName.MetaHoverStarted, 1);
  hoverLabel.Hide();
  if(opened!=2 || closed!=2) throw new Exception("card preview did not close on exit/hide");
  hoverLabel.Show(); hoverLabel.EmitSignal(RichTextLabel.SignalName.MetaHoverStarted, 1);
  hoverLabel.QueueFree(); await Frames(2);
  if(closed!=3) throw new Exception("card preview leaked after message removal");
  GD.Print("CARD HOVER QA PASS: card-name metadata, hover exit, hidden and deleted message cleanup");
  colored.Fill(richMessage, Colors.Black);
  await Frames(4); await Capture("wrapped-messages");  var silhouette = new Node2D { Position=new(700,720) }; AddChild(silhouette);
  using var partImage = Image.CreateEmpty(80,80,false,Image.Format.Rgba8); partImage.Fill(Colors.White);
  var partTexture = ImageTexture.CreateFromImage(partImage);
  silhouette.AddChild(new Sprite2D { Texture=partTexture,Centered=false,Modulate=new Color("225599") });
  silhouette.AddChild(new Sprite2D { Texture=partTexture,Centered=false,Position=new(40,20),Modulate=new Color("33aa66") });
  using var lease = new OutlineLease(silhouette);
  if(silhouette.GetParent()!=this) throw new Exception("outline changed scene parent");
  await Frames(5); await Capture("silhouette-outline");
  using(var shot=GetViewport().GetTexture().GetImage())
  {
   var seam=shot.GetPixel(740,760); var outside=shot.GetPixel(698,760);
   if(seam.R>.8 || outside.R<.8 || outside.B<.3) throw new Exception($"composite outline failed: seam={seam}, outside={outside}");
  }
  lease.Dispose(); silhouette.QueueFree();
  var allyBody = new Node2D { Position = new(700,720) }; AddChild(allyBody);
  allyBody.AddChild(new Sprite2D { Texture=partTexture,Centered=false });
  using (var redLease = new OutlineLease(allyBody, Colors.Red))
  {
   await Frames(5);
   using var shot = GetViewport().GetTexture().GetImage();
   var outside = shot.GetPixel(698,760);
   if(outside.R < .8 || outside.G > .1 || outside.B > .1) throw new Exception("ally outline must be red");
  }
  allyBody.QueueFree();
  var pale = new Color("ffffaa"); var darkened = PingText.ReadableColor(pale);
  if(darkened.V >= pale.V || Math.Abs(darkened.H-pale.H)>.01 || PingText.ReadableColor(new("332211")) != new Color("332211")) throw new Exception("readable colors must retain hue and dark colors");
  if(richMessage.GetThemeConstant("outline_size") != 0) throw new Exception("text outline remains");
  LocalText.LanguageOverride = "en";
  var english = LocalText.Message("ping.Orb", ("name",new("Alex", Colors.Green)), ("orb",new("Lightning",Colors.Yellow)));
  if(english.Plain != "Alex has a Lightning Orb") throw new Exception("English template order mismatch");
  string hostile = "[b]{power}[/b]";
  var escaped = LocalText.Message("ping.Heal", ("name",new(hostile,Colors.Red)));
  escaped.Fill(richMessage, Colors.Black);
  if(richMessage.GetParsedText().Replace("\n", "") != "I'll heal " + hostile) throw new Exception("translation argument was reinterpreted");
  var englishOverlay = new EmoteOverlay(); AddChild(englishOverlay); await Frames(5);
  var englishControls = englishOverlay.GetChild<Control>(0);
  if(!englishControls.GetChildren().OfType<Panel>().SelectMany(x=>x.GetChildren()).OfType<Label>().Any(l=>l.Text=="AstralEmotes settings")) throw new Exception("English settings header missing");
  englishControls.GetChild<TextureButton>(0).EmitSignal(BaseButton.SignalName.Pressed);
  await Capture("english-emoji-menu");
  foreach(var panel in englishControls.GetChildren().OfType<Panel>()) panel.Hide();
  englishControls.GetChild<TextureButton>(1).EmitSignal(BaseButton.SignalName.Pressed);
  await Capture("english-phrase-menu");
  foreach(var panel in englishControls.GetChildren().OfType<Panel>()) panel.Hide();
  showCore.Invoke(englishOverlay,[1UL,Protocol.EmoteCount,english]);
  await Frames(20); await Capture("english-message");
  LocalText.LanguageOverride = "zh"; await Frames(3);
  if(!englishControls.GetChildren().OfType<Panel>().SelectMany(x=>x.GetChildren()).OfType<Label>().Any(l=>l.Text=="AstralEmotes 设置")) throw new Exception("live language change did not refresh UI");
  englishOverlay.QueueFree(); await Frames(2);
  GD.Print("LOCALIZATION QA PASS: English menus, template order, literal substitutions, no text outlines, hue-preserving contrast, red ally outline");
  var pinPreview = new TextureRect { Texture=PingIcons.Pin(false),Position=new(900,410),Size=new(56,79),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize };
  AddChild(pinPreview); await Frames(2); await Capture("pin-preview"); pinPreview.QueueFree();
  GD.Print("STYLE QA PASS: toggle key, shared 22px font, safe colored text, composite-only outer outline");
  if(controls.GetChildren().OfType<Button>().Any(x=>x.Text=="分类设置")) throw new Exception("standalone settings button remains");
  GD.Print("PING UI QA PASS: radial hover preview, focus-out, unfocused key rejection, custom key, invalid click consumed, settings entry removed");
  GD.Print("UI QA PASS: topbar clearance, category grid, settings, outside dismissal, all-off, both message layouts");
  overlay.SetProcess(false);
  var messageRows = (List<Control>)typeof(EmoteOverlay).GetField("messages",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(overlay)!;
  var clockField = typeof(EmoteOverlay).GetField("clock",BindingFlags.Instance|BindingFlags.NonPublic)!;
  var clearMessages = typeof(EmoteOverlay).GetMethod("ClearMessages",BindingFlags.Instance|BindingFlags.NonPublic)!;
  var arrange = typeof(EmoteOverlay).GetMethod("ArrangeMessages",BindingFlags.Instance|BindingFlags.NonPublic)!;
  clearMessages.Invoke(overlay,null);
  panels[2].GetNode<SpinBox>("MessageDuration").Value = 2;
  if(config.State.MessageDuration != 2) throw new Exception("duration setting was not applied");
  clockField.SetValue(overlay,100d); show.Invoke(overlay,[1UL,Protocol.EmoteCount]);
  clockField.SetValue(overlay,101d); show.Invoke(overlay,[1UL,Protocol.EmoteCount]);
  overlay._Process(1.1);
  if(messageRows.Count != 2) throw new Exception("new message failed to extend older message lifetime");
  overlay._Process(.91);
  if(messageRows.Count != 0) throw new Exception("shared expiration failed to clear the complete list");
  for(int i=0;i<12;i++) show.Invoke(overlay,[1UL,Protocol.EmoteCount]);
  arrange.Invoke(overlay,[false]);
  if(messageRows.Count <= 5 || messageRows.Any(r=>r.Position.Y < toggle.Position.Y)) throw new Exception("message top boundary or obsolete five-message cap");
  var removed = messageRows[0]; toggle.Position += new Vector2(0,150); arrange.Invoke(overlay,[false]);
  if(messageRows.Contains(removed) || removed.Visible || messageRows.Any(r=>r.Position.Y < toggle.Position.Y)) throw new Exception("overflow was not removed immediately");
  clearMessages.Invoke(overlay,null); panels[2].GetNode<SpinBox>("MessageDuration").Value = 6;
  GD.Print("MESSAGE QA PASS: configurable duration, whole-list timer reset, button-aligned top limit and immediate overflow deletion");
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
  GD.Print($"ASSET QA PASS: all {Protocol.EmoteCount} textures and frame-time arrays loaded by production renderer");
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
