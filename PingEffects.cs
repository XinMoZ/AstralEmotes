using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;
namespace AstralEmotes;

public static class PingEffects
{
    private static readonly Dictionary<ulong, ulong> deadlines = new();
    public static void Show(ulong sender, PingSignal ping)
    {
        if (ping.Kind is not (>= PingKind.EnemyCaution and <= PingKind.EnemyFocus)) return;
        var enemy = PingTargets.Run?.GetPlayer(sender)?.Creature.CombatState?.Enemies.FirstOrDefault(e => e.CombatId == ping.Target);
        var node = enemy == null ? null : NCombatRoom.Instance?.GetCreatureNode(enemy);
        if (node == null) return;
        ulong key = node.GetInstanceId();
        bool active = deadlines.ContainsKey(key); deadlines[key] = Time.GetTicksMsec() + 1800;
        if (!active) Flash(node, key);
    }
    private static async void Flash(MegaCrit.Sts2.Core.Nodes.Combat.NCreature node, ulong key)
    {
        var body = node.Body;
        var parent = body.GetParent();
        int index = body.GetIndex();
        var group = new SilhouetteOutline { Name = "AstralEmotesSilhouette" };
        try
        {
            // Identity transform preserves body animation coordinates and all existing materials.
            parent.AddChild(group); parent.MoveChild(group, index); body.Reparent(group, false);
            while (GodotObject.IsInstanceValid(node) && node.IsInsideTree() && Time.GetTicksMsec() < deadlines[key])
                await node.ToSignal(node.GetTree().CreateTimer(.1), SceneTreeTimer.SignalName.Timeout);
        }
        catch (ObjectDisposedException) { }
        finally
        {
            deadlines.Remove(key);
            if (GodotObject.IsInstanceValid(body) && GodotObject.IsInstanceValid(parent) && body.GetParent() == group)
            {
                body.Reparent(parent, false); parent.MoveChild(body, Math.Min(index, parent.GetChildCount() - 1));
            }
            if (GodotObject.IsInstanceValid(group)) group.QueueFree();
        }
    }
}