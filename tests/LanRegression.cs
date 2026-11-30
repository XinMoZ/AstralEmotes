using System.Reflection;
using AstralEmotes;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
using MegaCrit.Sts2.Core.Runs;

internal static class LanRegression
{
    private static MethodInfo Patch(string name, string method) =>
        typeof(LanRelay).GetNestedType(name, BindingFlags.NonPublic)!.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!;

    public static void Run()
    {
        var host = new NetHostGameService { NetId = 1 };
        var services = new NetService[] { host, new NetClientGameService { NetId = 2 }, new NetClientGameService { NetId = 3 } };
        var transports = services.Select(_ => new EmoteTransport()).ToArray();
        var rooms = services.Select(service => new RunManager { NetService = service }).ToArray();
        foreach (var room in rooms) room.State.Players.AddRange([new Player { NetId = 3 }, new Player { NetId = 4 }]);
        var packets = new Queue<(int Destination, ulong Sender, byte[] Data)>();
        double now = 0;
        void Activate(int i) { RunManager.Instance = rooms[i]; transports[i].Tick(now); }
        void Pump()
        {
            for (int i = 0; i < 3; i++)
            {
                Activate(i);
                if (services[i] is NetClientGameService c)
                {
                    foreach (var data in c.NetClient.Sent) packets.Enqueue((0,c.NetId,data));
                    c.NetClient.Sent.Clear();
                }
            }
            foreach (var (id,data) in host.NetHost.Sent)
            {
                if (id == 4) throw new Exception("sent private data to unmodded client");
                packets.Enqueue(((int)id-1,1,data));
            }
            host.NetHost.Sent.Clear();
            while (packets.TryDequeue(out var frame))
            {
                Activate(frame.Destination);
                string patch = frame.Destination == 0 ? "HostPackets" : "ClientPackets";
                if ((bool)Patch(patch,"Prefix").Invoke(null,[services[frame.Destination],frame.Sender,frame.Data])!)
                    throw new Exception("private frame reached game decoder");
            }
            now += .1;
        }
        for (int i=1; i<3; i++)
        {
            var c = (NetClientGameService)services[i];
            c.NetClient.NetId = c.NetId;
            Activate(i);
            if (transports[i].PublishChat("unsupported") || c.NetClient.Sent.Count != 0) throw new Exception("unknown host probe");
            Patch("ObserveHost","Postfix").Invoke(null,[c]);
            var info = new InitialGameInfoMessage { otherMods = ["sts2_lan_connect-0.6.4", "AstralEmotes-0.7.11"] };
            c.InitialInfo!(info, 99);
            if (transports[i].PublishChat("wrong sender")) throw new Exception("trusted non-host version");
            if (i == 1) c.InitialInfo(info, c.NetClient.HostNetId);
            else LanRelay.ObserveVersion(c, c.NetClient.HostNetId, info);
        }
        for (int i=0;i<35;i++) Pump();
        if (transports.Any(t=>t.PeerCount != 2)) throw new Exception("LAN handshake");
        var seen = new List<(ulong,string)>();
        transports[2].Chat += (id,text)=>seen.Add((id,text));
        Activate(1);
        if (!transports[1].PublishChat("你好")) throw new Exception("LAN chat send");
        for (int i=0;i<10;i++) Pump();
        if (!seen.SequenceEqual(new[]{(2UL,"你好")})) throw new Exception("LAN relay attribution/delivery");
        var receivedPings = new List<(ulong, PingSignal)>();
        var receivedEmotes = new List<(ulong, int)>();
        transports[1].Ping += (id, ping) => receivedPings.Add((id, ping));
        transports[2].Emote += (id, emote) => receivedEmotes.Add((id, emote));
        var mark = new PingSignal(PingKind.MapCaution, 5, 123, 0);
        Activate(2);
        if (!transports[2].Publish(mark)) throw new Exception("LAN client ping send");
        Activate(0);
        if (!transports[0].Publish(7)) throw new Exception("LAN host emote send");
        for (int i=0;i<10;i++) Pump();
        if (!receivedPings.SequenceEqual(new[]{(3UL,mark)}) || !receivedEmotes.SequenceEqual(new[]{(1UL,7)}))
            throw new Exception("LAN ping or emote lost or misattributed");
        if (!(bool)Patch("HostPackets","Prefix").Invoke(null,[host,2UL,new byte[32]])!) throw new Exception("game packet intercepted");
        Activate(0);
        Patch("HostDisconnect","Prefix").Invoke(null,[host,3UL]);
        if (transports[0].ConnectedPeers.Contains(3UL)) throw new Exception("disconnected LAN peer retained");
        foreach (var t in transports) t.Dispose();
        Console.WriteLine("PASS: ENet mixed room, unknown host silence, passive relay and game packet passthrough");
    }
}
