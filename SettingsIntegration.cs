using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
namespace AstralEmotes;

// Same settings-page insertion point used by DanmakuSpire; no runtime library dependency.
[HarmonyPatch(typeof(NSettingsScreen), nameof(NSettingsScreen._Ready))]
public static class SettingsIntegration
{
    private static void Postfix(NSettingsScreen __instance)
    {
        var list = __instance.GetNodeOrNull<VBoxContainer>("%GeneralSettings/VBoxContainer");
        if (list == null || list.HasNode("AstralEmotesSettings")) return;
        var row = new HBoxContainer { Name = "AstralEmotesSettings", CustomMinimumSize = new(0, 64) };
        row.AddChild(new Label { Text = "AstralEmotes", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center });
        var button = new Button { Text = "模组配置", CustomMinimumSize = new(240, 56) };
        row.AddChild(button); button.Pressed += () => EmoteOverlay.Instance?.OpenSettings();
        list.AddChild(row);
        if (list.GetNodeOrNull<Control>("SendFeedback") is { } feedback) list.MoveChild(row, feedback.GetIndex());
    }
}
