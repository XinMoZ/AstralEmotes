using System.Text;
using System.Text.Json;
namespace AstralEmotes;

// UTF-8, editable translations. No executable formatting language or markup.
public sealed class TextCatalog
{
    private readonly Dictionary<string, Dictionary<string, string>> languages;
    public TextCatalog(string path) => languages = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(path, Encoding.UTF8)) ?? new();
    public TextCatalog(Stream stream) => languages = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(stream) ?? new();
    public string Get(string language, string key) => languages.GetValueOrDefault(language)?.GetValueOrDefault(key)
        ?? languages.GetValueOrDefault("en")?.GetValueOrDefault(key) ?? key;
}
