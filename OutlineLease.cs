using Godot;
namespace AstralEmotes;

// Redirect rendering only: Spine nodes retain their parent, paths, visibility and tree lifecycle.
public sealed class OutlineLease : IDisposable
{
    private readonly CanvasItem body;
    private readonly CanvasItem? parent;
    private readonly Rid originalParent;
    private bool disposed;
    private readonly SilhouetteOutline group;
    public OutlineLease(CanvasItem body, Color? color = null)
    {
        this.body = body;
        Node? ancestor = body.GetParent();
        while (ancestor != null && ancestor is not CanvasItem) ancestor = ancestor.GetParent();
        parent = ancestor as CanvasItem;
        originalParent = parent?.GetCanvasItem() ?? body.GetCanvas();
        group = new SilhouetteOutline { Name = "AstralEmotesSilhouette" };
        if (color is { } tint) ((ShaderMaterial)group.Material).SetShaderParameter("outline_color", tint);
        body.GetParent().AddChild(group);
        body.GetParent().MoveChild(group, body.GetIndex());
        RenderingServer.CanvasItemSetParent(body.GetCanvasItem(), group.GetCanvasItem());
    }
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (GodotObject.IsInstanceValid(body) && body.IsInsideTree() && (parent == null || GodotObject.IsInstanceValid(parent)))
            RenderingServer.CanvasItemSetParent(body.GetCanvasItem(), originalParent);
        if (GodotObject.IsInstanceValid(group)) group.QueueFree();
    }
}
