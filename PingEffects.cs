using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;
namespace AstralEmotes;

public static class PingEffects
{
    private static readonly Dictionary<ulong, double> deadlines = new();
    private const string OutlineShader = """
        shader_type canvas_item;
        uniform vec4 outline_color : source_color = vec4(1.0, 0.16, 0.57, 1.0);
        void fragment() {
            vec4 base = texture(TEXTURE, UV) * COLOR;
            vec2 px = TEXTURE_PIXEL_SIZE * 2.0;
            float nearby = 0.0;
            nearby = max(nearby, texture(TEXTURE, UV + vec2(px.x,0.0)).a);
            nearby = max(nearby, texture(TEXTURE, UV - vec2(px.x,0.0)).a);
            nearby = max(nearby, texture(TEXTURE, UV + vec2(0.0,px.y)).a);
            nearby = max(nearby, texture(TEXTURE, UV - vec2(0.0,px.y)).a);
            float inside = min(min(texture(TEXTURE,UV+vec2(px.x,0.0)).a,texture(TEXTURE,UV-vec2(px.x,0.0)).a),min(texture(TEXTURE,UV+vec2(0.0,px.y)).a,texture(TEXTURE,UV-vec2(0.0,px.y)).a));
            COLOR = mix(base, outline_color, clamp(nearby-inside,0.0,1.0));
            COLOR.a = max(base.a, nearby * 0.8);
        }
        """;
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
        var spine = node.Visuals.SpineBody;
        var body = node.Body;
        Material? original = spine?.GetNormalMaterial() ?? body.Material;
        using var shader = new Shader { Code = OutlineShader };
        using var material = new ShaderMaterial { Shader = shader };
        try
        {
            if (spine != null) spine.SetNormalMaterial(material); else body.Material = material;
            while (GodotObject.IsInstanceValid(node) && node.IsInsideTree() && Time.GetTicksMsec() < deadlines[key])
                await node.ToSignal(node.GetTree().CreateTimer(.1), SceneTreeTimer.SignalName.Timeout);
        }
        catch (ObjectDisposedException) { }
        finally
        {
            deadlines.Remove(key);
            if (GodotObject.IsInstanceValid(body))
            {
                if (spine != null) { if (spine.GetNormalMaterial() == material) spine.SetNormalMaterial(original); }
                else if (body.Material == material) body.Material = original;
            }
        }
    }
}
