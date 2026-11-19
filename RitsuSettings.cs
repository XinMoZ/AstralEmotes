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
        if (EmoteOverlay.Instance == null) return false;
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
        section.Invoke(page, ["general", Callback(section, 1, nameof(General))]);
        section.Invoke(page, ["categories", Callback(section, 1, nameof(Categories))]);
        section.Invoke(page, ["order", Callback(section, 1, nameof(Order))]);
    }
    private static object Literal(Type type, string value) =>
        type.GetMethod("Literal", [typeof(string)])!.Invoke(null, [value])!;

    private static EmoteOverlay Overlay => EmoteOverlay.Instance!;
    private static TabSettings Tabs => Overlay.Preferences;

    private static object Text(Type type, Func<string> read) =>
        type.GetMethod("Dynamic", [typeof(Func<string>)])!.Invoke(null, [read])!;

    private static void Title(object section, string key)
    {
        var method = section.GetType().GetMethod("WithTitle")!;
        method.Invoke(section, [Text(method.GetParameters()[0].ParameterType, () => LocalText.Get(key))]);
    }

    // Callback bindings let native controls edit the same JSON as the standalone settings.
    private static void Entry<T>(object section, string methodName, string id, Func<string> label,
        Func<T> read, Action<T> write, params object?[] options)
    {
        var method = section.GetType().GetMethods().Single(m => m.Name == methodName &&
            m.GetParameters().Length == 3 + options.Length &&
            m.GetParameters()[2].ParameterType.GetGenericArguments().FirstOrDefault() == typeof(T));
        var settingsAssembly = method.DeclaringType!.Assembly;
        var bindingType = settingsAssembly.GetType("STS2RitsuLib.Settings.ModSettingsCallbackValueBinding`1", true)!.MakeGenericType(typeof(T));
        var ctor = bindingType.GetConstructors().Single();
        var scope = Enum.Parse(ctor.GetParameters()[2].ParameterType, "Global");
        var binding = ctor.Invoke(["AstralEmotes", id, scope, read, write, (Action)(() => Tabs.Save())]);
        method.Invoke(section, [id, Text(method.GetParameters()[1].ParameterType, label), binding, .. options]);
    }

    private static void General(object section)
    {
        Title(section, "ui.general");
        void KeyBinding(bool chat)
        {
            string id = chat ? "chat_key" : "ping_key";
            Entry(section, "AddKeyBinding", id, () => LocalText.Get("ui.native_" + id),
                () => (chat ? Tabs.State.ChatKey : Tabs.State.PingKey), value =>
                {
                    string name = "";
                    if (!string.IsNullOrEmpty(value))
                    {
                        if (!Enum.TryParse<Key>(value, true, out var key)) key = OS.FindKeycodeFromString(value);
                        if (key is Key.None or Key.Escape || !Enum.IsDefined(key)) return;
                        name = key.ToString();
                        if (name == (chat ? Tabs.State.PingKey : Tabs.State.ChatKey)) return;
                    }
                    if (chat) Tabs.State.ChatKey = name;
                    else Tabs.State.PingKey = name;
                }, false, true, false, null);
        }
        KeyBinding(false);
        KeyBinding(true);
        Entry(section, "AddSlider", "message_duration", () => LocalText.Get("ui.duration"),
            () => Tabs.State.MessageDuration, value => Overlay.ApplyDuration(value), .1, 3600d, .1, null, null);
    }

    private static void Categories(object section)
    {
        Title(section, "ui.category_visibility");
        foreach (string id in Tabs.Groups.Keys.Order())
        {
            Entry(section, "AddToggle", "enabled_" + id, () => Tabs.Name(id),
                () => !Tabs.State.Disabled.Contains(id), enabled =>
                {
                    if (enabled) Tabs.State.Disabled.Remove(id); else Tabs.State.Disabled.Add(id);
                    Tabs.EnsureSelection();
                    Overlay.RefreshCategories();
                }, null, null);
        }
    }

    private static void Order(object section)
    {
        Title(section, "ui.category_order");
        foreach (string id in Tabs.Groups.Keys.Order())
        {
            Entry(section, "AddIntSlider", "position_" + id, () => Tabs.Name(id),
                () => Tabs.State.Order.IndexOf(id) + 1, position =>
                {
                    var order = Tabs.State.Order;
                    order.Remove(id);
                    order.Insert(Math.Clamp(position - 1, 0, order.Count), id);
                    Overlay.RefreshCategories();
                }, 1, Tabs.Groups.Count, 1, null, null);
        }
    }
}
