using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace AstralEmotes;

public sealed class TabSettings
{
    public const string Starred = "favorites";
    public sealed class Saved
    {
        public List<string> Order { get; set; } = [];
        public HashSet<string> Disabled { get; set; } = [];
        public string Selected { get; set; } = "101";
        public HashSet<int> Favorites { get; set; } = [];
        public string ChatKey { get; set; } = "Enter";
        public string PingKey { get; set; } = "Alt";
        public double MessageDuration { get; set; } = 6;
    }
    private readonly string path;
    public Saved State { get; private set; } = new();
    public Dictionary<string, List<int>> Groups { get; } = new();
    private Dictionary<string, string> names = new();
    public Func<string, string>? NameProvider { get; set; }
    public string Name(string id) => NameProvider?.Invoke(id) ?? names.GetValueOrDefault(id, id);
    public IEnumerable<string> Enabled => State.Order.Where(x => !State.Disabled.Contains(x));
    public TabSettings(string catalogPath, string settingsPath)
    {
        path = settingsPath;
        string legacy = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(path))!, "SpireEmotes", "settings.json");
        if (!File.Exists(path) && File.Exists(legacy)) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.Copy(legacy, path); }
        string textPath = Path.Combine(Path.GetDirectoryName(catalogPath)!, "localization.json");
        TextCatalog? text = null;
        try { if (File.Exists(textPath)) text = new(textPath); }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { }
        using var catalog = JsonDocument.Parse(File.ReadAllText(catalogPath, Encoding.UTF8));
        foreach (var item in catalog.RootElement.EnumerateArray())
        {
            if (item.TryGetProperty("alias", out _)) continue;
            var match = Regex.Match(item.GetProperty("source").GetString() ?? "", @"^UT Item Emoji (\d+) ");
            if (!match.Success) continue;
            string group = match.Groups[1].Value;
            if (text != null) names[group] = text.Get("zh", "category." + group);
            if (!Groups.TryGetValue(group, out var ids)) Groups[group] = ids = [];
            ids.Add(item.GetProperty("id").GetInt32());
        }
        try { if (File.Exists(path)) State = JsonSerializer.Deserialize<Saved>(File.ReadAllText(path, Encoding.UTF8)) ?? new(); }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { State = new(); }
        State.Order = (State.Order ?? []).Where(Groups.ContainsKey).Distinct().Concat(Groups.Keys.OrderBy(x => x).Where(x => !(State.Order ?? []).Contains(x))).ToList();
        State.Disabled ??= []; State.Disabled.RemoveWhere(x => !Groups.ContainsKey(x));
        State.MessageDuration = double.IsFinite(State.MessageDuration) && State.MessageDuration > 0 ? Math.Clamp(State.MessageDuration, .1, 3600) : 6;
        State.Favorites ??= [];
        var known = Groups.Values.SelectMany(ids => ids).ToHashSet();
        State.Favorites.IntersectWith(known);
        EnsureSelection();
    }
    public IEnumerable<string> VisibleTabs => Enabled.Prepend(Starred);
    public IEnumerable<int> Items(string id) => id == Starred ? State.Favorites.Order() : Groups[id];
    public void ToggleFavorite(int id)
    {
        if (!State.Favorites.Remove(id)) State.Favorites.Add(id);
        Save();
    }
    public void EnsureSelection() { if (State.Selected != Starred && !Enabled.Contains(State.Selected)) State.Selected = Enabled.FirstOrDefault() ?? Starred; }
    public void Select(string id) { if (id == Starred || Enabled.Contains(id)) { State.Selected = id; Save(); } }
    public void Enable(string id, bool enabled) { if (enabled) State.Disabled.Remove(id); else State.Disabled.Add(id); EnsureSelection(); Save(); }
    public void Move(string id, int direction)
    {
        int index = State.Order.IndexOf(id), target = index + direction;
        if (index < 0 || target < 0 || target >= State.Order.Count) return;
        (State.Order[index], State.Order[target]) = (State.Order[target], State.Order[index]); Save();
    }
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(State, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        File.Move(temp, path, true);
    }
}
