using System.Runtime.InteropServices;
using Godot;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;
using Steamworks;

namespace AstralEmotes;

public sealed class EmoteTransport : IDisposable
{
    private const int Channel = 0x53454D;
    private readonly IntPtr[] buffer = new IntPtr[32];
    private readonly Dictionary<ulong, ulong> peers = new();
    private readonly Dictionary<ulong, Queue<double>> received = new();
    private readonly Dictionary<ulong, double> handshakes = new();
    private readonly Dictionary<ulong, double> probes = new();
    private readonly Dictionary<ulong, Queue<(ushort Emote, PingSignal? Ping, string? Text, double Expires)>> pending = new();
    private readonly Dictionary<ulong, double> sent = new();
    private Callback<SteamNetworkingMessagesSessionRequest_t>? request;
    private object? state;
    private ulong nonce;
    private double now;
    private double nextSend;
    private double retryAt;
    public event Action<ulong, string>? Chat;
    public event Action<ulong, int>? Emote;
    public event Action<ulong, PingSignal>? Ping;
    public ulong[] ConnectedPeers => peers.Keys.OrderBy(id => id).ToArray();
    public int PeerCount => peers.Count;
    private static ulong Local => SessionContext.Service!.NetId;
    private bool Member(ulong id) => state != null && id != Local && SessionContext.Members.Contains(id);

    public void Tick(double time)
    {
        now = time;
        var service = SessionContext.Service;
        var current = service?.IsConnected == true ? SessionContext.Key : null;
        if (!ReferenceEquals(current, state))
        {
            CloseChannels();
            state = current;
            nonce = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray());
            retryAt = 0;
        }
        if (state == null || now < retryAt || service?.Platform != PlatformType.Steam) return;
        try
        {
            request ??= Callback<SteamNetworkingMessagesSessionRequest_t>.Create(OnRequest);
            foreach (var id in peers.Keys.Where(id => !Member(id)).ToArray()) peers.Remove(id);
            foreach (var id in SessionContext.Members)
            {
                if (id == Local) continue;
                if (!probes.TryGetValue(id, out var last) || now - last >= 1)
                {
                    probes[id] = now;
                    // Accept a pending request even if its callback arrived before the run was ready.
                    var identity = new SteamNetworkingIdentity(); identity.SetSteamID64(id);
                    SteamNetworkingMessages.AcceptSessionWithUser(ref identity);
                    Send(id, 0, 0, nonce);
                }
            }
            int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, buffer, buffer.Length);
            for (int i = 0; i < count; i++)
            {
                try
                {
                    var message = Marshal.PtrToStructure<SteamNetworkingMessage_t>(buffer[i]);
                    var id = message.m_identityPeer.GetSteamID64();
                    if ((message.m_cbSize != Protocol.Size && message.m_cbSize != PingSignal.Size) || !Member(id)) continue;
                    var data = new byte[message.m_cbSize];
                    Marshal.Copy(message.m_pData, data, 0, data.Length);
                    if (data.Length == PingSignal.Size)
                    {
                        if (PingSignal.Decode(data, out var ping, out var pingNonce) && pingNonce == nonce && AcceptEmote(id)) NotifyPing(id, ping);
                        continue;
                    }
                    if (!Protocol.Decode(data, out var kind, out var emote, out var token)) continue;
                    if (kind == 0)
                    {
                        bool changed = !remoteNonces.TryGetValue(id, out var previous) || previous != token;
                        remoteNonces[id] = token;
                        if (!peers.ContainsKey(id) || changed) GD.Print($"[AstralEmotes] peer {id}: capability received; passive receive active");
                        peers[id] = token;
                        if (changed || !handshakes.TryGetValue(id, out var last) || now - last >= .25)
                        {
                            handshakes[id] = now;
                            Send(id, 1, 0, token);
                            if (changed) Send(id, 0, 0, nonce);
                        }
                    }
                    else if (kind == 1 && token == nonce) peers[id] = token;
                    else if (kind == 2 && token == nonce && AcceptEmote(id))
                    {
                        GD.Print($"[AstralEmotes] received signal {emote} from {id}");
                        Notify(id, emote);
                    }
                }
                finally { SteamNetworkingMessage_t.Release(buffer[i]); }
            }
            int chats = SteamNetworkingMessages.ReceiveMessagesOnChannel(ChatPacket.Channel, buffer, buffer.Length);
            for (int i = 0; i < chats; i++)
            {
                try
                {
                    var message = Marshal.PtrToStructure<SteamNetworkingMessage_t>(buffer[i]);
                    var id = message.m_identityPeer.GetSteamID64();
                    if (!Member(id) || message.m_cbSize <= ChatPacket.Header ||
                        message.m_cbSize > ChatPacket.Header + ChatPacket.MaxBytes) continue;
                    var data = new byte[message.m_cbSize];
                    Marshal.Copy(message.m_pData, data, 0, data.Length);
                    if (ChatPacket.Decode(data, nonce, out var text) && AcceptEmote(id)) NotifyChat(id, text);
                }
                finally { SteamNetworkingMessage_t.Release(buffer[i]); }
            }
            FlushPending();
        }
        catch (Exception ex)
        {
            retryAt = now + 1;
            GD.PushWarning("[AstralEmotes] Steam channel unavailable; retrying in 1s: " + ex.Message);
        }
    }
    private readonly Dictionary<ulong, ulong> remoteNonces = new();
    private bool AcceptEmote(ulong id)
    {
        if (!received.TryGetValue(id, out var times)) received[id] = times = new();
        while (times.TryPeek(out var time) && now - time >= 6) times.Dequeue();
        // Permit a six-second network backlog plus live traffic. Arrival spacing is not send spacing.
        if (times.Count >= 24) return false;
        times.Enqueue(now);
        return true;
    }
    public bool Publish(int id)
    {
        if (state == null || id < 0 || id >= Protocol.Count || now + 1e-8 < nextSend) return false;
        nextSend = now + .5;
        Notify(Local, id);
        QueueMessage((ushort)id, null, null);
        return true;
    }
    private void FlushPending()
    {
        foreach (var id in pending.Keys.ToArray())
        {
            var queue = pending[id];
            while (queue.TryPeek(out var item) && item.Expires <= now) queue.Dequeue();
            if (!Member(id) || queue.Count == 0) { pending.Remove(id); continue; }
            if (!remoteNonces.TryGetValue(id, out var token) ||
                (sent.TryGetValue(id, out var last) && now - last + 1e-8 < .5)) continue;
            sent[id] = now;
            var message = queue.Peek();
            var bytes = message.Text is { } text ? ChatPacket.Encode(text, token) :
                message.Ping is { } ping ? ping.Encode(token) : Protocol.Encode(2, message.Emote, token);
            if (SendBytes(id, bytes, message.Text == null ? Channel : ChatPacket.Channel)) queue.Dequeue();
        }
    }
    public bool Publish(PingSignal ping)
    {
        if (state == null || !Enum.IsDefined(ping.Kind) || now + 1e-8 < nextSend) return false;
        nextSend = now + .5;
        NotifyPing(Local, ping);
        QueueMessage(0, ping, null);
        return true;
    }
    public bool PublishChat(string value)
    {
        var text = ChatPacket.Prepare(value);
        if (text.Length == 0 || state == null || !ReferenceEquals(state, SessionContext.Key) || now + 1e-8 < nextSend) return false;
        nextSend = now + .5;
        NotifyChat(Local, text);
        QueueMessage(0, null, text);
        return true;
    }
    private void NotifyChat(ulong sender, string text)
    {
        try { Chat?.Invoke(sender, text); }
        catch (Exception ex) { GD.PushWarning("[AstralEmotes] chat display failed: " + ex.Message); }
    }
    private void QueueMessage(ushort emote, PingSignal? ping, string? text)
    {
        foreach (var member in SessionContext.Members)
        {
            if (member == Local) continue;
            if (!pending.TryGetValue(member, out var queue)) pending[member] = queue = new();
            if (queue.Count >= 12) queue.Dequeue();
            queue.Enqueue((emote, ping, text, now + 6));
        }
        FlushPending();
    }
    private void NotifyPing(ulong sender, PingSignal ping)
    {
        try { Ping?.Invoke(sender, ping); }
        catch (Exception ex) { GD.PushWarning("[AstralEmotes] ping display failed: " + ex.Message); }
    }
    private void Notify(ulong id, int emote)
    {
        // A UI/resource failure must never stop network polling for the rest of the run.
        try { Emote?.Invoke(id, emote); }
        catch (Exception ex) { GD.PushWarning("[AstralEmotes] display failed: " + ex.Message); }
    }
    private void OnRequest(SteamNetworkingMessagesSessionRequest_t args)
    {
        if (Member(args.m_identityRemote.GetSteamID64()))
            SteamNetworkingMessages.AcceptSessionWithUser(ref args.m_identityRemote);
    }
    private static bool Send(ulong id, byte kind, ushort emote, ulong token)
        => SendBytes(id, Protocol.Encode(kind, emote, token));
    private static bool SendBytes(ulong id, byte[] bytes, int channel = Channel)
    {
        var pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            var identity = new SteamNetworkingIdentity(); identity.SetSteamID64(id);
            var result = SteamNetworkingMessages.SendMessageToUser(ref identity, pin.AddrOfPinnedObject(),
                (uint)bytes.Length, 8 | 32, channel); // Reliable | AutoRestartBrokenSession
            if (result != EResult.k_EResultOK) GD.PushWarning($"[AstralEmotes] send failed: {result}");
            return result == EResult.k_EResultOK;
        }
        catch (Exception ex) { GD.PushWarning("[AstralEmotes] send will retry: " + ex.Message); return false; }
        finally { pin.Free(); }
    }
    private void CloseChannels()
    {
        foreach (var id in probes.Keys)
        {
            var identity = new SteamNetworkingIdentity(); identity.SetSteamID64(id);
            try { SteamNetworkingMessages.CloseChannelWithUser(ref identity, Channel); SteamNetworkingMessages.CloseChannelWithUser(ref identity, ChatPacket.Channel); }
            catch (Exception) { /* Steam may already have shut down. */ }
        }
        peers.Clear(); received.Clear(); handshakes.Clear(); probes.Clear(); remoteNonces.Clear(); nextSend = 0;
        pending.Clear(); sent.Clear();
    }
    public void Dispose() { CloseChannels(); request?.Dispose(); request = null; }
}
