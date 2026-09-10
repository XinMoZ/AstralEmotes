using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AstralEmotes;

public static class LocalizationRegression
{
    public static void Run()
    {
        string path = Path.GetFullPath("assets/localization.json");
        var languages = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(path, Encoding.UTF8))!;
        var zh = languages["zh"]; var en = languages["en"];
        if (!zh.Keys.Order().SequenceEqual(en.Keys.Order())) throw new Exception("translation keys differ between languages");
        string[] Tokens(string text) => Regex.Matches(text, @"\{(\w+)\}").Select(m => m.Value).Order().ToArray();
        foreach (var key in zh.Keys)
        {
            if (!Tokens(zh[key]).SequenceEqual(Tokens(en[key]))) throw new Exception("translation placeholder mismatch: " + key);
            if (string.IsNullOrWhiteSpace(en[key]) || Regex.IsMatch(en[key], @"[\u4e00-\u9fff]")) throw new Exception("missing English text: " + key);
        }
        var catalog = new TextCatalog(path);
        if (catalog.Get("unknown", "ping.Orb") != en["ping.Orb"]) throw new Exception("English fallback failed");
        for (int i=0; i<16; i++) if (!en.ContainsKey("phrase."+i)) throw new Exception("missing phrase translation");
        Console.WriteLine($"PASS: {zh.Count} matching Chinese/English keys, placeholders, English coverage and fallback");
    }
}
