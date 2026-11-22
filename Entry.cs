using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes;

namespace AstralEmotes;

[ModInitializer(nameof(Init))]
public static class Entry
{
    public static void Init()
    {
        new Harmony("xinmo.astral-emotes").PatchAll();
        if (NGame.Instance is { } game) MountLater(game);
        GD.Print("[AstralEmotes] 0.7.10 loaded; compatible with public v0.107.1 and public-beta v0.113.0");
    }

    private static void MountLater(NGame game) => Callable.From(() =>
    {
        if (GodotObject.IsInstanceValid(game) && game.GetNodeOrNull("AstralEmotes") == null)
        {
            game.AddChild(new EmoteOverlay { Name = "AstralEmotes" });
            RitsuSettings.TryRegister();
        }
    }).CallDeferred();

    [HarmonyPatch(typeof(NGame), nameof(NGame._Ready))]
    private static class Mount
    {
        private static void Postfix(NGame __instance)
        {
            MountLater(__instance);
        }
    }
}
