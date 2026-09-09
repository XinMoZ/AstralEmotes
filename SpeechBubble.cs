using Godot;
namespace AstralEmotes;
public partial class SpeechBubble : Control
{
    public Color Fill { get; set; } = Colors.White;
    public bool Outline { get; set; }
    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; QueueRedraw(); }
    public override void _Draw()
    {
        using var style = new StyleBoxFlat
        {
            BgColor = Fill, CornerRadiusTopLeft = 16, CornerRadiusTopRight = 16,
            CornerRadiusBottomLeft = 16, CornerRadiusBottomRight = 16, BorderColor = Colors.Black,
            BorderWidthLeft = Outline ? 2 : 0, BorderWidthRight = Outline ? 2 : 0,
            BorderWidthTop = Outline ? 2 : 0, BorderWidthBottom = Outline ? 2 : 0
        };
        DrawStyleBox(style, new Rect2(Vector2.Zero, Size - new Vector2(0, 10)));
        Vector2[] tail = [new(Size.X - 31, Size.Y - 15), new(Size.X - 2, Size.Y), new(Size.X - 9, Size.Y - 24)];
        DrawColoredPolygon(tail, Fill);
        if (Outline) DrawPolyline([tail[0], tail[1], tail[2]], Colors.Black, 2, true);
    }
}
