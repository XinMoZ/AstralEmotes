using Godot;
namespace AstralEmotes;

public partial class PingOverlay : Control
{
    private readonly EmoteTransport transport;
    private readonly TabSettings settings;
    private bool toggled, swallowRelease;
    private PingSignal[] options = [];
    private Vector2 center;
    private int selected = -1;
    private readonly RichTextLabel preview = PingText.Label(new(450, 54));
    private readonly StyleBoxFlat iconBox = new() { BgColor = new Color(.12f,.12f,.12f,.64f), BorderColor = Colors.White, BorderWidthLeft = 3, BorderWidthRight = 3, BorderWidthTop = 3, BorderWidthBottom = 3, CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8, ShadowColor = new Color(0,0,0,.45f), ShadowSize = 4, ShadowOffset = new(1,5) };
    public bool Active => toggled || options.Length > 0;
    public PingOverlay(EmoteTransport transport, TabSettings settings)
    {
        this.transport = transport; this.settings = settings;
        MouseFilter = MouseFilterEnum.Ignore;
    }
    public override void _Ready()
    {
        AddChild(preview);
        preview.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = Colors.Black, ContentMarginLeft = 16, ContentMarginRight = 16, ContentMarginTop = 8, ContentMarginBottom = 8, CornerRadiusTopLeft = 12, CornerRadiusTopRight = 12, CornerRadiusBottomLeft = 12, CornerRadiusBottomRight = 12 });
    }
    public void Toggle() { if (GetWindow().HasFocus()) Switch(); }
    private void Switch() { bool next = !Active; Cancel(); toggled = next; }
    public void Cancel() { toggled = false; options = []; selected = -1; preview.Hide(); QueueRedraw(); }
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
            if (!key.Echo && key.Pressed) Switch();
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
        center = new(Math.Clamp(center.X, 154, Math.Max(154, Size.X - 154)), Math.Clamp(center.Y, 220, Math.Max(220, Size.Y - 154)));
        toggled = true;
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
            if (offset.Length() is >= 35 and <= 154)
            {
                double angle = Math.Atan2(offset.X, -offset.Y);
                if (angle < 0) angle += Math.Tau;
                selected = (int)Math.Floor(angle / (Math.Tau / options.Length) + .5) % options.Length;
            }
            PingText? text = selected >= 0 ? PingTargets.Describe(PingTargets.Local, options[selected]) : new(LocalText.Get("ui.choose_ping"));
            (text ?? new PingText(LocalText.Get("ui.invalid"))).Fill(preview, Colors.White); preview.Size = new(450, 54);
            preview.Position = new(Math.Clamp(center.X - 225, 0, Math.Max(0, Size.X - 450)), center.Y - 206); preview.Show();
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
            DrawTextureRect(PingIcons.Pin(valid), new Rect2(GetLocalMousePosition() + new Vector2(-28, -85), new(56, 79)), false); return;
        }
        DrawCircle(center, 148, new Color(.7f, .7f, .7f, .17f));
        DrawCircle(center, 119, new Color(0, 0, 0, .16f));
        DrawArc(center, 148, 0, Mathf.Tau, 120, new Color(1, 1, 1, .72f), 2, true);
        DrawArc(center, 119, 0, Mathf.Tau, 100, new Color(1, 1, 1, .55f), 2, true);
        DrawCircle(center, 34, new Color(0, 0, 0, .16f));
        DrawArc(center, 34, 0, Mathf.Tau, 50, new Color(1,1,1,.65f), 2, true);
        for (int i = 0; i < options.Length; i++)
        {
            float a = -Mathf.Pi / 2 + Mathf.Tau * i / options.Length, half = Mathf.Pi / options.Length;
            if (selected == i)
            {
                var glowCenter = center + Vector2.FromAngle(a) * 105;
                DrawTextureRect(PingIcons.Glow(), new Rect2(glowCenter - new Vector2(105,105), new(210,210)), false);
            }
            DrawLine(center + Vector2.FromAngle(a - half) * 35, center + Vector2.FromAngle(a - half) * 148, new Color(1, 1, 1, .65f), 2, true);
            Vector2 p = center + Vector2.FromAngle(a) * 106;
            DrawStyleBox(iconBox, new Rect2(p - new Vector2(34, 34), new(68, 68)));
            DrawTextureRect(PingIcons.Get(options[i].Kind), new Rect2(p - new Vector2(27, 27), new(54, 54)), false);
        }
    }
}
