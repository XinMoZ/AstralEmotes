using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using MegaCrit.Sts2.addons.mega_text;
namespace AstralEmotes;

[HarmonyPatch(typeof(NSettingsScreen), nameof(NSettingsScreen._Ready))]
public static class SettingsIntegration
{
    private static void Postfix(NSettingsScreen __instance)
    {
        var list = __instance.GetNodeOrNull<VBoxContainer>("%GeneralSettings/VBoxContainer");
        if (list == null || list.HasNode("AstralEmotesSettings")) return;
        // Clone an unmounted vanilla scene: no feedback-page handlers or other mod entries are copied.
        using var packed = ResourceLoader.Load<PackedScene>("res://scenes/screens/settings_screen.tscn");
        var template = packed.Instantiate();
        try
        {
            var source = PingTargets.Walk(template).OfType<NOpenFeedbackScreenButton>().FirstOrDefault();
            if (source == null) { GD.PushWarning("[AstralEmotes] native settings button template missing"); return; }
            var button = (NOpenFeedbackScreenButton)source.Duplicate(14); // groups, scripts, instantiation; exclude signals
            button.Name = "AstralEmotesSettings";
            button.Ready += () => button.GetNode<MegaLabel>("Label").SetTextAutoSize("AstralEmotes · 模组配置");
            button.Connect("Released", Callable.From<Control>(_ => EmoteOverlay.Instance?.OpenSettings()));
            list.AddChild(button);
            if (list.GetNodeOrNull<Control>("SendFeedback") is { } feedback) list.MoveChild(button, feedback.GetIndex());
        }
        finally { template.Free(); }
    }
}
