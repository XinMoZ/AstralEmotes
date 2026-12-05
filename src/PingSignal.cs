using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
namespace AstralEmotes;

public enum PingKind : ushort
{
    HandCard = 1, Potion, Relic, DeckCard, Gold, Draw, Discard, Exhaust,
    Heal, Cards, Energy, EnemyCaution, EnemySolve, EnemyFocus,
    MapCaution, MapLike, MapMove, MapFight, EventOption, TreasureRelic,
    ShopCard, ShopPotion, ShopRelic, DrawCard, DiscardCard, ExhaustCard, RewardCard, SelfPower, EnemyPower, RewardPotion, RewardRelic, RewardRemoval, ShopRemoval,
    RewardGold, RewardCardOffer, RewardStolenCard, Orb, Ally, RestOption, Boss, SelfEnergy, HandCardInstance, PotionCard
}

// Fixed numeric identifiers only. Names and counts always come from local game state.
public readonly record struct PingSignal(PingKind Kind, ulong Target, ulong Context, ulong Model)
{
    public const int Size = 40;
    public static ulong Hash(string value) => BinaryPrimitives.ReadUInt64LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    public byte[] Encode(ulong nonce)
    {
        var data = new byte[Size];
        Protocol.Encode(0, 0, nonce).CopyTo(data, 0);
        data[5] = 3;
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(6), (ushort)Kind);
        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(16), Target);
        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(24), Context);
        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(32), Model);
        return data;
    }
    public static bool Decode(ReadOnlySpan<byte> data, out PingSignal ping, out ulong nonce)
    {
        ping = default; nonce = 0;
        if (data.Length != Size || !data[..4].SequenceEqual("SEM1"u8) || data[4] != 2 || data[5] != 3) return false;
        var kind = (PingKind)BinaryPrimitives.ReadUInt16LittleEndian(data[6..]);
        if (!Enum.IsDefined(kind)) return false;
        nonce = BinaryPrimitives.ReadUInt64LittleEndian(data[8..]);
        ping = new(kind, BinaryPrimitives.ReadUInt64LittleEndian(data[16..]), BinaryPrimitives.ReadUInt64LittleEndian(data[24..]), BinaryPrimitives.ReadUInt64LittleEndian(data[32..]));
        return true;
    }
}
