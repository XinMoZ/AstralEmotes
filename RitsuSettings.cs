using System.Reflection;
using Godot;

namespace AstralEmotes;

// Resolve the optional framework only after its assemblies have been loaded by the mod loader.
internal static class RitsuSettings
{
    private static bool registered;
    internal static bool TryRegister()
    {
        if (registered) return true;
        var api = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("STS2RitsuLib.RitsuLibFramework")).FirstOrDefault(t => t != null);
        if (api == null) return false;
        try
        {
            var register = api.GetMethod("RegisterModSettings")!;
            register.Invoke(null, ["AstralEmotes", Callback(register, 1, nameof(Page)), null]);
            registered = true;
        }
        catch (Exception ex)
        {
            GD.PushWarning("[AstralEmotes] RitsuLib settings registration failed: " + ex.GetBaseException().Message);
        }
        return registered;
    }

    private static Delegate Callback(MethodInfo method, int index, string name) =>
        typeof(RitsuSettings).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!
            .CreateDelegate(method.GetParameters()[index].ParameterType);

    private static void Page(object page)
    {
        var title = page.GetType().GetMethod("WithTitle")!;
        title.Invoke(page, [Literal(title.GetParameters()[0].ParameterType, "AstralEmotes")]);
        var section = page.GetType().GetMethod("AddSection")!;
        section.Invoke(page, ["settings", Callback(section, 1, nameof(Section))]);
    }
    private static object Literal(Type type, string value) =>
        type.GetMethod("Literal", [typeof(string)])!.Invoke(null, [value])!;

    private static void Section(object section)
    {
        var custom = section.GetType().GetMethod("AddCustom")!;
        custom.Invoke(section, ["controls", Literal(custom.GetParameters()[1].ParameterType, "AstralEmotes"),
            Callback(custom, 2, nameof(CreateControls)), null, null]);
    }
    private static Control CreateControls(object host) => EmoteOverlay.Instance!.CreateHostedSettings();
}
