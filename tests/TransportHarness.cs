using System.Runtime.InteropServices;
using AstralEmotes;

namespace Godot
{
    public static class GD
    {
        public static void PushWarning(string text) => Console.WriteLine(text);
        public static void Print(string text) => Console.WriteLine(text);
    }
}
namespace AstralEmotes
{
    public static class SessionContext
    {
        public static MegaCrit.Sts2.Core.Runs.NetService Service => MegaCrit.Sts2.Core.Runs.RunManager.Instance.NetService;
        public static object Key => MegaCrit.Sts2.Core.Runs.RunManager.Instance.State;
        public static IEnumerable<ulong> Members => MegaCrit.Sts2.Core.Runs.RunManager.Instance.State.Players.Select(p => p.NetId);
    }
}
namespace MegaCrit.Sts2.Core.Platform { public enum PlatformType { Steam } }
namespace MegaCrit.Sts2.Core.Runs
{
    public sealed class Player { public ulong NetId { get; init; } }
    public sealed class RunState { public List<Player> Players { get; } = [new() { NetId = 1 }, new() { NetId = 2 }]; }
    public class NetService
    {
        public ulong NetId { get; init; }
        public bool IsConnected => true;
        public MegaCrit.Sts2.Core.Platform.PlatformType Platform => MegaCrit.Sts2.Core.Platform.PlatformType.Steam;
    }
    public sealed class RunManager
    {
        public RewardTestSynchronizer RewardsSetSynchronizer { get; } = new();
        public static RunManager Instance { get; set; } = new();
        public bool IsInProgress => true;
        public bool IsCleaningUp => false;
        public NetService NetService { get; init; } = new();
        public RunState State { get; set; } = new();
        public RunState DebugOnlyGetState() => State;
    }
}
namespace Steamworks
{
    public enum EResult { k_EResultOK }
    public struct SteamNetworkingIdentity
    {
        private ulong id;
        public void SetSteamID64(ulong value) => id = value;
        public readonly ulong GetSteamID64() => id;
    }
    public struct SteamNetworkingMessagesSessionRequest_t { public SteamNetworkingIdentity m_identityRemote; }
    public sealed class Callback<T> : IDisposable
    {
        public static Callback<T> Create(Action<T> action) => new();
        public void Dispose() { }
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct SteamNetworkingMessage_t
    {
        public int m_cbSize;
        public IntPtr m_pData;
        public SteamNetworkingIdentity m_identityPeer;
        public static void Release(IntPtr pointer)
        {
            Marshal.FreeHGlobal(Marshal.PtrToStructure<SteamNetworkingMessage_t>(pointer).m_pData);
            Marshal.FreeHGlobal(pointer);
        }
    }
    public static class SteamNetworkingMessages
    {
        public static bool FailNextReceive;
        public static bool HoldAcknowledgements;
        public static readonly Dictionary<(ulong, int), Queue<(ulong Sender, byte[] Data)>> Queues = new();
        public static bool AcceptSessionWithUser(ref SteamNetworkingIdentity identity) => true;
        public static bool CloseChannelWithUser(ref SteamNetworkingIdentity identity, int channel) => true;
        public static EResult SendMessageToUser(ref SteamNetworkingIdentity identity, IntPtr data, uint size, int flags, int channel)
        {
            var bytes = new byte[size]; Marshal.Copy(data, bytes, 0, bytes.Length);
            if (HoldAcknowledgements && bytes[5] == 1) return EResult.k_EResultOK;
            var id = identity.GetSteamID64();
            if (!Queues.TryGetValue((id, channel), out var queue)) Queues[(id, channel)] = queue = new();
            queue.Enqueue((MegaCrit.Sts2.Core.Runs.RunManager.Instance.NetService.NetId, bytes));
            return EResult.k_EResultOK;
        }
        public static int ReceiveMessagesOnChannel(int channel, IntPtr[] output, int max)
        {
            if (FailNextReceive) { FailNextReceive = false; throw new InvalidOperationException("simulated transient Steam failure"); }
            var local = MegaCrit.Sts2.Core.Runs.RunManager.Instance.NetService.NetId;
            if (!Queues.TryGetValue((local, channel), out var queue)) return 0;
            int count = 0;
            while (count < max && queue.TryDequeue(out var item))
            {
                var identity = new SteamNetworkingIdentity(); identity.SetSteamID64(item.Sender);
                var message = new SteamNetworkingMessage_t
                {
                    m_cbSize = item.Data.Length, m_identityPeer = identity,
                    m_pData = Marshal.AllocHGlobal(item.Data.Length)
                };
                Marshal.Copy(item.Data, 0, message.m_pData, item.Data.Length);
                var ptr = Marshal.AllocHGlobal(Marshal.SizeOf<SteamNetworkingMessage_t>());
                Marshal.StructureToPtr(message, ptr, false); output[count++] = ptr;
            }
            return count;
        }
    }
}

namespace TransportTests
{
    public sealed class Endpoint : IDisposable
    {
        public readonly EmoteTransport Transport = new();
        public readonly MegaCrit.Sts2.Core.Runs.RunManager Run;
        public readonly List<(ulong Sender, int Id)> Seen = new();
        public readonly List<(ulong Sender, PingSignal Ping)> Pings = new();
        public Endpoint(ulong id)
        {
            Run = new() { NetService = new() { NetId = id } };
            Transport.Emote += (sender, emote) => Seen.Add((sender, emote));
            Transport.Ping += (sender, ping) => Pings.Add((sender, ping));
        }
        public void Tick(double time) { Activate(); Transport.Tick(time); }
        public bool Send(int id) { Activate(); return Transport.Publish(id); }
        public bool Send(PingSignal ping) { Activate(); return Transport.Publish(ping); }
        private void Activate() => MegaCrit.Sts2.Core.Runs.RunManager.Instance = Run;
        public void Dispose() { Activate(); Transport.Dispose(); }
    }
    public static class Regression
    {
        public static void Run()
        {
            Steamworks.SteamNetworkingMessages.Queues.Clear();
            using (var left = new Endpoint(2))
            using (var right = new Endpoint(3))
            {
                left.Run.State.Players.Add(new() { NetId = 3 });
                right.Run.State.Players.Add(new() { NetId = 3 });
                left.Tick(0); right.Tick(0); left.Tick(.1);
                left.Send(3); right.Tick(.2);
                if (!right.Seen.SequenceEqual(new[]{(2UL, 3)})) throw new Exception("Steam clients need no modded host");
                var chats = new List<(ulong,string)>();
                left.Transport.Chat += (id,text) => chats.Add((id,text));
                right.Tick(.8);
                if (!right.Transport.PublishChat("回应")) throw new Exception("reply unavailable");
                left.Tick(.81);
                if (!chats.SequenceEqual(new[]{(3UL,"回应")})) throw new Exception("Steam client reply lost");
                var signal = new PingSignal(PingKind.EnemyFocus, 77, 123, 456);
                left.Tick(1.4); left.Send(signal); right.Tick(1.41);
                if (!right.Pings.SequenceEqual(new[]{(2UL, signal)})) throw new Exception("Steam client ping lost");
            }
            Steamworks.SteamNetworkingMessages.Queues.Clear();
            using var a = new Endpoint(1); using var b = new Endpoint(2);
            a.Tick(0); b.Tick(0); a.Tick(.01); b.Tick(.01);
            if (a.Transport.PeerCount != 1 || b.Transport.PeerCount != 1) throw new Exception("handshake did not complete");
            if (!a.Transport.ConnectedPeers.SequenceEqual(new ulong[] { 2 }) || !b.Transport.ConnectedPeers.SequenceEqual(new ulong[] { 1 })) throw new Exception("connected roster must identify handshaken peers only");
            a.Tick(.1); a.Send(7); b.Tick(.1);
            if (!b.Seen.Contains((1UL, 7))) throw new Exception("REPRO: B never sent; A's first emote was silently dropped");
            Console.WriteLine("PASS: passive peer receives first emote immediately after handshake");
            a.Tick(.65);
            var ping = new PingSignal(PingKind.EnemyFocus, 77, 123, 456);
            a.Send(ping); b.Tick(.66);
            if (!b.Pings.Contains((1UL, ping))) throw new Exception("passive peer lost first contextual ping");
            Console.WriteLine("PASS: contextual signal reaches passive peer with numeric identifiers unchanged");
            for (int i = 0; i < 30; i++)
            {
                double time = 1.2 + i * .5;
                a.Tick(time); b.Tick(time); a.Tick(time + .01);
                a.Send(i); b.Tick(time + .02);
                if (!b.Seen.Contains((1UL, i))) throw new Exception("passive receiver lost message near heartbeat");
            }
            Console.WriteLine("PASS: B receives continuously without ever publishing");
            string? delivered = null;
            b.Transport.Chat += (sender, text) => delivered = sender == 1 ? text : null;
            a.Tick(17);
            var chat = new string('x', 76) + "🌟尾";
            if (!a.Transport.PublishChat(chat) || a.Send(1)) throw new Exception("chat send/cooldown");
            b.Tick(17);
            if (delivered != new string('x', 76) + "🌟") throw new Exception("chat UTF-8 boundary or channel delivery");
            var packet = ChatPacket.Encode("[b]你好", 123);
            if (!ChatPacket.Decode(packet, 123, out var plain) || plain != "[b]你好" ||
                ChatPacket.Decode(packet, 124, out _)) throw new Exception("chat nonce or literal text");
            packet[^1] = 0xff;
            if (ChatPacket.Decode(packet, 123, out _)) throw new Exception("invalid chat UTF-8 accepted");
            Console.WriteLine("PASS: passive chat delivery, shared cooldown, literal text, strict UTF-8 and nonce");


            Steamworks.SteamNetworkingMessages.Queues.Clear();
            using var early = new Endpoint(1); using var late = new Endpoint(2);
            early.Tick(0); early.Send(9);
            late.Tick(1); early.Tick(1.01); late.Tick(1.02);
            if (!late.Seen.Contains((1UL, 9))) throw new Exception("REPRO: first emote sent before handshake was never forwarded");
            Console.WriteLine("PASS: first send is delivered after delayed peer handshake");

            Steamworks.SteamNetworkingMessages.FailNextReceive = true;
            late.Tick(2);
            early.Tick(2.1); early.Send(10);
            late.Tick(3.1);
            if (!late.Seen.Contains((1UL, 10))) throw new Exception("receiver did not recover from transient poll failure");
            Console.WriteLine("PASS: receiver recovers without publishing after transient failure");

            // Buffer network delivery while the sender continues at its allowed cadence.
            early.Tick(4); early.Send(11);
            early.Tick(4.5); early.Send(12);
            late.Tick(4.6);
            if (!late.Seen.Contains((1UL, 11)) || !late.Seen.Contains((1UL, 12)))
                throw new Exception("REPRO: coalesced reliable messages were incorrectly rate-limited");
            Console.WriteLine("PASS: reliable delivery burst preserves both normal sends");

            early.Tick(5.1); early.Send(13);
            late.Run.State = new(); // New run must reject queued packets carrying the old challenge.
            late.Tick(5.2);
            if (late.Seen.Contains((1UL, 13))) throw new Exception("old-session emote replayed into a new run");
            early.Tick(5.3); late.Tick(5.4); early.Tick(5.5);
            early.Tick(6); early.Send(14); late.Tick(6.1);
            if (!late.Seen.Contains((1UL, 14))) throw new Exception("passive peer did not re-handshake after a run change");
            Console.WriteLine("PASS: run change rejects stale packets and reconnects passively");

            Steamworks.SteamNetworkingMessages.Queues.Clear();
            using var waiting = new Endpoint(1); using var absent = new Endpoint(2);
            waiting.Tick(0); waiting.Send(15);
            absent.Tick(7); waiting.Tick(7.1); absent.Tick(7.2);
            if (absent.Seen.Any()) throw new Exception("expired pending emote replayed");
            Console.WriteLine("PASS: pending emotes expire without replaying to late peers");
            waiting.Tick(8); waiting.Send(Protocol.EmoteCount - 1); absent.Tick(8.1);
            if (!absent.Seen.Contains((1UL, Protocol.EmoteCount - 1))) throw new Exception("high emote ID truncated");
            waiting.Tick(9); waiting.Send(Protocol.EmoteCount + 9); absent.Tick(9.1);
            if (!absent.Seen.Contains((1UL, Protocol.EmoteCount + 9))) throw new Exception("preset phrase ID lost");
            Console.WriteLine("PASS: last emote and last phrase arrive at passive receiver without truncation");
            Steamworks.SteamNetworkingMessages.Queues.Clear();
            Steamworks.SteamNetworkingMessages.HoldAcknowledgements = true;
            using var unconfirmedA = new Endpoint(1); using var unconfirmedB = new Endpoint(2);
            unconfirmedA.Tick(0); unconfirmedB.Tick(0); unconfirmedA.Tick(.1);
            unconfirmedA.Send(25); unconfirmedB.Tick(.2);
            if (!unconfirmedB.Seen.Contains((1UL,25))) throw new Exception("REPRO: valid session signal blocked while reciprocal ACK is unavailable");
            Steamworks.SteamNetworkingMessages.HoldAcknowledgements = false;
            Console.WriteLine("PASS: passive receiver does not require reciprocal acknowledgement");
            int accepted = unconfirmedB.Seen.Count;
            ulong currentNonce = (ulong)typeof(EmoteTransport).GetField("nonce",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(unconfirmedB.Transport)!;
            var queue = Steamworks.SteamNetworkingMessages.Queues[(2, 0x53454D)];
            queue.Enqueue((999UL, Protocol.Encode(2, 25, currentNonce)));
            queue.Enqueue((1UL, Protocol.Encode(2, 9999, currentNonce)));
            queue.Enqueue((1UL, Protocol.Encode(2, 25, currentNonce ^ 1)));
            queue.Enqueue((1UL, System.Text.Encoding.UTF8.GetBytes("<script>alert(1)</script>")));
            unconfirmedB.Tick(.3);
            if (unconfirmedB.Seen.Count != accepted) throw new Exception("untrusted signal reached renderer");
            Console.WriteLine("PASS: outsider, invalid ID, stale nonce and arbitrary text are rejected at receive boundary");
            var contextPing = new PingSignal(PingKind.MapCaution, 5, 123, 0);
            queue.Enqueue((999UL, contextPing.Encode(currentNonce)));
            queue.Enqueue((1UL, contextPing.Encode(currentNonce ^ 1)));
            var malformed = contextPing.Encode(currentNonce); malformed[6] = 255;
            queue.Enqueue((1UL, malformed));
            unconfirmedB.Tick(.4);
            if (unconfirmedB.Pings.Count != 0) throw new Exception("untrusted contextual signal reached renderer");
            unconfirmedA.Tick(.7); unconfirmedA.Send(contextPing); unconfirmedB.Tick(.71);
            if (!unconfirmedB.Pings.Contains((1UL, contextPing))) throw new Exception("valid ping rejected after invalid traffic");
            Console.WriteLine("PASS: context packets reject outsiders, stale nonce and invalid kinds without disabling valid traffic");
        }
    }
}
