using Godot;
namespace AstralEmotes;

public sealed record TextPart(string Text, Color? Color = null);
// Names remain plain data, never BBCode.
public sealed record PingText(string Prefix, string Name = "", string Suffix = "", Color? NameColor = null)
{
    public static readonly Color Yellow = new("d49a00");
    public TextPart[]? Parts { get; init; }
    private IEnumerable<TextPart> Segments => Parts ?? [new(Prefix), new(Name, NameColor ?? Yellow), new(Suffix)];
    public string Plain => string.Concat(Segments.Select(x => x.Text));
    public static implicit operator PingText(string plain) => new(plain);
    public string[] Lines => MessageLayout.Lines(Plain);
    public void Fill(RichTextLabel label, Color baseColor)
    {
        label.Clear(); label.PushParagraph(HorizontalAlignment.Center); label.PushColor(baseColor);
        var parts = Segments.ToArray(); int offset = 0;
        string[] lines = Lines;
        for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            string line = lines[lineIndex];
            bool truncated = lineIndex == 1 && line.EndsWith("......") && string.Concat(lines) != Plain.Replace('\r', ' ').Replace('\n', ' ');
            int length = line.Length - (truncated ? 6 : 0), end = offset + length, start = 0;
            foreach (var part in parts)
            {
                int from = Math.Max(offset, start), to = Math.Min(end, start + part.Text.Length);
                if (to > from)
                {
                    label.PushColor(part.Color is { } color ? (baseColor.V < .5f ? ReadableColor(color) : color) : baseColor);
                    label.AddText(part.Text.Substring(from - start, to - from).Replace('\r', ' ').Replace('\n', ' '));
                    label.Pop();
                }
                start += part.Text.Length;
            }
            if (truncated) label.AddText("......");
            offset += length;
            if (lineIndex + 1 < lines.Length) label.AddText("\n");
        }
        label.Pop(); label.Pop();
    }
    // Limit relative luminance for at least 4.5:1 contrast on the light bubble, preserving hue.
    public static Color ReadableColor(Color color)
    {
        static float Linear(float c) => c <= .04045f ? c / 12.92f : MathF.Pow((c + .055f) / 1.055f, 2.4f);
        float Luminance(Color c) => .2126f * Linear(c.R) + .7152f * Linear(c.G) + .0722f * Linear(c.B);
        while (Luminance(color) > .16f) color = new Color(color.R * .96f, color.G * .96f, color.B * .96f, color.A);
        return color;
    }
    public static RichTextLabel Label(Vector2 size)
    {
        var label = new RichTextLabel { BbcodeEnabled = false, ScrollActive = false, MouseFilter = Control.MouseFilterEnum.Ignore, Size = size, AutowrapMode = TextServer.AutowrapMode.Off };
        label.AddThemeConstantOverride("outline_size", 0);
        label.AddThemeFontSizeOverride("normal_font_size", 22);
        label.AddThemeFontOverride("normal_font", label.GetThemeFont("font", "Label"));
        return label;
    }
}
