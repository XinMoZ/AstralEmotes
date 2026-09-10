using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;
namespace AstralEmotes;

public static class PingEffects
{
    private static readonly Dictionary<ulong, ulong> deadlines = new();
    public static void Show(ulong sender, PingSignal ping)
    {
        if (ping.Kind is not (>= PingKind.EnemyCaution and <= PingKind.EnemyFocus) && ping.Kind != PingKind.Ally) return;
        var combat = PingTargets.Run?.GetPlayer(sender)?.Creature.CombatState;
        var enemy = (ping.Kind == PingKind.Ally ? combat?.Allies : combat?.Enemies)?.FirstOrDefault(e => e.CombatId == ping.Target);
        var node = enemy == null ? null : NCombatRoom.Instance?.GetCreatureNode(enemy);
        if (node == null) return;
        ulong key = node.GetInstanceId();
        bool active = deadlines.ContainsKey(key); deadlines[key] = Time.GetTicksMsec() + 1800;
        if (!active) Flash(node, key, ping.Kind == PingKind.Ally ? Colors.Red : null);
    }
    private static async void Flash(MegaCrit.Sts2.Core.Nodes.Combat.NCreature node, ulong key, Color? color)
    {
        var body = node.Body;
        OutlineLease? outline = null;
        try
        {
            outline = new OutlineLease(body, color);
            while (GodotObject.IsInstanceValid(node) && node.IsInsideTree() && ReferenceEquals(body, node.Body) && Time.GetTicksMsec() < deadlines[key])
                await node.ToSignal(node.GetTree().CreateTimer(.1), SceneTreeTimer.SignalName.Timeout);
        }
        catch (ObjectDisposedException) { }
        finally
        {
            deadlines.Remove(key);
            outline?.Dispose();
        }
    }
}
