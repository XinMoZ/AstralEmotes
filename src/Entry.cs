using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes;

namespace AstralEmotes;

[ModInitializer(nameof(Init))]
public static class Entry
{
    public static void Init()
    {
        new Harmony("xinmo.astral-emotes").PatchAll();
        MountLater(NGame.Instance);
        GD.Print("[AstralEmotes] 0.7.12 loaded; compatible with public v0.107.1 and public-beta v0.114.0");
    }

    internal static event Action? OverlayReady;

    private static void MountLater(Node? game)
    {
        if (game == null || LocManager.Instance == null || !game.IsInsideTree()) return;
        Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(game) || !game.IsInsideTree() || game.GetNodeOrNull("AstralEmotes") != null) return;
            var overlay = new EmoteOverlay { Name = "AstralEmotes" };
            game.AddChild(overlay);
            if (!ReferenceEquals(EmoteOverlay.Instance, overlay)) return;
            RitsuSettings.TryRegister();
            OverlayReady?.Invoke();
        }).CallDeferred();
    }

    [HarmonyPatch(typeof(LocManager), nameof(LocManager.Initialize))]
    private static class LocalizationReady
    {
        private static void Postfix() => MountLater(NGame.Instance);
    }

    [HarmonyPatch(typeof(NGame), nameof(NGame._Ready))]
    private static class Mount
    {
        private static void Postfix(NGame __instance)
        {
            MountLater(__instance);
        }
    }
}
