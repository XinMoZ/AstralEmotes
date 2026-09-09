using System.Globalization;
using System.Text;
namespace AstralEmotes;

public static class MessageLayout
{
    // Preserve grapheme boundaries, including emoji and combining marks.
    public static string[] Lines(string text)
    {
        text = text.Replace('\r', ' ').Replace('\n', ' ');
        var elements = new List<string>();
        var iterator = StringInfo.GetTextElementEnumerator(text);
        while (iterator.MoveNext()) elements.Add(iterator.GetTextElement());
        int Bytes(IEnumerable<string> parts) => Encoding.UTF8.GetByteCount(string.Concat(parts));
        if (Bytes(elements) <= 40) return [text];
        bool truncated = Bytes(elements) > 80;
        if (truncated)
        {
            while (elements.Count > 0 && Bytes(elements) + 6 > 80) elements.RemoveAt(elements.Count - 1);
        }
        int best = -1, difference = int.MaxValue;
        while (best < 0 && elements.Count > 0)
        {
            for (int i = 1; i < elements.Count; i++)
            {
                int a = Bytes(elements.Take(i)), b = Bytes(elements.Skip(i)) + (truncated ? 6 : 0);
                if (a <= 40 && b <= 40 && Math.Abs(a - b) < difference) { best = i; difference = Math.Abs(a - b); }
            }
            if (best < 0) { elements.RemoveAt(elements.Count - 1); truncated = true; }
        }
        if (best < 0) return ["......"];
        return [string.Concat(elements.Take(best)), string.Concat(elements.Skip(best)) + (truncated ? "......" : "")];
    }
}
