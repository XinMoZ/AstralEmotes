using System.Collections;
using System.Reflection;
using MegaCrit.Sts2.Core.Models;
namespace AstralEmotes;

// Stable uses LobbyPlayer; public-beta uses StartRunLobbyPlayer. Avoid binding either list signature.
public static class LobbyCompatibility
{
    private static readonly Dictionary<Type, (FieldInfo Id, FieldInfo Character)> fields = new();
    public static IEnumerable<(ulong Id, CharacterModel? Character)> Players(object? lobby)
    {
        if (lobby?.GetType().GetProperty("Players")?.GetValue(lobby) is not IEnumerable players) yield break;
        foreach (object player in players)
        {
            var type = player.GetType();
            if (!fields.TryGetValue(type, out var access))
            {
                var id = type.GetField("id"); var character = type.GetField("character");
                if (id == null || character == null) throw new MissingMemberException(type.FullName, "id/character");
                fields[type] = access = (id, character);
            }
            yield return ((ulong)access.Id.GetValue(player)!, access.Character.GetValue(player) as CharacterModel);
        }
    }
}
