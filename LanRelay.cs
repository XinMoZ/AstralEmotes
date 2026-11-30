using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Multiplayer.Transport.ENet;

namespace AstralEmotes;

// Use the already negotiated reliable game channel. Only opted-in endpoints receive frames.
internal sealed class LanRelay
{
    private static ReadOnlySpan<byte> Magic => [255, 65, 83, 84, 82, 65, 76, 1];
    private static readonly ConditionalWeakTable<object, object> hosts = new();
    private static LanRelay? active;
    private readonly HashSet<ulong> clients = new();
    private readonly Dictionary<ulong, (ulong Window, int Count)> traffic = new();
    private object? service, session;
    private Action<ulong, byte[]>? receive;
    private Action<ulong>? forget;
    internal bool Available => service is NetHostGameService ||
        (service is NetClientGameService { NetClient: ENetClient client } && hosts.TryGetValue(client, out _));
    internal bool Enabled => service != null;

    internal void Bind(object? current, object? key, Action<ulong, byte[]> callback, Action<ulong> onDisconnect)
    {
        object? next = current switch
        {
            NetHostGameService { NetHost: ENetHost } => current,
            NetClientGameService { NetClient: ENetClient } => current,
            _ => null
        };
        if (!ReferenceEquals(service, next) || !ReferenceEquals(key, session))
        {
            clients.Clear();
            traffic.Clear();
        }
        service = next;
        session = key;
        receive = callback;
        forget = onDisconnect;
        active = this;
        if (service != null) clients.RemoveWhere(id => !SessionContext.Members.Contains(id));
    }

    internal void Detach() { if (active == this) active = null; }

    internal bool Send(ulong target, byte[] body)
    {
        if (service is NetHostGameService { NetHost: ENetHost host } && clients.Contains(target))
            return ToClient(host, target, host.NetId, body);
        if (service is NetClientGameService { NetClient: ENetClient client } && hosts.TryGetValue(client, out _))
        {
            var bytes = Frame(target, body);
            client.SendMessageToHost(bytes, bytes.Length, NetTransferMode.Reliable);
            return true;
        }
        return false;
    }

    private static byte[] Frame(ulong peer, byte[] body)
    {
        var bytes = new byte[16 + body.Length];
        Magic.CopyTo(bytes);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(8), peer);
        body.CopyTo(bytes, 16);
        return bytes;
    }

    private static bool ToClient(ENetHost host, ulong target, ulong source, byte[] body)
    {
        var bytes = Frame(source, body);
        host.SendMessageToClient(target, bytes, bytes.Length, NetTransferMode.Reliable);
        return true;
    }

    private void Handle(object current, ulong sender, byte[] packet)
    {
        if (service != current || !ReferenceEquals(session, SessionContext.Key) || packet.Length is < 29 or > 108 ||
            !SessionContext.Members.Contains(sender)) return;
        ulong peer = BinaryPrimitives.ReadUInt64LittleEndian(packet.AsSpan(8));
        if (!SessionContext.Members.Contains(peer)) return;
        var body = packet[16..];
        if (current is NetHostGameService { NetHost: ENetHost host })
        {
            var window = Godot.Time.GetTicksMsec() / 1000;
            traffic.TryGetValue(sender, out var budget);
            if (budget.Window != window) budget = (window, 0);
            if (budget.Count >= 64) return;
            traffic[sender] = (window, budget.Count + 1);
            if (peer == host.NetId && Protocol.Decode(body, out var kind, out _, out _) && kind == 0)
                clients.Add(sender);
            if (!clients.Contains(sender)) return;
            if (peer == host.NetId) receive?.Invoke(sender, body);
            else if (peer != sender && clients.Contains(peer)) ToClient(host, peer, sender, body);
        }
        else if (current is NetClientGameService { NetClient: ENetClient client } &&
            sender == client.HostNetId && hosts.TryGetValue(client, out _) && peer != client.NetId)
            receive?.Invoke(peer, body);
    }

    internal static void ObserveVersion(NetClientGameService service, ulong sender, object info)
    {
        if (service.NetClient is not ENetClient client || sender != client.HostNetId) return;
        info = info.GetType().GetField("versionInfo")?.GetValue(info) ?? info;
        // Newer games advertise the list during transport handshake only.
        if (info.GetType().GetField("otherMods") is not { } field) return;
        hosts.Remove(client);
        if (field.GetValue(info) is IEnumerable<string> mods && mods.Any(SupportsRelay))
            hosts.GetOrCreateValue(client);
    }

    private static bool SupportsRelay(string id)
    {
        const string prefix = "AstralEmotes-";
        return id.StartsWith(prefix, StringComparison.Ordinal) && Version.TryParse(id.AsSpan(prefix.Length), out var v)
            && v.Major == 0 && v.Minor == 7 && v.Build >= 0;
    }

    [HarmonyPatch(typeof(NetClientGameService), "Initialize")]
    private static class ObserveHost
    {
        private static readonly ConditionalWeakTable<NetClientGameService, object> registered = new();
        private static void Postfix(NetClientGameService __instance)
        {
            if (__instance.NetClient is not ENetClient client) return;
            hosts.Remove(client);
            registered.GetValue(__instance, service =>
            {
                service.RegisterMessageHandler<InitialGameInfoMessage>((message, sender) => ObserveVersion(service, sender, message));
                return new object();
            });
        }
    }

    private static bool Dispatch(object current, ulong sender, byte[] packet)
    {
        if (!packet.AsSpan().StartsWith(Magic)) return true;
        active?.Handle(current, sender, packet);
        return false;
    }
    [HarmonyPatch(typeof(NetHostGameService), "OnPeerDisconnected")]
    private static class HostDisconnect
    {
        private static void Prefix(NetHostGameService __instance, ulong __0)
        {
            if (active is not { } relay || relay.service != __instance) return;
            relay.clients.Remove(__0);
            relay.traffic.Remove(__0);
            relay.forget?.Invoke(__0);
        }
    }
    [HarmonyPatch(typeof(NetHostGameService), "OnPacketReceived")]
    private static class HostPackets
    {
        private static bool Prefix(NetHostGameService __instance, ulong __0, byte[] __1) =>
            __instance.NetHost is not ENetHost || Dispatch(__instance, __0, __1);
    }
    [HarmonyPatch(typeof(NetClientGameService), "OnPacketReceived")]
    private static class ClientPackets
    {
        private static bool Prefix(NetClientGameService __instance, ulong __0, byte[] __1) =>
            __instance.NetClient is not ENetClient || Dispatch(__instance, __0, __1);
    }
}
