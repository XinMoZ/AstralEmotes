using AstralEmotes;

if (args.Contains("--perf")) { PerformanceTests.Run(); return; }
int checks = 0;
Check(MessageLayout.Lines(new string('a', 80)).SequenceEqual(new[] { new string('a',40), new string('a',40) }), "full two-line capacity");
Check(MessageLayout.Lines(new string('a', 81)).SequenceEqual(new[] { new string('a',40), new string('a',34) + "......" }), "reserve ellipsis on overflow");
Check(MessageLayout.Lines("a" + new string('\u0301',50)).Single() == "......", "oversized grapheme remains intact");
var legacy = Protocol.Encode(2, 1, 1); legacy[4] = 1;
if (Protocol.Decode(legacy, out _, out _, out _)) throw new Exception("legacy protocol must not map to new artwork");
void Check(bool value, string name) { checks++; if (!value) throw new Exception(name); }
foreach (var text in new[] { new string('a',40), new string('a',41), new string('中',14), new string('中',40), "角色😀名字" + new string('字',30), "e\u0301" + new string('b',90) })
{
    var lines = MessageLayout.Lines(text);
    Check(lines.Length <= 2 && lines.All(x => System.Text.Encoding.UTF8.GetByteCount(x) <= 40), "two bounded UTF8 lines");
    if (System.Text.Encoding.UTF8.GetByteCount(text) <= 40) Check(lines.Length == 1 && lines[0] == text, "single line preserved");
    else if (System.Text.Encoding.UTF8.GetByteCount(text) > 80) Check(lines[1].EndsWith("......"), "truncation suffix");
    else Check(string.Concat(lines) == text, "balanced lines preserve text");
}
for (ushort id = 0; id < Protocol.Count; id++)
{
    var packet = Protocol.Encode(2, id, ulong.MaxValue);
    Check(Protocol.Decode(packet, out var kind, out var decoded, out var nonce) &&
          kind == 2 && decoded == id && nonce == ulong.MaxValue, $"emote {id}");
}
for (byte kind = 0; kind < 2; kind++)
    Check(Protocol.Decode(Protocol.Encode(kind, 0, 1234), out _, out _, out _), "handshake");
for (int phrase = 0; phrase < 16; phrase++)
{
    var packet = Protocol.Encode(2, (ushort)(Protocol.EmoteCount + phrase), 1);
    Check(System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(6)) == 483 + phrase, "legacy phrase wire ID preserved");
}
for (int id = 483; id < Protocol.EmoteCount; id++)
    Check(System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(Protocol.Encode(2, (ushort)id, 1).AsSpan(6)) == id + 16, "new emote cannot become a legacy phrase");
Check(!Protocol.Decode(Protocol.Encode(2, Protocol.Count, 0), out _, out _, out _), "out of catalog");
Check(!Protocol.Decode(Protocol.Encode(3, 0, 0), out _, out _, out _), "unknown kind");
Check(!Protocol.Decode(Protocol.Encode(0, 1, 0), out _, out _, out _), "invalid handshake");
for (int length = 0; length < 64; length++)
    if (length != Protocol.Size) Check(!Protocol.Decode(new byte[length], out _, out _, out _), "length");
for (int position = 0; position <= 4; position++)
{
    if (position == 5 || position == 6) continue;
    var data = Protocol.Encode(2, 0, 1); data[position] ^= 0xff;
    Check(!Protocol.Decode(data, out _, out _, out _), "header");
}
var random = new Random(37);
for (int i = 0; i < 10000; i++)
{
    var data = new byte[random.Next(128)]; random.NextBytes(data);
    Check(!Protocol.Decode(data, out _, out _, out _), "fuzz");
}
Console.WriteLine($"PASS: {checks} protocol checks");
foreach (PingKind kind in Enum.GetValues<PingKind>())
{
    var ping = new PingSignal(kind, ulong.MaxValue, 1234, 4321);
    Check(PingSignal.Decode(ping.Encode(99), out var decoded, out var nonce) && decoded == ping && nonce == 99, "ping roundtrip " + kind);
    var invalid = ping.Encode(99); invalid[6] = 255; invalid[7] = 255;
    Check(!PingSignal.Decode(invalid, out _, out _), "reject unknown ping kind");
    Check(!PingSignal.Decode(ping.Encode(99).AsSpan(0, 39), out _, out _), "reject truncated ping");
    Check(!Protocol.Decode(ping.Encode(99), out _, out _, out _), "old emote parser ignores context signal");
}
for (int i = 0; i < 10000; i++)
{
    var packet = new byte[random.Next(128)]; random.NextBytes(packet);
    Check(!PingSignal.Decode(packet, out _, out _), "ping fuzz");
}
Console.WriteLine($"PASS: {checks} total codec checks (including context signals)");
TransportTests.Regression.Run();
var catalog = System.IO.Path.GetFullPath("assets/catalog.json");
var settingsFile = System.IO.Path.GetFullPath("tests/obj/settings-check.json");
if (System.IO.File.Exists(settingsFile)) System.IO.File.Delete(settingsFile);
var settings = new TabSettings(catalog, settingsFile);
Check(settings.Groups["130"].Count == 8 && settings.Name("130") == "苍鲤", "new character category and name");
settings.State.Order.Remove("130"); settings.State.Selected = "124"; settings.Save();
var extended = new TabSettings(catalog, settingsFile);
Check(extended.State.Order.Last() == "130" && extended.State.Selected == "124" && extended.Enabled.Contains("130"), "append new category without losing saved selection");
System.IO.File.Delete(settingsFile);
settings = new TabSettings(catalog, settingsFile);
Check(settings.State.Selected == "101", "default tab");
var other = settings.State.Order[1]; settings.Select(other); settings.Move(other, -1); settings.Enable("101", false);
var reopened = new TabSettings(catalog, settingsFile);
reopened.State.MessageDuration = 8.5; reopened.State.PingKey = "F8"; reopened.Save();
var rebound = new TabSettings(catalog, settingsFile);
Check(rebound.State.PingKey == "F8", "persist key");
Check(reopened.State.Selected == other && reopened.State.Order[0] == other && !reopened.Enabled.Contains("101"), "persist selection order disabled");
foreach (var tab in reopened.State.Order.ToArray()) reopened.Enable(tab, false);
Check(!new TabSettings(catalog, settingsFile).Enabled.Any(), "all disabled persists");
reopened.Enable("101", true); reopened.Select("101");
reopened.ToggleFavorite(reopened.Groups["101"][0]);
reopened.Select(TabSettings.Starred);
reopened.State.ChatKey = "F9"; reopened.Save();
var favorites = new TabSettings(catalog, settingsFile);
Check(favorites.State.ChatKey == "F9" && favorites.State.Selected == TabSettings.Starred &&
    favorites.Items(TabSettings.Starred).Single() == favorites.Groups["101"][0], "favorites, selected tab and chat key persist");
System.IO.File.Delete(settingsFile);
Console.WriteLine("PASS: tab default, selection, order, enabled state, all-off and re-enable persist");
string migrationRoot = Path.GetFullPath("tests/obj/migration");
Directory.CreateDirectory(Path.Combine(migrationRoot, "SpireEmotes"));
File.WriteAllText(Path.Combine(migrationRoot, "SpireEmotes", "settings.json"), "{\"Selected\":\"102\"}", new System.Text.UTF8Encoding(false));
var migrated = new TabSettings(catalog, Path.Combine(migrationRoot, "AstralEmotes", "settings.json"));
Check(migrated.State.Selected == "102" && migrated.State.PingKey == "Alt", "legacy settings migration");
Console.WriteLine("PASS: legacy settings migrate and new settings persist");

RewardRegression.Run();
EventRewardRegression.Run();
LocalizationRegression.Run();
Check(rebound.State.MessageDuration == 8.5, "persist decimal duration");
var enemies = new (uint Id, string Name)[] { (6, "Slime"), (4, "Slime"), (5, "Cultist") };
Check(EnemyNames.Display("Slime", 4, enemies) == "Slime1", "same-name numbering starts at one");
Check(EnemyNames.Display("Slime", 6, enemies) == "Slime2", "same-name numbering follows spawn ID, not input order");
Check(EnemyNames.Display("Cultist", 5, enemies) == "Cultist", "unique names omit numbering");
Check(EnemyNames.Display("Slime", 6, enemies.Where(e => e.Id != 4)) == "Slime", "last living duplicate omits numbering");
Console.WriteLine("PASS: enemy display numbers only distinguish matching living names");

int[] strikes = [0, 1, 0];
Check(CardGroupName.Format("Strike", 0, strikes) == "Strikex2", "two unupgraded copies");
Check(CardGroupName.Format("Strike+", 1, strikes) == "Strike+", "single upgraded copy omits count");
int[] searingBlows = [4, 0, 2, 4, 2, 2];
Check(CardGroupName.Format("Searing Blow+2", 2, searingBlows) == "Searing Blow+2x3", "exact +2 count");
Check(CardGroupName.Format("Searing Blow+4", 4, searingBlows) == "Searing Blow+4x2", "exact +4 count");
Check(CardGroupName.Format("Searing Blow", 0, searingBlows) == "Searing Blow", "single base copy");
Console.WriteLine("PASS: card quantities count only the selected upgrade level");
var relics = new MegaCrit.Sts2.Core.Models.RelicModel[] { new(1,3), new(2), new(1,2) };
var potions = new MegaCrit.Sts2.Core.Models.PotionModel[] { new(8), new(9), new(8) };
Check(ItemQuantity.Title("R", ItemQuantity.Relics(relics, relics[0])) == "Rx2", "count matching inventory entries regardless of stacks");
Check(ItemQuantity.Title("R", ItemQuantity.Relics(relics, relics[1])) == "R", "single relic");
Check(ItemQuantity.Title("P", ItemQuantity.Potions(potions, potions[0])) == "Px2", "duplicate potion slots");
Check(ItemQuantity.Title("P", ItemQuantity.Potions(potions, potions[1])) == "P", "single potion");
LanRegression.Run();
