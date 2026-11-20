namespace AstralEmotes;

public static class CardGroupName
{
    public static string Format(string selectedTitle, int selectedLevel, IEnumerable<int> sameModelLevels)
    {
        int count = sameModelLevels.Count(level => level == selectedLevel);
        return count > 1 ? $"{selectedTitle}x{count}" : selectedTitle;
    }
}
