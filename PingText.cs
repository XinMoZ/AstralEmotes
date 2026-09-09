using Godot;
namespace AstralEmotes;

// Text segments remain plain data: never interpolate player names into BBCode.
public sealed record PingText(string Prefix, string Name = "", string Suffix = "", Color? NameColor = null)
{
    public static readonly Color Yellow = new("d49a00");
    public string Plain => Prefix + Name + Suffix;
    public static implicit operator PingText(string plain) => new(plain);
    public void Fill(RichTextLabel label, Color baseColor)
    {
        label.Clear(); label.PushParagraph(HorizontalAlignment.Center); label.PushColor(baseColor); label.AddText(Prefix);
        label.PushColor(NameColor ?? Yellow); label.AddText(Name); label.Pop();
        label.AddText(Suffix); label.Pop(); label.Pop();
    }
    public static RichTextLabel Label(Vector2 size)
    {
        var label = new RichTextLabel { BbcodeEnabled = false, ScrollActive = false, MouseFilter = Control.MouseFilterEnum.Ignore, Size = size, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("normal_font_size", 22);
        label.AddThemeFontOverride("normal_font", label.GetThemeFont("font", "Label"));
        return label;
    }
}
