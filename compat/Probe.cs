using Godot;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

public partial class Probe : Node
{
    public override void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            if(args.Length is < 2 or > 3) throw new ArgumentException("Expected game-data and mod-DLL paths, optionally game PCK for font checks");
            string data = Path.GetFullPath(args[0]), modPath = Path.GetFullPath(args[1]);
            AssemblyLoadContext.Default.Resolving += (_, name) =>
            {
                string path = Path.Combine(data, name.Name + ".dll");
                return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
            };
            RunProbe(data, modPath);
            if (args.Length == 3)
            {
                if (!ProjectSettings.LoadResourcePack(args[2], false)) throw new Exception("Game resource pack failed to mount");
                var game = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(data,"sts2.dll"));
                var fontType = game.GetType("MegaCrit.Sts2.Core.Localization.Fonts.FontType",true)!;
                var needsSubstitution = game.GetType("MegaCrit.Sts2.Core.Localization.Fonts.FontManager",true)!.GetMethod("NeedsFontSubstitution")!;
                foreach (string language in new[] { "eng", "zhs", "zht", "jpn", "kor", "rus", "tha" })
                {
                    string path = "res://themes/kreon_regular_glyph_space_one.tres";
                    if ((bool)needsSubstitution.Invoke(null,[language])!)
                    {
                        string name = char.ToUpperInvariant(language[0]) + language[1..] + "FontPathSet";
                        var paths = Activator.CreateInstance(game.GetType("MegaCrit.Sts2.Core.Localization.Fonts.FontPathSets." + name,true)!)!;
                        path = (string)paths.GetType().GetMethod("GetPath")!.Invoke(paths,[Enum.Parse(fontType,"Regular")])!;
                    }
                    // Use the probe's initialized Godot binding; the JIT probe loads game bindings separately.
                    var font = ResourceLoader.Load<Font>(path);
                    if (font == null || font.GetStringSize("Astral", fontSize:22).X <= 0) throw new Exception("Missing native font: " + language);
                    GD.Print($"FONT PASS: {language}: {font.ResourcePath}");
                }
            }
            GetTree().Quit();
        }
        catch(Exception ex) { GD.PrintErr("COMPAT FAIL: " + ex); GetTree().Quit(1); }
    }
    private static void CheckRelicCounts(Assembly game, Assembly mod)
    {
        var relic = game.GetType("MegaCrit.Sts2.Core.Models.RelicModel", true)!;
        var count = mod.GetType("AstralEmotes.ItemQuantity", true)!.GetMethod("Relics", BindingFlags.Static | BindingFlags.NonPublic)!;
        var types = new[] { "TuningFork", "PenNib", "StoneCalendar", "Circlet" }
            .Select(name => game.GetType("MegaCrit.Sts2.Core.Models.Relics." + name, true)!).ToArray();
        var inventory = Array.CreateInstance(relic, types.Length + 1);
        for (int i = 0; i < types.Length; i++) inventory.SetValue(Activator.CreateInstance(types[i]), i);
        // One stackable Circlet still occupies one inventory entry.
        relic.GetProperty("StackCount")!.SetValue(inventory.GetValue(3), 7);
        foreach (var type in types)
        {
            inventory.SetValue(Activator.CreateInstance(type), types.Length);
            for (int i = 0; i < types.Length; i++)
            {
                var actual = (int)count.Invoke(null, [inventory, inventory.GetValue(i)])!;
                if (actual != (type == types[i] ? 2 : 1))
                    throw new Exception($"Unexpected inventory count for {types[i].Name}: {actual}");
            }
        }
        GD.Print("RELIC COUNT PASS: TuningFork, PenNib, StoneCalendar and Circlet count inventory entries");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RunProbe(string data, string modPath)
    {
        var game = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(data,"sts2.dll"));
        GD.Print("GAME: " + game.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
        var mod = AssemblyLoadContext.Default.LoadFromAssemblyPath(modPath);
        CheckRelicCounts(game, mod);
        var offers = mod.GetType("AstralEmotes.MerchantOfferTargets",true)!;
        var purchasePatch = offers.GetNestedType("BeforePurchase",BindingFlags.NonPublic)!;
        var targets = ((IEnumerable<MethodBase>)purchasePatch.GetMethod("TargetMethods",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,null)!).ToArray();
        var merchantEntry = game.GetType("MegaCrit.Sts2.Core.Entities.Merchant.MerchantEntry",true)!;
        bool modernMerchant = merchantEntry.GetMethod("OnTryPurchaseUnsynchronized") != null;
        if (targets.Length != (modernMerchant ? 1 : 2) || targets.Any(t=>t.Name != (modernMerchant ? "OnTryPurchaseUnsynchronized" : "OnTryPurchaseWrapper")))
            throw new Exception("Incorrect merchant purchase patch targets");
        if(modernMerchant)
        {
            var sync = offers.GetField("merchantSynchronizer",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null) as PropertyInfo;
            var getter = offers.GetField("getInventoryFor",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null) as MethodInfo;
            if(sync == null || getter == null || getter.ReturnType != game.GetType("MegaCrit.Sts2.Core.Entities.Merchant.MerchantInventory") || getter.GetParameters().Single().ParameterType != game.GetType("MegaCrit.Sts2.Core.Entities.Players.Player"))
                throw new Exception("Invalid merchant inventory adapter");
        }
        else if(offers.GetField("legacyInventories",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null) == null)
            throw new Exception("Missing legacy merchant inventories");
        var inventoryType = game.GetType("MegaCrit.Sts2.Core.Entities.Merchant.MerchantInventory",true)!;
        var emptyInventory = Activator.CreateInstance(inventoryType, new object?[] { null });
        offers.GetMethod("Capture")!.Invoke(null,[emptyInventory]);
        GD.Print($"MERCHANT PASS: {(modernMerchant ? "synchronizer inventory / unified purchase" : "room inventory / legacy purchase and removal")}");
        var special = game.GetType("MegaCrit.Sts2.Core.Rewards.SpecialCardReward",true)!;
        foreach (string field in new[] { "_card", "_customDescriptionEncounterSourceId" })
            if (special.GetField(field,BindingFlags.Instance|BindingFlags.NonPublic)==null) throw new Exception("Missing stolen-card field: " + field);
        var bossType = game.GetType("MegaCrit.sts2.Core.Nodes.TopBar.NTopBarBossIcon",true)!;
        if (bossType.GetProperty("ShouldOnlyShowSecondBossIcon",BindingFlags.Instance|BindingFlags.NonPublic)==null || bossType.GetField("_secondBossIcon",BindingFlags.Instance|BindingFlags.NonPublic)==null)
            throw new Exception("Missing top-bar boss selector");
        GD.Print("TARGET API PASS: stolen-card provenance and second-boss selectors present");
        int prepared = 0;
        foreach(var type in mod.GetTypes())
        {
            foreach(var method in type.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly).Cast<MethodBase>().Concat(type.GetConstructors(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static)))
            {
                if(method.ContainsGenericParameters || method.IsAbstract || method.GetMethodBody()==null) continue;
                try { RuntimeHelpers.PrepareMethod(method.MethodHandle); prepared++; }
                catch(Exception ex) { throw new Exception($"Method binding failed: {type.FullName}.{method.Name}",ex); }
            }
        }
        var lobbyType = game.GetType("MegaCrit.Sts2.Core.Multiplayer.Game.Lobby.StartRunLobby",true)!;
        var playersProperty = lobbyType.GetProperty("Players")!;
        var list = (System.Collections.IList)Activator.CreateInstance(playersProperty.PropertyType)!;
        var playerType = playersProperty.PropertyType.GetGenericArguments()[0];
        var character = RuntimeHelpers.GetUninitializedObject(game.GetType("MegaCrit.Sts2.Core.Models.Characters.Ironclad",true)!);
        foreach (ulong id in new ulong[] { 11, 22 })
        {
            object player = Activator.CreateInstance(playerType)!;
            playerType.GetField("id")!.SetValue(player,id);
            playerType.GetField("character")!.SetValue(player,character);
            list.Add(player);
        }
        var lobby = RuntimeHelpers.GetUninitializedObject(lobbyType);
        lobbyType.GetField("<Players>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(lobby,list);
        var reader = mod.GetType("AstralEmotes.LobbyCompatibility",true)!.GetMethod("Players")!;
        var result = ((System.Collections.IEnumerable)reader.Invoke(null,[lobby])!).Cast<object>().ToArray();
        if(result.Length != 2 || (ulong)result[1].GetType().GetField("Item1")!.GetValue(result[1])! != 22 || !ReferenceEquals(result[1].GetType().GetField("Item2")!.GetValue(result[1]),character))
            throw new Exception("Lobby identity/character compatibility failed");
        if(((System.Collections.IEnumerable)reader.Invoke(null,new object?[] { null })!).Cast<object>().Any()) throw new Exception("Null lobby failed");
        GD.Print($"LOBBY PASS: {playerType.Name} IDs and character identity");
        var harmonyAssembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(data,"0Harmony.dll"));
        var harmonyType = harmonyAssembly.GetType("HarmonyLib.Harmony",true)!;
        object harmony = Activator.CreateInstance(harmonyType,"xinmo.astral-emotes.compat-probe")!;
        harmonyType.GetMethod("PatchAll",[typeof(Assembly)])!.Invoke(harmony,[mod]);
        GD.Print($"COMPAT PASS: {prepared} method bodies prepared; all Harmony patches installed; {Path.GetFileName(modPath)}");
    }
}
