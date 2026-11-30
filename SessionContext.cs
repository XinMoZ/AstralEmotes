using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Runs;
namespace AstralEmotes;

// One source of identity for both character-selection rooms and active runs.
public static class SessionContext
{
    private static WeakReference<NCharacterSelectScreen>? selection;
    private static MegaCrit.Sts2.Core.Multiplayer.Game.Lobby.StartRunLobby? Lobby
    {
        get
        {
            if (selection?.TryGetTarget(out var screen) == true && GodotObject.IsInstanceValid(screen) && screen.IsVisibleInTree()) return screen.Lobby;
            return null;
        }
    }
    private static RunState? Run => RunManager.Instance.IsInProgress && !RunManager.Instance.IsCleaningUp ? RunManager.Instance.DebugOnlyGetState() : null;
    public static object? Key => (object?)Run ?? Lobby;
    public static INetGameService? Service => Run != null ? RunManager.Instance.NetService : Lobby?.NetService;
    private static readonly Lazy<Func<ulong, bool>?> isPuppet = new(() =>
        AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "SteamRandomMatchMod")?
            .GetType("SteamRandomMatchMod.Puppet.PuppetSession")?.GetMethod("IsFakePuppet", [typeof(ulong)])?
            .CreateDelegate<Func<ulong, bool>>());
    public static IEnumerable<ulong> Members
    {
        get
        {
            var players = Run is { } run ? run.Players.Select(p => p.NetId) : LobbyCompatibility.Players(Lobby).Select(p => p.Id);
            return isPuppet.Value is { } fake ? players.Where(id => !fake(id)) : players;
        }
    }
    public static CharacterModel? Character(ulong id) => Run is { } run ? run.GetPlayer(id)?.Character : LobbyCompatibility.Players(Lobby).FirstOrDefault(p => p.Id == id).Character;
    [HarmonyPatch(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen._Process))]
    private static class ObserveSelection
    {
        private static void Postfix(NCharacterSelectScreen __instance) => selection = new(__instance);
    }
}
