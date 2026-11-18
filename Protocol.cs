using System.Buffers.Binary;

namespace AstralEmotes;

internal static class ChatPacket
{
    internal const int Channel = 5457230;
    internal const int Header = 12, MaxBytes = 80;
    private static readonly System.Text.UTF8Encoding Utf8 = new(false, true);

    internal static string Prepare(string text)
    {
        var result = new System.Text.StringBuilder();
        int bytes = 0;
        var elements = System.Globalization.StringInfo.GetTextElementEnumerator(text.Trim());
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();
            if (element.Any(char.IsControl)) continue;
            bytes += Utf8.GetByteCount(element);
            if (bytes > MaxBytes) break;
            result.Append(element);
        }
        return result.ToString().TrimEnd();
    }

    internal static byte[] Encode(string text, ulong nonce)
    {
        var packet = new byte[Header + Utf8.GetByteCount(text)];
        "AEC\u0001"u8.CopyTo(packet);
        BinaryPrimitives.WriteUInt64LittleEndian(packet.AsSpan(4), nonce);
        Utf8.GetBytes(text, packet.AsSpan(Header));
        return packet;
    }

    internal static bool Decode(byte[] packet, ulong nonce, out string text)
    {
        text = "";
        if (packet.Length <= Header || packet.Length > Header + MaxBytes ||
            !packet.AsSpan(0, 4).SequenceEqual("AEC\u0001"u8) ||
            BinaryPrimitives.ReadUInt64LittleEndian(packet.AsSpan(4)) != nonce) return false;
        try { text = Utf8.GetString(packet, Header, packet.Length - Header).Trim(); }
        catch (System.Text.DecoderFallbackException) { return false; }
        return text.Length > 0 && !text.Any(char.IsControl);
    }
}

// No INetMessage implementation: optional mods must not change the game's message table.
public static class Protocol
{
    public const int EmoteCount = 503;
    private const int LegacyEmoteCount = 483;
    public const int Count = EmoteCount + 16;
    public const int Size = 16;
    public static byte[] Encode(byte kind, ushort emote, ulong nonce)
    {
        var bytes = new byte[Size];
        "SEM1"u8.CopyTo(bytes);
        bytes[4] = 2;
        bytes[5] = kind;
        // Reserve the original 483..498 wire IDs for phrases forever.
        ushort wire = kind == 2 && emote < Count ? (ushort)(emote >= EmoteCount ? LegacyEmoteCount + emote - EmoteCount : emote >= LegacyEmoteCount ? emote + 16 : emote) : emote;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(6), wire);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(8), nonce);
        return bytes;
    }
    public static bool Decode(ReadOnlySpan<byte> bytes, out byte kind, out ushort emote, out ulong nonce)
    {
        kind = 0; emote = 0; nonce = 0;
        if (bytes.Length != Size || !bytes[..4].SequenceEqual("SEM1"u8) || bytes[4] != 2)
            return false;
        kind = bytes[5]; emote = BinaryPrimitives.ReadUInt16LittleEndian(bytes[6..]);
        nonce = BinaryPrimitives.ReadUInt64LittleEndian(bytes[8..]);
        bool valid = kind <= 2 && (kind == 2 ? emote < Count : emote == 0);
        if (valid && kind == 2) emote = (ushort)(emote >= LegacyEmoteCount + 16 ? emote - 16 : emote >= LegacyEmoteCount ? EmoteCount + emote - LegacyEmoteCount : emote);
        return valid;
    }
}
