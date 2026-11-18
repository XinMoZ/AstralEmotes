namespace AstralEmotes;

public static class CardGroupName
{
    public static string Format(string baseName, string selectedTitle, bool multiUpgrade, IEnumerable<int> upgradeLevels)
    {
        var levels = upgradeLevels.ToArray();
        if (levels.Length <= 1) return selectedTitle;
        string title = levels.All(x => x == levels[0]) ? selectedTitle
            : baseName + (multiUpgrade ? $"(+{levels.Max()})" : "(+)");
        return $"{title}x{levels.Length}";
    }
}
