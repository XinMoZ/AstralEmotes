using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;
namespace AstralEmotes;

public partial class EmoteOverlay : CanvasLayer
{
    public static string[] Phrases => Enumerable.Range(0, 16).Select(i => LocalText.Get($"phrase.{i}")).ToArray();
    private readonly EmoteTransport transport = new();
    private Control root = null!;
    private LineEdit chat = null!;
    private Panel picker = null!, phrases = null!;
    private ScrollContainer scroll = null!;
    private ScrollContainer tabsScroll = null!, settingsScroll = null!;
    private ScrollContainer? dragScroll;
    private TabSettings tabs = null!;
    private Panel settings = null!;
    private Texture2D favoriteIcon = null!, favoriteOffIcon = null!;
    private TextureButton pinButton = null!, chatButton = null!;
    private PingOverlay pingOverlay = null!;
    public static EmoteOverlay? Instance { get; private set; }
    private Button? captureButton;
    private bool bindingChat;
    private Button chatKeyButton = null!;
    private Button keyButton = null!;
    private TextureButton emojiButton = null!, phraseButton = null!;
    private Label peerNames = null!;
    private Label status = null!;
    private (string Category, string Language, int Count) displayedStatus;
    private ulong[] tooltipPeers = [];
    private double nextPeerNames;
    private readonly List<Control> messages = new();
    private readonly Dictionary<Control, Tween> motions = new();
    private object? lastRun;
    private Vector2 layoutSize;
    private float layoutTop;
    private double clock, expires;
    private bool dragging, moved;
    private Vector2 dragStart;
    private int scrollStart;
    public override void _Ready()
    {

        Layer = 30; ProcessMode = ProcessModeEnum.Always;
        root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = new Theme { DefaultFont = NativeFonts.Current } };
        AddChild(root);
        emojiButton = IconButton("emoji-button.svg", new(66, 87), LocalText.Get("ui.emoji"));
        phraseButton = IconButton("phrase-button.svg", new(66, 66), LocalText.Get("ui.phrases"));
        root.AddChild(emojiButton); root.AddChild(phraseButton);
        tabs = new TabSettings(EmoteArt.AssetPath("catalog.data"), ProjectSettings.GlobalizePath("user://AstralEmotes/settings.json"));
        tabs.NameProvider = id => LocalText.Get("category." + id);
        picker = Menu(new(628, 362)); phrases = Menu(new(380, 796));
        root.AddChild(picker); root.AddChild(phrases);
        settings = Menu(new(470, 660)); root.AddChild(settings);
        pinButton = IconButton("pin-button.svg", new(66, 66), LocalText.Get("ui.pin")); root.AddChild(pinButton);
        root.MoveChild(pinButton, 2);
        chatButton = IconButton("chat-button.svg", new(66, 66), LocalText.Get("ui.open_chat"));
        chatButton.Name = "OpenChat";
        chatButton.FocusMode = Control.FocusModeEnum.None;
        root.AddChild(chatButton);
        root.MoveChild(chatButton, 3);
        chatButton.Pressed += () =>
        {
            if (chat.Visible) chat.Hide();
            else OpenChat();
        };
        pingOverlay = new PingOverlay(transport, tabs); root.AddChild(pingOverlay);
        pinButton.Pressed += () => { CloseMenus(); pingOverlay.Toggle(); };
        emojiButton.Pressed += () => { picker.Visible = !picker.Visible; phrases.Hide(); settings.Hide(); };
        phraseButton.Pressed += () => { phrases.Visible = !phrases.Visible; picker.Hide(); settings.Hide(); };
        status = LabelAt("", new(100, 6), new(512, 24), 14);
        status.MouseFilter = Control.MouseFilterEnum.Pass;
        picker.AddChild(status);
        scroll = new ScrollContainer { Position = new(100, 34), Size = new(512, 316), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.ShowAlways };
        picker.AddChild(scroll);
        tabsScroll = new ScrollContainer { Position = new(12, 16), Size = new(78, 334), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.ShowAlways };
        picker.AddChild(tabsScroll);
        // Draw in the picker itself so the roster remains above the emote grid.
        peerNames = LabelAt("", new(100, 32), new(360, 0), 16);
        peerNames.Name = "ConnectedPeerNames";
        peerNames.ZIndex = 1;
        var rosterBox = Box(new("282828"), 6, 1);
        rosterBox.BorderColor = new("858585");
        rosterBox.ContentMarginLeft = rosterBox.ContentMarginRight = 10;
        rosterBox.ContentMarginTop = rosterBox.ContentMarginBottom = 6;
        peerNames.AddThemeStyleboxOverride("normal", rosterBox);
        peerNames.Hide();
        picker.AddChild(peerNames);
        status.MouseEntered += peerNames.Show;
        status.MouseExited += peerNames.Hide;
        picker.VisibilityChanged += peerNames.Hide;
        settings.AddChild(LocalizedLabel("ui.settings", new(16, 10), new(340, 32), 22));
        var close = new Button { Text = "×", Position = new(412, 8), Size = new(40, 36) }; settings.AddChild(close); close.Pressed += CloseMenus;
        keyButton = new Button { Text = LocalText.Format("ui.key", ("key", tabs.State.PingKey)), Position = new(16, 52), Size = new(280, 42) }; settings.AddChild(keyButton);
        keyButton.Pressed += () => BeginCapture(keyButton, false);
        chatKeyButton = new Button { Text = BindingText(true), Position = new(16, 100), Size = new(280, 42) };
        settings.AddChild(chatKeyButton);
        chatKeyButton.Pressed += () => BeginCapture(chatKeyButton, true);
        settings.AddChild(LocalizedLabel("ui.duration", new(16, 152), new(238, 32), 18));
        var duration = new SpinBox { Name = "MessageDuration", MinValue = .1, MaxValue = 3600, Step = .1, Value = tabs.State.MessageDuration, Position = new(260, 148), Size = new(180, 40) }; settings.AddChild(duration);
        duration.ValueChanged += value => { tabs.State.MessageDuration = value; tabs.Save(); if (messages.Count > 0) expires = clock + value; };
        settings.AddChild(LocalizedLabel("ui.categories", new(16, 198), new(438, 30), 18));
        settingsScroll = new ScrollContainer { Position = new(16, 232), Size = new(438, 406), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        settings.AddChild(settingsScroll);
        favoriteIcon = LoadIcon("favorite-button.svg");
        favoriteOffIcon = LoadIcon("favorite-button-off.svg");
        BuildTabs(); BuildGrid();
        BuildPhrases(); uiLanguage = LocalText.Language; fontLanguage = NativeFonts.Language;
        chat = new LineEdit { Visible = false, MaxLength = 80, Size = new(500, 48) };
        root.AddChild(chat);
        chat.TextSubmitted += value =>
        {
            if (!ReferenceEquals(lastRun, SessionContext.Key) || string.IsNullOrWhiteSpace(value) || transport.PublishChat(value)) chat.Hide();
        };
        chat.FocusExited += chat.Hide;
        transport.Chat += (sender, text) => ShowMessageCore(sender, Protocol.EmoteCount, new PingText(text));
        transport.Emote += ShowMessage;
        transport.Ping += (sender, ping) => { if (PingTargets.Describe(sender, ping) is { } text) { ShowMessageCore(sender, Protocol.EmoteCount, text); PingEffects.Show(sender, ping); } };
        GetTree().NodeAdded += ObserveSettingsMenu;
        Instance = this;
    }
    private string uiLanguage = "";
    private string fontLanguage = "";
    private readonly List<Action> localize = [];
    private Label LocalizedLabel(string key, Vector2 position, Vector2 size, int fontSize)
    {
        var label = LabelAt(LocalText.Get(key), position, size, fontSize);
        localize.Add(() => label.Text = LocalText.Get(key));
        return label;
    }
    private void RefreshLanguage()
    {
        uiLanguage = LocalText.Language;
        fontLanguage = NativeFonts.Language;
        root.Theme = new Theme { DefaultFont = NativeFonts.Current };
        void UpdateFonts(Node node)
        {
            if (node is Control control) NativeFonts.Apply(control);
            foreach (var child in node.GetChildren()) UpdateFonts(child);
        }
        UpdateFonts(root);
        foreach (var update in localize) update();
        emojiButton.TooltipText = LocalText.Get("ui.emoji");
        phraseButton.TooltipText = LocalText.Get("ui.phrases");
        chatButton.TooltipText = LocalText.Get("ui.open_chat");
        pinButton.TooltipText = LocalText.Get("ui.pin");
        keyButton.Text = LocalText.Format("ui.key", ("key", tabs.State.PingKey));
        chatKeyButton.Text = BindingText(true);
        ClearMessages(); CloseMenus(); pingOverlay.Cancel();
        BuildGrid(); BuildTabs(); BuildPhrases(); BuildSettings();
    }
    private void BuildPhrases()
    {
        ClearChildren(phrases);
        for (int i = 0; i < Phrases.Length; i++)
        {
            int id = Protocol.EmoteCount + i;
            var button = new Button { Position = new(20, 12 + i * 48), Size = new(340, 44) };
            button.AddThemeColorOverride("font_color", Colors.Black);
            button.AddThemeColorOverride("font_hover_color", Colors.Black);
            button.AddThemeColorOverride("font_pressed_color", Colors.Black);
            button.AddThemeFontSizeOverride("font_size", 22);
            button.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
            button.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
            button.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
            var bubble = new SpeechBubble { Size = new(340, 44), Outline = true, Fill = new("f1f1ef") };
            button.AddChild(bubble);
            var phrase = LabelAt(Phrases[i], new(8, 1), new(324, 32), 22);
            phrase.AddThemeFontSizeOverride("font_size", Math.Clamp((int)(320 * 22 / Math.Max(1, phrase.GetThemeFont("font").GetStringSize(Phrases[i], HorizontalAlignment.Left, -1, 22).X)), 12, 22));
            phrase.HorizontalAlignment = HorizontalAlignment.Center; phrase.AddThemeColorOverride("font_color", Colors.Black);
            button.AddChild(phrase);
            button.MouseEntered += () => { bubble.Fill = new("d9e9ef"); bubble.QueueRedraw(); };
            button.MouseExited += () => { bubble.Fill = new("f1f1ef"); bubble.QueueRedraw(); };
            button.Pressed += () => { if (transport.Publish(id)) CloseMenus(); };
            phrases.AddChild(button);
        }
    }
    private static TextureButton IconButton(string file, Vector2 size, string tip) =>
        new() { TextureNormal = LoadIcon(file), IgnoreTextureSize = true, StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered, Size = size, TooltipText = tip };

    private static Texture2D LoadIcon(string file)
    {
        using var image = new Image();
        var error = image.LoadSvgFromString(System.IO.File.ReadAllText(EmoteArt.AssetPath(file), System.Text.Encoding.UTF8));
        if (error != Error.Ok) GD.PushWarning($"[AstralEmotes] SVG load: {error}");
        return ImageTexture.CreateFromImage(image);
    }
    private static void ClearChildren(Node node)
    {
        foreach (var child in node.GetChildren()) { node.RemoveChild(child); child.QueueFree(); }
    }
    private void BuildGrid()
    {
        ClearChildren(scroll); scroll.ScrollVertical = 0;
        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 4); grid.AddThemeConstantOverride("v_separation", 8);
        scroll.AddChild(grid);
        var ids = tabs.Items(tabs.State.Selected);
        foreach (int selected in ids)
        {
            var cell = new Control { CustomMinimumSize = new(120, 100), MouseFilter = Control.MouseFilterEnum.Pass, TooltipText = LocalText.Format("ui.emote_id", ("id", (selected + 1).ToString())) };
            cell.AddChild(new EmoteArt { EmoteId = selected, Position = new(10, 0), Size = new(100, 100), ClipArea = scroll });
            var star = new TextureButton
            {
                TextureNormal = tabs.State.Favorites.Contains(selected) ? favoriteIcon : favoriteOffIcon,
                IgnoreTextureSize = true, StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
                Position = new(90, 70), Size = new(30, 30), TooltipText = LocalText.Get("category.favorites"),
                MouseFilter = Control.MouseFilterEnum.Stop
            };
            cell.AddChild(star);
            star.Pressed += () =>
            {
                if (moved) return;
                tabs.ToggleFavorite(selected);
                star.TextureNormal = tabs.State.Favorites.Contains(selected) ? favoriteIcon : favoriteOffIcon;
                if (tabs.State.Selected == TabSettings.Starred) BuildGrid();
                BuildTabs();
            };
            grid.AddChild(cell);
            cell.GuiInput += e =>
            {
                if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } && !moved)
                    if (transport.Publish(selected)) CloseMenus();
            };
        }
    }
    private void BuildTabs()
    {
        int offset = tabsScroll.ScrollVertical; ClearChildren(tabsScroll);
        var list = new VBoxContainer(); list.AddThemeConstantOverride("separation", 8); tabsScroll.AddChild(list);
        foreach (string id in tabs.VisibleTabs)
        {
            var cell = new Panel { CustomMinimumSize = new(64, 82), MouseFilter = Control.MouseFilterEnum.Pass, TooltipText = LocalText.Format("ui.category_tip", ("name", tabs.Name(id)), ("count", tabs.Items(id).Count().ToString())) };
            var box = Box(new("222222"), 10, 3); box.BorderColor = new(id == tabs.State.Selected ? "eeeeee" : "898989");
            cell.AddThemeStyleboxOverride("panel", box);
            if (id == TabSettings.Starred)
            {
                cell.AddChild(new TextureRect
                {
                    Texture = favoriteIcon, Position = new(11, 7), Size = new(42, 42),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                });
            }
            else cell.AddChild(new EmoteArt { EmoteId = tabs.Groups[id][0], Position = new(3, 1), Size = new(58, 54), ClipArea = tabsScroll });
            var number = LabelAt(tabs.Name(id), new(3, 55), new(58, 25), 12); number.HorizontalAlignment = HorizontalAlignment.Center; number.AutowrapMode = TextServer.AutowrapMode.Arbitrary; cell.AddChild(number);
            list.AddChild(cell);
            cell.GuiInput += e =>
            {
                if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } && !moved)
                {
                    tabs.Select(id); BuildGrid(); BuildTabs();
                }
            };
        }
        Callable.From(() => tabsScroll.ScrollVertical = offset).CallDeferred();
    }
    private Control? hostedSettings;
    private bool HostedSettingsVisible => GodotObject.IsInstanceValid(hostedSettings) && hostedSettings!.IsVisibleInTree();
    internal TabSettings Preferences => tabs;

    private void ObserveSettingsMenu(Node node)
    {
        if (node is Control control && node.GetType().FullName == "STS2RitsuLib.Settings.RitsuModSettingsSubmenu")
            hostedSettings = control;
    }

    internal void ApplyDuration(double value)
    {
        tabs.State.MessageDuration = Math.Clamp(value, .1, 3600);
        settings.GetNode<SpinBox>("MessageDuration").SetValueNoSignal(tabs.State.MessageDuration);
        if (messages.Count > 0) expires = clock + tabs.State.MessageDuration;
    }

    internal void RefreshCategories() { BuildTabs(); BuildGrid(); }

    private void BuildSettings() => PopulateCategories(settingsScroll);
    private void PopulateCategories(ScrollContainer container)
    {
        int offset = container.ScrollVertical; ClearChildren(container);
        var list = new VBoxContainer(); container.AddChild(list);
        foreach (string id in tabs.State.Order)
        {
            var row = new HBoxContainer { CustomMinimumSize = new(410, 54) }; list.AddChild(row);
            var enabled = new CheckBox { Text = tabs.Name(id), TooltipText = tabs.Name(id), ButtonPressed = !tabs.State.Disabled.Contains(id), CustomMinimumSize = new(116, 50) };
            enabled.AddThemeFontSizeOverride("font_size", 14); enabled.ClipText = true; row.AddChild(enabled);
            row.AddChild(new EmoteArt { EmoteId = tabs.Groups[id][0], CustomMinimumSize = new(52, 50), ClipArea = container });
            var count = LabelAt(LocalText.Format("ui.count", ("count", tabs.Items(id).Count().ToString())), Vector2.Zero, new(70, 40), 16); count.CustomMinimumSize = new(70, 40); row.AddChild(count);
            foreach (int direction in new[] { -1, 1 })
            {
                var arrow = new Button { Text = direction == -1 ? "↑" : "↓", CustomMinimumSize = new(54, 48), Disabled = direction == -1 ? id == tabs.State.Order[0] : id == tabs.State.Order[^1] };
                row.AddChild(arrow);
                arrow.Pressed += () => { tabs.Move(id, direction); BuildTabs(); PopulateCategories(container); };
            }
            enabled.Toggled += value => { tabs.Enable(id, value); BuildTabs(); BuildGrid(); };
        }
        Callable.From(() => container.ScrollVertical = offset).CallDeferred();
    }
    private static StyleBoxFlat Box(Color color, int radius, int border = 0) => new()
    {
        BgColor = color, CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
        CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius, BorderColor = Colors.Black,
        BorderWidthLeft = border, BorderWidthRight = border, BorderWidthTop = border, BorderWidthBottom = border
    };
    private static Panel Menu(Vector2 size)
    {
        var panel = new Panel { Size = size, Visible = false };
        panel.AddThemeStyleboxOverride("panel", Box(new("222222"), 24)); return panel;
    }
    private static Label LabelAt(string text, Vector2 position, Vector2 size, int fontSize)
    {
        var label = new Label { TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, Text = text, Position = position, MouseFilter = Control.MouseFilterEnum.Ignore, Size = size };
        NativeFonts.Apply(label);
        label.AddThemeConstantOverride("outline_size", 0);
        label.AddThemeFontSizeOverride("font_size", fontSize); return label;
    }
    private void StopDragging() { dragging = false; dragScroll = null; }
    private void CloseMenus() { picker.Hide(); phrases.Hide(); settings.Hide(); StopDragging(); CancelCapture(); }
    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut) { chat?.Hide(); peerNames?.Hide(); StopDragging(); moved = false; }
    }
    private string BindingText(bool chatBinding) => LocalText.Format(chatBinding ? "ui.chat_key" : "ui.key",
        ("key", chatBinding ? tabs.State.ChatKey : tabs.State.PingKey));
    private void BeginCapture(Button button, bool chatBinding)
    {
        CancelCapture();
        captureButton = button;
        bindingChat = chatBinding;
        button.Text = LocalText.Get("ui.capture");
    }
    private void CancelCapture()
    {
        if (GodotObject.IsInstanceValid(captureButton)) captureButton!.Text = BindingText(bindingChat);
        captureButton = null;
    }
    public void OpenSettings() { CloseMenus(); pingOverlay.Cancel(); settings.Show(); root.Show(); BuildSettings(); }
    internal bool OtherChatOwnsEnter() =>
        GetTree().Root.GetNodeOrNull<Control>("LanConnectRoomChatOverlay/RoomChatOverlayRoot")?.IsVisibleInTree() == true ||
        GetParent().GetChildren().Any(node => node is CanvasLayer { Visible: true } && node.GetType().FullName == "Typing.ChatPanel");

    private bool OpenChat()
    {
        if (!GetWindow().HasFocus() || !root.Visible || SessionContext.Key == null || chat.Visible ||
            picker.Visible || phrases.Visible || settings.Visible || HostedSettingsVisible || pingOverlay.Active ||
            GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return false;
        chat.Text = "";
        chat.PlaceholderText = LocalText.Get("ui.chat");
        chat.Show();
        chat.GrabFocus();
        pingOverlay.Hide();
        return true;
    }
    public override void _Input(InputEvent e)
    {
        if (GetWindow().HasFocus() && GodotObject.IsInstanceValid(captureButton) && captureButton!.IsVisibleInTree() && e is InputEventKey { Pressed: true, Echo: false } key)
        {
            var binding = key.Keycode.ToString();
            if (key.Keycode != Key.Escape && binding != (bindingChat ? tabs.State.PingKey : tabs.State.ChatKey))
            {
                if (bindingChat) tabs.State.ChatKey = binding;
                else tabs.State.PingKey = binding;
                tabs.Save();
            }
            CancelCapture(); keyButton.Text = BindingText(false); chatKeyButton.Text = BindingText(true);
            GetViewport().SetInputAsHandled(); return;
        }
        if (chat.Visible && e is InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            chat.Hide();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (e is InputEventKey { Pressed: true, Echo: false } enter && Enum.TryParse<Key>(tabs.State.ChatKey, out var bindingKey) &&
            (enter.Keycode == bindingKey || (bindingKey == Key.Enter && enter.Keycode == Key.KpEnter)) &&
            (!enter.AltPressed || bindingKey == Key.Alt) && (!enter.CtrlPressed || bindingKey == Key.Ctrl) &&
            (bindingKey != Key.Enter || !OtherChatOwnsEnter()) && (!enter.ShiftPressed || bindingKey == Key.Shift) && (!enter.MetaPressed || bindingKey == Key.Meta) && OpenChat())
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!root.Visible || (!picker.Visible && !phrases.Visible && !settings.Visible)) return;
        if (e is InputEventKey { Keycode: Key.Escape, Pressed: true }) { CloseMenus(); GetViewport().SetInputAsHandled(); return; }
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse)
        {
            if (mouse.Pressed)
            {
                moved = false; dragStart = mouse.Position;
                // Scrollbars own their complete press/motion/release sequence. Content dragging
                // must not consume a scrollbar release, or the native grabber stays attached.
                dragScroll = new[] { scroll, tabsScroll, settingsScroll }.FirstOrDefault(x => x.IsVisibleInTree() && x.GetGlobalRect().HasPoint(dragStart)
                    && !(x.GetVScrollBar().IsVisibleInTree() && x.GetVScrollBar().GetGlobalRect().HasPoint(dragStart))
                    && !(x.GetHScrollBar().IsVisibleInTree() && x.GetHScrollBar().GetGlobalRect().HasPoint(dragStart)));
                dragging = dragScroll != null;
                scrollStart = dragScroll?.ScrollVertical ?? 0;
                var open = picker.Visible ? picker : settings.Visible ? settings : phrases;
                if (!open.GetGlobalRect().HasPoint(dragStart)) { CloseMenus(); GetViewport().SetInputAsHandled(); }
            }
            else { bool wasContentDrag = dragging && moved; StopDragging(); if (wasContentDrag) GetViewport().SetInputAsHandled(); }
        }
        if (e is InputEventMouseMotion motion && dragging)
        {
            if ((motion.ButtonMask & MouseButtonMask.Left) == 0) { StopDragging(); return; }
            float dy = (motion.Position.Y - dragStart.Y) / root.Scale.Y;
            if (Mathf.Abs(dy) > 6) moved = true;
            if (moved && dragScroll != null) { dragScroll.ScrollVertical = scrollStart - (int)dy; GetViewport().SetInputAsHandled(); }
        }
    }
    public override void _Process(double delta)
    {
        if (uiLanguage != LocalText.Language || fontLanguage != NativeFonts.Language) RefreshLanguage();
        clock += delta;
        var run = RunManager.Instance;
        var current = SessionContext.Key;
        if (!ReferenceEquals(current, lastRun)) { chat.Hide(); ClearMessages(); CloseMenus(); pingOverlay.Cancel(); lastRun = current; }
        root.Visible = current != null || settings.Visible;
        emojiButton.Visible = phraseButton.Visible = pinButton.Visible = chatButton.Visible = current != null && !settings.Visible;
        pingOverlay.Visible = !HostedSettingsVisible && !chat.Visible && current != null && !settings.Visible && !picker.Visible && !phrases.Visible;
        var viewport = GetViewport().GetVisibleRect().Size;
        float scale = Mathf.Min(viewport.X / 1920, viewport.Y / 1080);
        root.Scale = Vector2.One * scale;
        var size = viewport / scale; root.Size = size;
        float top = 100;
        var bar = NRun.Instance?.GlobalUi.TopBar;
        if (bar != null)
        {
            foreach (var button in new Control[] { bar.Map, bar.Pause })
                if (GodotObject.IsInstanceValid(button)) top = Mathf.Max(top, (button.GetGlobalTransformWithCanvas() * button.Size).Y / scale + 12);
        }
        emojiButton.Position = new(size.X - 76, top);
        phraseButton.Position = new(size.X - 76, top + 94);
        pinButton.Position = new(size.X - 76, top + 168);
        chat.Position = new(size.X - chat.Size.X - 100, size.Y - 288);
        chatButton.Position = pinButton.Position + new Vector2(0, 74);
        pingOverlay.Size = size;
        picker.Position = new(size.X - picker.Size.X, 0);
        phrases.Position = new(size.X - phrases.Size.X, 0);
        settings.Position = (size - settings.Size) / 2;
        if (layoutSize != size || layoutTop != emojiButton.Position.Y) { layoutSize = size; layoutTop = emojiButton.Position.Y; ArrangeMessages(false); }
        transport.Tick(clock);
        if (picker.IsVisibleInTree()) UpdatePeerStatus();
        if (messages.Count > 0)
        {
            if (clock >= expires) ClearMessages();
            else
            {
                float fade = (float)Math.Clamp((expires - clock) / .5, 0, 1);
                foreach (var row in messages)
                {
                    var bubble = row.GetChild<SpeechBubble>(0);
                    bool hovered = bubble.GetGlobalRect().HasPoint(bubble.GetGlobalMousePosition());
                    row.Modulate = new Color(1, 1, 1, fade * (hovered ? .3f : 1f));
                }
            }
        }
    }
    private void UpdatePeerStatus()
    {
        var current = (Category: tabs.State.Selected, Language: uiLanguage, Count: transport.PeerCount);
        if (current != displayedStatus)
        {
            displayedStatus = current;
            status.Text = LocalText.Format("ui.connected", ("name", tabs.Name(current.Category)), ("count", current.Count.ToString()));
        }
        if (!peerNames.Visible) return;
        var connected = transport.ConnectedPeers;
        if (!connected.SequenceEqual(tooltipPeers) || clock >= nextPeerNames || peerNames.Text.Length == 0)
        {
            tooltipPeers = connected; nextPeerNames = clock + 1;
            var service = SessionContext.Service;
            peerNames.Text = connected.Length == 0 || service == null ? LocalText.Get("ui.connected_none")
                : LocalText.Get("ui.connected_names") + "\n" + string.Join("\n", connected.Select(id => PlatformUtil.GetPlayerNameRaw(service.Platform, id).Replace('\r', ' ').Replace('\n', ' ')));
            peerNames.Size = new Vector2(360, peerNames.GetCombinedMinimumSize().Y);
        }
    }
    private void ShowMessage(ulong sender, int id)
        => ShowMessageCore(sender, id, null);
    private void ShowMessageCore(ulong sender, int id, PingText? message)
    {
        var service = SessionContext.Service; var character = SessionContext.Character(sender);
        if (service == null || character == null) return;
        bool showName = service.Type.IsMultiplayer();
        string name = showName ? PlatformUtil.GetPlayerNameRaw(service.Platform, sender) : "";
        var row = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Size = new(364, id < Protocol.EmoteCount ? 198 : message == null ? 94 : 118) };
        if (id < Protocol.EmoteCount)
        {
            var bubble = new SpeechBubble { Position = new(186, 0), Size = new(156, 166), Fill = character.MapDrawingColor };
            row.AddChild(bubble);
            bubble.AddChild(new EmoteArt { EmoteId = id, Position = new(3, 3), Size = new(150, 150) });
            var label = LabelAt(name, new(144, 167), new(212, 28), 18);
            label.Visible = showName;
            label.AddThemeColorOverride("font_color", PingText.ReadableColor(character.MapDrawingColor));
            label.HorizontalAlignment = HorizontalAlignment.Right;
            label.AddThemeConstantOverride("outline_size", 0);
            row.AddChild(label);
        }
        else
        {
            message ??= new PingText(Phrases[id - Protocol.EmoteCount]);
            var rich = PingText.Label(new(232, 86));
            float glyph = rich.GetThemeFont("normal_font").GetStringSize("字", HorizontalAlignment.Left, -1, 22).X;
            float padding = 1.5f * glyph;
            float width = Math.Max(7 * glyph, message.Lines.Max(line => rich.GetThemeFont("normal_font").GetStringSize(line, HorizontalAlignment.Left, -1, 22).X)) + 2 * padding;
            float height = Math.Max(38, message.Lines.Length * 30);
            var bubble = new SpeechBubble { Position = new(0, 6), Size = new(width, height + 15), Outline = true }; row.AddChild(bubble);
            rich.Position = new(padding, 9); rich.Size = new(width - 2 * padding, height); row.AddChild(rich); message.Fill(rich, Colors.Black, interactive: true);
            row.Size = new(width + 112, Math.Max(94, height + 29));
            row.AddChild(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Texture = character.IconTexture, Position = new(width + 28, 0), StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore, Size = new(56, 56) });
            var label = LabelAt(name, new(width, 60), new(112, 28), 16); label.HorizontalAlignment = HorizontalAlignment.Center;
            label.Visible = showName;
            label.AddThemeColorOverride("font_color", PingText.ReadableColor(character.MapDrawingColor));
            label.AddThemeConstantOverride("outline_size", 0); row.AddChild(label);
        }
        root.AddChild(row); messages.Add(row);
        // Put menus over messages as well as the vanilla top-right controls.
        root.MoveChild(picker, -1); root.MoveChild(phrases, -1);
        root.MoveChild(settings, -1);
        root.MoveChild(pingOverlay, -1);
        expires = clock + tabs.State.MessageDuration;
        row.Position = new(layoutSize.X - 100 - row.Size.X + 30, MessageBottom - row.Size.Y);
        ArrangeMessages(true);
    }
    private void ArrangeMessages(bool animate)
    {
        while (messages.Count > 0 && messages.Sum(x => x.Size.Y) + (messages.Count - 1) * 8 > MessageBottom - emojiButton.Position.Y) RemoveOldest();
        float y = MessageBottom;
        for (int i = messages.Count - 1; i >= 0; i--)
        {
            var row = messages[i]; y -= row.Size.Y;
            var position = new Vector2(layoutSize.X - 100 - row.Size.X, y); y -= 8;
            row.Modulate = Colors.White;
            if (motions.Remove(row, out var old)) old.Kill();
            if (!animate) { row.Position = position; continue; }
            var tween = CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(row, "position", position, .18); motions[row] = tween;
        }
    }
    private void RemoveOldest() { var row = messages[0]; if (motions.Remove(row, out var tween)) tween.Kill(); messages.RemoveAt(0); row.Hide(); row.QueueFree(); }
    private void ClearMessages() { while (messages.Count > 0) RemoveOldest(); }
    private float MessageBottom => layoutSize.Y - 300;
    public override void _ExitTree() { GetTree().NodeAdded -= ObserveSettingsMenu; Instance = null; transport.Dispose(); }
}
