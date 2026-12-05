using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer;

namespace AstralEmotes;

[HarmonyPatch]
internal static class RelayHandshake
{
    private static MethodInfo? Handler => typeof(NetClientGameService).GetMethod("HandshakeSucceeded");
    private static bool Prepare() => Handler != null;
    private static MethodBase TargetMethod() => Handler!;
    private static void Postfix(NetClientGameService __instance, ulong __0, object __1) =>
        LanRelay.ObserveVersion(__instance, __0, __1);
}
