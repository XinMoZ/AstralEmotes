using System.Diagnostics;
using TransportTests;

namespace AstralEmotes;

internal static class PerformanceTests
{
    public static void Run()
    {
        var endpoints = Enumerable.Range(1, 4).Select(i => new Endpoint((ulong)i)).ToArray();
        foreach (var endpoint in endpoints)
        {
            endpoint.Run.State.Players.Add(new() { NetId = 3 });
            endpoint.Run.State.Players.Add(new() { NetId = 4 });
        }
        double time = 0;
        void TickRoom()
        {
            time += 1d / 60;
            foreach (var endpoint in endpoints) endpoint.Tick(time);
        }
        try
        {
            for (int i = 0; i < 120; i++) TickRoom();
            if (endpoints.Any(e => e.Transport.PeerCount != 3)) throw new Exception("Benchmark handshake failed");
            Measure("four connected clients, one 60 Hz tick each", 10000, TickRoom);
        }
        finally { foreach (var endpoint in endpoints) endpoint.Dispose(); }

        var relics = Enumerable.Range(0, 100).Select(i => new MegaCrit.Sts2.Core.Models.RelicModel((ulong)(i % 25), 2)).ToArray();
        Measure("count 100 relic entries", 10000, () => ItemQuantity.Relics(relics, relics[0]));
        var potions = Enumerable.Range(0, 5).Select(i => new MegaCrit.Sts2.Core.Models.PotionModel((ulong)(i % 2))).ToArray();
        Measure("count five potion slots", 10000, () => ItemQuantity.Potions(potions, potions[0]));
        foreach (var text in new[] { "我有力量药水x2", new string('中', 26), new string('a', 160) })
            Measure($"layout {System.Text.Encoding.UTF8.GetByteCount(text)} UTF-8 bytes", 10000, () => MessageLayout.Lines(text));
    }

    internal static void Measure(string name, int iterations, Action operation)
    {
        for (int i = 0; i < 256; i++) operation();
        var samples = new double[5];
        long allocated = 0;
        for (int sample = 0; sample < samples.Length; sample++)
        {
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < iterations; i++) operation();
            samples[sample] = Stopwatch.GetElapsedTime(start).TotalMicroseconds / iterations;
            allocated += GC.GetAllocatedBytesForCurrentThread() - bytes;
        }
        Array.Sort(samples);
        Console.WriteLine($"PERF {name}: {samples[2]:F3} us/op median, {allocated / (5d * iterations):F1} B/op mean");
    }
}
