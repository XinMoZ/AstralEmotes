using Godot;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Runs;

namespace AstralEmotes;

public sealed class EmoteTransport : IDisposable
{
    private readonly LanRelay lan = new();
    private readonly SteamLink steam = new();
    private readonly Dictionary<ulong, ulong> peers = new();
    private readonly Dictionary<ulong, Queue<double>> received = new();
    private readonly Dictionary<ulong, double> handshakes = new();
    private readonly Dictionary<ulong, double> probes = new();
    private readonly Dictionary<ulong, Queue<(ushort Emote, PingSignal? Ping, string? Text, double Expires)>> pending = new();
    private readonly Dictionary<ulong, double> sent = new();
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
        lan.Bind(current == null ? null : service, current, Receive, ForgetPeer);
        if (state == null || now < retryAt || (lan.Enabled ? !lan.Available : service?.Platform != PlatformType.Steam)) return;
        try
        {
            if (!lan.Enabled) steam.Listen(Member);
            foreach (var id in peers.Keys.Where(id => !Member(id)).ToArray()) ForgetPeer(id);
            foreach (var id in SessionContext.Members)
            {
                if (id == Local || (probes.TryGetValue(id, out var last) && now - last < 1)) continue;
                probes[id] = now;
                if (!lan.Enabled) steam.Accept(id);
                Send(id, 0, 0, nonce);
            }
            if (!lan.Enabled) steam.Poll(Member, Receive);
            FlushPending();
        }
        catch (Exception ex)
        {
            retryAt = now + 1;
            GD.PushWarning("[AstralEmotes] Network channel unavailable; retrying in 1s: " + ex.Message);
        }
    }
    private void ForgetPeer(ulong id)
    {
        peers.Remove(id);
        remoteNonces.Remove(id);
        pending.Remove(id);
        sent.Remove(id);
        received.Remove(id);
        handshakes.Remove(id);
        probes.Remove(id);
    }
    private void Receive(ulong id, byte[] data)
    {
        if (!Member(id)) return;
        if (data.AsSpan().StartsWith("AEC\u0001"u8))
        {
            if (ChatPacket.Decode(data, nonce, out var text) && AcceptEmote(id)) NotifyChat(id, text);
            return;
        }
        if (data.Length == PingSignal.Size)
        {
            if (PingSignal.Decode(data, out var ping, out var pingNonce) && pingNonce == nonce && AcceptEmote(id)) NotifyPing(id, ping);
            return;
        }
        if (!Protocol.Decode(data, out var kind, out var emote, out var token)) return;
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
    private bool CanPublish => state != null && ReferenceEquals(state, SessionContext.Key) && (!lan.Enabled || lan.Available);
    public bool Publish(int id)
    {
        if (!CanPublish || id < 0 || id >= Protocol.Count || now + 1e-8 < nextSend) return false;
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
            if (SendBytes(id, bytes, message.Text == null ? SteamLink.Channel : ChatPacket.Channel)) queue.Dequeue();
        }
    }
    public bool Publish(PingSignal ping)
    {
        if (!CanPublish || !Enum.IsDefined(ping.Kind) || now + 1e-8 < nextSend) return false;
        nextSend = now + .5;
        NotifyPing(Local, ping);
        QueueMessage(0, ping, null);
        return true;
    }
    public bool PublishChat(string value)
    {
        var text = ChatPacket.Prepare(value);
        if (text.Length == 0 || !CanPublish || now + 1e-8 < nextSend) return false;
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
    private bool Send(ulong id, byte kind, ushort emote, ulong token)
        => SendBytes(id, Protocol.Encode(kind, emote, token));
    private bool SendBytes(ulong id, byte[] bytes, int channel = SteamLink.Channel)
        => lan.Enabled ? lan.Send(id, bytes) : steam.Send(id, bytes, channel);
    private void CloseChannels()
    {
        if (!lan.Enabled) steam.Close(probes.Keys);
        peers.Clear(); received.Clear(); handshakes.Clear(); probes.Clear(); remoteNonces.Clear(); nextSend = 0;
        pending.Clear(); sent.Clear();
    }
    public void Dispose() { CloseChannels(); lan.Detach(); steam.Dispose(); }
}
