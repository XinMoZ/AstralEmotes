using Godot;
namespace AstralEmotes;

public static class PreviewLayer
{
    public static void Raise(Control preview)
    {
        // ZIndex cannot cross CanvasLayers: messages live on layer 30.
        var layer = new CanvasLayer { Layer = (EmoteOverlay.Instance?.Layer ?? 30) + 1 };
        preview.GetParent().AddChild(layer);
        preview.Reparent(layer, keepGlobalTransform: true);
        preview.TreeExited += () => { if (GodotObject.IsInstanceValid(layer) && !layer.IsQueuedForDeletion()) layer.QueueFree(); };
    }
}
