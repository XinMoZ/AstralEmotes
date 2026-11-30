// Engine-facing adapters only. Framing, routing, rate limits and delivery use production code.
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Multiplayer.Transport.ENet;

namespace Godot { public static class Time { public static ulong GetTicksMsec() => 1000; } }
namespace MegaCrit.Sts2.Core.Multiplayer.Transport { public enum NetTransferMode { Reliable } }
namespace MegaCrit.Sts2.Core.Multiplayer.Transport.ENet
{
    public class ENetClient
    {
        public ulong NetId = 2, HostNetId = 1;
        public List<byte[]> Sent = new();
        public void SendMessageToHost(byte[] bytes, int length, NetTransferMode mode) => Sent.Add(bytes);
    }
    public class ENetHost
    {
        public ulong NetId = 1;
        public List<(ulong,byte[])> Sent = new();
        public void SendMessageToClient(ulong id, byte[] bytes, int length, NetTransferMode mode) => Sent.Add((id,bytes));
    }
}
namespace MegaCrit.Sts2.Core.Multiplayer
{
    public class NetHostGameService : Runs.NetService { public ENetHost NetHost = new(); }
    public class NetClientGameService : Runs.NetService { public ENetClient NetClient = new();
        public Action<Messages.Lobby.InitialGameInfoMessage, ulong>? InitialInfo;
        public void RegisterMessageHandler<T>(Action<T, ulong> handler) =>
            InitialInfo += (msg, sender) => handler((T)(object)msg, sender); }
}
namespace MegaCrit.Sts2.Core.Multiplayer.Game
{
    public class JoinFlow { public NetClientGameService NetService { get; init; } = new(); }
}
namespace MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby
{
    public struct InitialGameInfoMessage { public List<string>? otherMods; }
}
