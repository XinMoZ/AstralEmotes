using Godot;
namespace AstralEmotes;

public partial class PingOverlay : Control
{
    private readonly EmoteTransport transport;
    private readonly TabSettings settings;
    private bool toggled, held, swallowRelease;
    private PingSignal[] options = [];
    private Vector2 center;
    private int selected = -1;
    private readonly Label preview = new() { MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly StyleBoxFlat iconBox = new() { BgColor = new Color(.05f,.05f,.05f,.6f), BorderColor = Colors.White, BorderWidthLeft = 3, BorderWidthRight = 3, BorderWidthTop = 3, BorderWidthBottom = 3, CornerRadiusTopLeft = 7, CornerRadiusTopRight = 7, CornerRadiusBottomLeft = 7, CornerRadiusBottomRight = 7 };
    public bool Active => toggled || held || options.Length > 0;
    public PingOverlay(EmoteTransport transport, TabSettings settings)
    {
        this.transport = transport; this.settings = settings;
        MouseFilter = MouseFilterEnum.Ignore;
    }
    public override void _Ready()
    {
        AddChild(preview); preview.AddThemeFontSizeOverride("font_size", 22);
        preview.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = Colors.Black, ContentMarginLeft = 16, ContentMarginRight = 16, ContentMarginTop = 8, ContentMarginBottom = 8, CornerRadiusTopLeft = 12, CornerRadiusTopRight = 12, CornerRadiusBottomLeft = 12, CornerRadiusBottomRight = 12 });
    }
    public void Toggle() { if (!GetWindow().HasFocus()) return; toggled = !Active; held = false; options = []; }
    public void Cancel() { toggled = held = false; options = []; selected = -1; preview.Hide(); QueueRedraw(); }
    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut || what == NotificationWMWindowFocusOut) { Cancel(); swallowRelease = false; }
    }
    public override void _Input(InputEvent e)
        => HandleInput(e, GetWindow().HasFocus());
    internal void HandleInput(InputEvent e, bool focused)
    {
        if (!focused || !IsVisibleInTree()) { Cancel(); return; }
        if (e is InputEventKey key && Enum.TryParse<Key>(settings.State.PingKey, true, out var binding) && (key.Keycode == binding || key.PhysicalKeycode == binding))
        {
            if (!key.Echo) held = key.Pressed;
            GetViewport().SetInputAsHandled(); return;
        }
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } && swallowRelease)
        {
            swallowRelease = false; GetViewport().SetInputAsHandled(); return;
        }
        if (!Active) return;
        if (e is InputEventKey { Keycode: Key.Escape, Pressed: true } || e is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
        { Cancel(); GetViewport().SetInputAsHandled(); return; }
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
        GetViewport().SetInputAsHandled(); swallowRelease = true;
        if (options.Length > 0)
        {
            UpdateRadial(GetLocalMousePosition());
            if (selected >= 0) Send(options[selected]);
            Cancel(); return;
        }
        options = PingTargets.At(GetViewport().GuiGetHoveredControl()).Where(p => PingTargets.Resolve(PingTargets.Local, p) != null).ToArray();
        if (options.Length == 0) { Cancel(); return; }
        if (options.Length == 1) { Send(options[0]); Cancel(); return; }
        center = GetLocalMousePosition();
        center = new(Math.Clamp(center.X, 150, Math.Max(150, Size.X - 150)), Math.Clamp(center.Y, 180, Math.Max(180, Size.Y - 150)));
        held = false; toggled = true;
    }
    private void Send(PingSignal ping)
    {
        if (PingTargets.Resolve(PingTargets.Local, ping) == null || !transport.Publish(ping)) return;
        // The vanilla flavor signal performs only map VFX/audio, never a map vote/travel.
        if (ping.Kind is >= PingKind.MapCaution and <= PingKind.MapFight)
            PingTargets.SendMapEffect(ping);
    }
    public override void _Process(double delta)
    {
        if (!GetWindow().HasFocus() || !IsVisibleInTree() || PingTargets.Run == null) { Cancel(); return; }
        UpdateRadial(GetLocalMousePosition());
    }
    internal void UpdateRadial(Vector2 mouse)
    {
        selected = -1;
        if (options.Length > 0)
        {
            var offset = mouse - center;
            if (offset.Length() is >= 35 and <= 145)
            {
                double angle = Math.Atan2(offset.X, -offset.Y);
                if (angle < 0) angle += Math.Tau;
                selected = (int)Math.Floor(angle / (Math.Tau / options.Length) + .5) % options.Length;
            }
            string? text = selected >= 0 ? PingTargets.Resolve(PingTargets.Local, options[selected]) : "选择要发送的标记";
            preview.Text = text ?? "目标已失效"; preview.Size = new(450, 46);
            preview.Position = new(Math.Clamp(center.X - 225, 0, Math.Max(0, Size.X - 450)), center.Y - 176); preview.Show();
        }
        else preview.Hide();
        QueueRedraw();
    }
    public override void _Draw()
    {
        if (!Active) return;
        if (options.Length == 0)
        {
            bool valid = PingTargets.At(GetViewport().GuiGetHoveredControl()).Any(p => PingTargets.Resolve(PingTargets.Local, p) != null);
            Pin(GetLocalMousePosition() + new Vector2(16, -38), valid ? new("ffd328") : new("ff3790")); return;
        }
        DrawCircle(center, 142, new Color(0, 0, 0, .35f));
        DrawArc(center, 140, 0, Mathf.Tau, 100, new Color(1, 1, 1, .85f), 2, true);
        DrawArc(center, 108, 0, Mathf.Tau, 100, new Color(1, 1, 1, .6f), 2, true);
        DrawArc(center, 34, 0, Mathf.Tau, 50, Colors.White, 2, true);
        for (int i = 0; i < options.Length; i++)
        {
            float a = -Mathf.Pi / 2 + Mathf.Tau * i / options.Length, half = Mathf.Pi / options.Length;
            if (selected == i)
            {
                var polygon = new List<Vector2> { center };
                for (int j = 0; j <= 30; j++) polygon.Add(center + Vector2.FromAngle(a - half + half * 2 * j / 30) * 138);
                DrawColoredPolygon(polygon.ToArray(), new Color(1, .08f, .5f, .6f));
            }
            DrawLine(center + Vector2.FromAngle(a - half) * 35, center + Vector2.FromAngle(a - half) * 140, new Color(1, 1, 1, .65f), 2, true);
            Vector2 p = center + Vector2.FromAngle(a) * 95;
            DrawStyleBox(iconBox, new Rect2(p - new Vector2(26, 26), new(52, 52)));
            DrawTextureRect(PingIcons.Get(options[i].Kind), new Rect2(p - new Vector2(20, 20), new(40, 40)), false);
        }
    }
    private void Pin(Vector2 p, Color color)
    {
        DrawColoredPolygon([p + new Vector2(-16, 4), p + new Vector2(16, 4), p + new Vector2(0, 32)], Colors.White);
        DrawCircle(p, 20, Colors.White); DrawCircle(p, 17, color);
        DrawColoredPolygon([p + new Vector2(-13, 5), p + new Vector2(13, 5), p + new Vector2(0, 27)], color); DrawCircle(p, 7, Colors.White);
    }
}
