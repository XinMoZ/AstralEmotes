using System.Buffers.Binary;

namespace AstralEmotes;

// No INetMessage implementation: optional mods must not change the game's message table.
public static class Protocol
{
    public const int EmoteCount = 483;
    public const int Count = EmoteCount + 10;
    public const int Size = 16;
    public static byte[] Encode(byte kind, ushort emote, ulong nonce)
    {
        var bytes = new byte[Size];
        "SEM1"u8.CopyTo(bytes);
        bytes[4] = 2;
        bytes[5] = kind;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(6), emote);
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
        return kind <= 2 && (kind == 2 ? emote < Count : emote == 0);
    }
}
