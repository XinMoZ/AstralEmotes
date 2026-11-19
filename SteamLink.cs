using System.Runtime.InteropServices;
using Godot;
using Steamworks;

namespace AstralEmotes;

internal sealed class SteamLink : IDisposable
{
    internal const int Channel = 0x53454D;
    private readonly IntPtr[] buffer = new IntPtr[32];
    private Callback<SteamNetworkingMessagesSessionRequest_t>? request;
    internal void Listen(Func<ulong, bool> member)
    {
        request ??= Callback<SteamNetworkingMessagesSessionRequest_t>.Create(args =>
        {
            if (member(args.m_identityRemote.GetSteamID64()))
                SteamNetworkingMessages.AcceptSessionWithUser(ref args.m_identityRemote);
        });
    }
    internal void Accept(ulong id)
    {
        var identity = new SteamNetworkingIdentity();
        identity.SetSteamID64(id);
        SteamNetworkingMessages.AcceptSessionWithUser(ref identity);
    }
    internal void Poll(Func<ulong, bool> member, Action<ulong, byte[]> receive)
    {
        Read(Channel, member, receive);
        Read(ChatPacket.Channel, member, receive);
    }
    private void Read(int channel, Func<ulong, bool> member, Action<ulong, byte[]> receive)
    {
        int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(channel, buffer, buffer.Length);
        for (int i = 0; i < count; i++)
        {
            try
            {
                var message = Marshal.PtrToStructure<SteamNetworkingMessage_t>(buffer[i]);
                ulong id = message.m_identityPeer.GetSteamID64();
                int size = message.m_cbSize;
                bool valid = channel == Channel ? size == Protocol.Size || size == PingSignal.Size :
                    size > ChatPacket.Header && size <= ChatPacket.Header + ChatPacket.MaxBytes;
                if (!valid || !member(id)) continue;
                var data = new byte[size];
                Marshal.Copy(message.m_pData, data, 0, size);
                if ((channel == ChatPacket.Channel) == data.AsSpan().StartsWith("AEC\u0001"u8)) receive(id, data);
            }
            finally { SteamNetworkingMessage_t.Release(buffer[i]); }
        }
    }
    internal bool Send(ulong id, byte[] bytes, int channel)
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
    internal void Close(IEnumerable<ulong> peers)
    {
        foreach (var id in peers)
        {
            var identity = new SteamNetworkingIdentity(); identity.SetSteamID64(id);
            try
            {
                SteamNetworkingMessages.CloseChannelWithUser(ref identity, Channel);
                SteamNetworkingMessages.CloseChannelWithUser(ref identity, ChatPacket.Channel);
            }
            catch (Exception) { /* Steam can already be shut down. */ }
        }
    }
    public void Dispose() => request?.Dispose();
}
