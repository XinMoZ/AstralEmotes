using System.Text.RegularExpressions;
namespace AstralEmotes;

public static class LocalText
{
    private static readonly Lazy<TextCatalog> catalog = new(Load);
    private static TextCatalog Load()
    {
        try { return new(EmoteArt.AssetPath("localization.json")); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Godot.GD.PushWarning("[AstralEmotes] Invalid/missing localization.json; using bundled translations: " + ex.Message);
            using var stream = typeof(LocalText).Assembly.GetManifestResourceStream("AstralEmotes.Localization")!;
            return new(stream);
        }
    }
    public static string? LanguageOverride { get; set; }
    public static string Language
    {
        get
        {
            if (LanguageOverride != null) return LanguageOverride;
#if UI_QA
            return "zh";
#else
            string language = MegaCrit.Sts2.Core.Localization.LocManager.Instance.Language;
            return language is "zhs" or "zht" ? "zh" : "en";
#endif
        }
    }
    public static string Get(string key) => catalog.Value.Get(Language, key);
    public static string Format(string key, params (string Key, string Value)[] values)
    {
        var arguments = values.ToDictionary(x => x.Key, x => x.Value);
        return Regex.Replace(Get(key), @"\{(\w+)\}", m => arguments.GetValueOrDefault(m.Groups[1].Value, m.Value));
    }
    // Substitute each token once. A player's name containing {tokens} or [tags] stays literal.
    public static PingText Message(string key, params (string Key, TextPart Value)[] values)
    {
        var arguments = values.ToDictionary(x => x.Key, x => x.Value);
        string template = Get(key); int offset = 0;
        var parts = new List<TextPart>();
        foreach (Match match in Regex.Matches(template, @"\{(\w+)\}"))
        {
            parts.Add(new(template[offset..match.Index]));
            parts.Add(arguments.GetValueOrDefault(match.Groups[1].Value, new(match.Value)));
            offset = match.Index + match.Length;
        }
        parts.Add(new(template[offset..]));
        return new PingText("") { Parts = parts.ToArray() };
    }
}
