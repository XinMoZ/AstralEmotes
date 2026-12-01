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
        if (EmoteOverlay.Instance != null) { Install(__instance); return; }

        void Unsubscribe()
        {
            Entry.OverlayReady -= InstallWhenReady;
            __instance.TreeExiting -= Unsubscribe;
        }
        void InstallWhenReady()
        {
            Unsubscribe();
            Install(__instance);
        }
        __instance.TreeExiting += Unsubscribe;
        Entry.OverlayReady += InstallWhenReady;
    }

    private static void Install(NSettingsScreen __instance)
    {
        if (RitsuSettings.TryRegister()) return;
        var list = __instance.GetNodeOrNull<VBoxContainer>("%GeneralSettings/VBoxContainer");
        if (list == null || list.HasNode("AstralEmotesSettings")) return;
        // Clone an unmounted vanilla scene: no feedback-page handlers or other mod entries are copied.
        using var packed = ResourceLoader.Load<PackedScene>("res://scenes/screens/settings_screen.tscn");
        var template = packed.Instantiate();
        try
        {
            var source = template.GetNodeOrNull<Control>("%GeneralSettings/VBoxContainer/SendFeedback");
            if (source == null) { GD.PushWarning("[AstralEmotes] native settings button template missing"); return; }
            var row = (Control)source.Duplicate(14); // groups, scripts, instantiation; exclude signals
            row.Name = "AstralEmotesSettings";
            var button = PingTargets.Walk(row).OfType<NOpenFeedbackScreenButton>().Single();
            row.Ready += () =>
            {
                row.GetNode<MegaRichTextLabel>("Label").Text = LocalText.Get("ui.settings");
                button.GetNode<MegaLabel>("Label").SetTextAutoSize(LocalText.Get("ui.configure"));
            };
            button.Connect("Released", Callable.From<Control>(_ => EmoteOverlay.Instance?.OpenSettings()));
            list.AddChild(row);
            if (list.GetNodeOrNull<Control>("SendFeedback") is { } feedback)
            {
                list.MoveChild(row, feedback.GetIndex());
                if (source.GetParent().GetNodeOrNull<Control>("SendFeedbackDivider") is { } divider)
                {
                    var line = divider.Duplicate(14);
                    line.Name = "AstralEmotesDivider";
                    list.AddChild(line);
                    list.MoveChild(line, feedback.GetIndex());
                }
            }
        }
        finally { template.Free(); }
    }
}
