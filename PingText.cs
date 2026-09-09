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
                    label.PushColor(part.Color ?? baseColor);
                    label.PushOutlineColor(Colors.Black); label.PushOutlineSize(part.Color.HasValue ? 1 : 0);
                    label.AddText(part.Text.Substring(from - start, to - from).Replace('\r', ' ').Replace('\n', ' '));
                    label.Pop(); label.Pop(); label.Pop();
                }
                start += part.Text.Length;
            }
            if (truncated) label.AddText("......");
            offset += length;
            if (lineIndex + 1 < lines.Length) label.AddText("\n");
        }
        label.Pop(); label.Pop();
    }
    public static RichTextLabel Label(Vector2 size)
    {
        var label = new RichTextLabel { BbcodeEnabled = false, ScrollActive = false, MouseFilter = Control.MouseFilterEnum.Ignore, Size = size, AutowrapMode = TextServer.AutowrapMode.Off };
        label.AddThemeFontSizeOverride("normal_font_size", 22);
        label.AddThemeFontOverride("normal_font", label.GetThemeFont("font", "Label"));
        return label;
    }
}
