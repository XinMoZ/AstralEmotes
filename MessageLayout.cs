using System.Globalization;
using System.Text;
namespace AstralEmotes;

public static class MessageLayout
{
    public static string[] Lines(string text)
    {
        text = text.Replace('\r', ' ').Replace('\n', ' ');
        if (Encoding.UTF8.GetByteCount(text) <= 40) return [text];

        // At most 80 complete one-byte graphemes can fit in the two lines.
        Span<int> ends = stackalloc int[81];
        Span<int> bytes = stackalloc int[81];
        ends[0] = bytes[0] = 0;
        int count = 0;
        while (ends[count] < text.Length)
        {
            int start = ends[count];
            int length = StringInfo.GetNextTextElementLength(text.AsSpan(start));
            int total = bytes[count] + Encoding.UTF8.GetByteCount(text.AsSpan(start, length));
            if (total > 80) break;
            count++;
            ends[count] = start + length;
            bytes[count] = total;
        }

        bool truncated = ends[count] < text.Length;
        while (count > 0)
        {
            int total = bytes[count] + (truncated ? 6 : 0);
            int best = -1, difference = int.MaxValue;
            for (int i = 1; total <= 80 && i < count; i++)
            {
                int a = bytes[i], b = total - a;
                int delta = Math.Abs(a - b);
                if (a <= 40 && b <= 40 && delta < difference) { best = i; difference = delta; }
            }
            if (best >= 0) return [text[..ends[best]], text[ends[best]..ends[count]] + (truncated ? "......" : "")];
            count--;
            truncated = true;
        }
        return ["......"];
    }
}
