using Godot;
using System.Text.Json;
namespace AstralEmotes;
public partial class EmoteArt : Control
{
    public int EmoteId { get; set; }
    public Control? ClipArea { get; set; }
    private Texture2D? texture;
    private int width, height, columns, frame;
    private double[] durations = [1000];
    private double elapsed;
    private bool loaded;
    private static Dictionary<int, int>? aliases;
    private static int ResolveAsset(int id)
    {
        if (aliases == null)
        {
            using var catalog = JsonDocument.Parse(System.IO.File.ReadAllText(AssetPath("catalog.data"), System.Text.Encoding.UTF8));
            aliases = catalog.RootElement.EnumerateArray().Where(x => x.TryGetProperty("alias", out _)).ToDictionary(x => x.GetProperty("id").GetInt32(), x => x.GetProperty("alias").GetInt32());
        }
        return aliases.GetValueOrDefault(id, id);
    }
    public static string AssetPath(string file)
    {
        if (file.StartsWith("emote_") && int.TryParse(System.IO.Path.GetFileNameWithoutExtension(file)[6..], out int id)) file = $"emote_{ResolveAsset(id):000}" + System.IO.Path.GetExtension(file);
#if UI_QA
        return ProjectSettings.GlobalizePath("res://../../assets/" + file);
#else
        return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Entry).Assembly.Location)!, "assets", file);
#endif
    }
    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;
    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || (ClipArea != null && !GetGlobalRect().Intersects(ClipArea.GetGlobalRect())))
        {
            if (texture != null) { texture.Dispose(); texture = null; loaded = false; }
            return;
        }
        if (!loaded)
        {
            loaded = true;
            try
            {
                using var image = Image.LoadFromFile(AssetPath($"emote_{EmoteId:000}.png"));
                if (image == null || image.IsEmpty()) return;
                texture = ImageTexture.CreateFromImage(image);
                using var meta = JsonDocument.Parse(System.IO.File.ReadAllText(AssetPath($"emote_{EmoteId:000}.json"), System.Text.Encoding.UTF8));
                var json = meta.RootElement;
                width = json.GetProperty("width").GetInt32(); height = json.GetProperty("height").GetInt32();
                columns = json.GetProperty("columns").GetInt32();
                durations = json.GetProperty("durations").EnumerateArray().Select(x => Math.Clamp(x.GetDouble(), 20, 60000)).ToArray();
                frame = 0; elapsed = 0; QueueRedraw();
            }
            catch (Exception ex) { GD.PushWarning($"[AstralEmotes] asset {EmoteId}: {ex.Message}"); }
        }
        if (texture == null || durations.Length < 2) return;
        elapsed += delta * 1000;
        if (elapsed >= durations[frame])
        {
            elapsed %= durations.Sum();
            while (elapsed >= durations[frame]) { elapsed -= durations[frame]; frame = (frame + 1) % durations.Length; }
            QueueRedraw();
        }
    }
    public override void _Draw()
    {
        if (texture == null || width == 0 || columns == 0) return;
        var scale = Mathf.Min(Size.X / width, Size.Y / height);
        var drawn = new Vector2(width, height) * scale;
        DrawTextureRectRegion(texture, new Rect2((Size - drawn) / 2, drawn), new Rect2(frame % columns * width, frame / columns * height, width, height));
    }
    public override void _ExitTree() => texture?.Dispose();
}
