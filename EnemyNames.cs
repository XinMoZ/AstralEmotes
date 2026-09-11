namespace AstralEmotes;

public static class EnemyNames
{
    // Combat IDs include players and summons. Only rank living, same-name enemies for display.
    public static string Display(string name, uint id, IEnumerable<(uint Id, string Name)> enemies)
    {
        var matching = enemies.Where(e => string.Equals(e.Name, name, StringComparison.Ordinal)).OrderBy(e => e.Id).ToArray();
        if (matching.Length <= 1) return name;
        int index = Array.FindIndex(matching, e => e.Id == id);
        return index < 0 ? name : name + (index + 1);
    }
}
