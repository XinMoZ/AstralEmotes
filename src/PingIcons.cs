using Godot;
namespace AstralEmotes;

public static class PingIcons
{
    private static readonly Dictionary<string, Texture2D> textures = new();
    public static Texture2D Pin(bool yellow)
    {
        string key = yellow ? "pin-yellow" : "pin-pink";
        if (textures.TryGetValue(key, out var cached)) return cached;
        string svg = System.IO.File.ReadAllText(EmoteArt.AssetPath("ping-cursor.svg"), System.Text.Encoding.UTF8);
        return textures[key] = Svg(yellow ? svg.Replace("#ff3790", "#ffd328") : svg);
    }
    public static Texture2D Glow()
    {
        if (textures.TryGetValue("glow", out var cached)) return cached;
        return textures["glow"] = Svg("<svg xmlns='http://www.w3.org/2000/svg' width='256' height='256'><defs><radialGradient id='g'><stop offset='0' stop-color='#ff168f' stop-opacity='.85'/><stop offset='.3' stop-color='#ff168f' stop-opacity='.65'/><stop offset='.65' stop-color='#ff168f' stop-opacity='.25'/><stop offset='1' stop-color='#ff168f' stop-opacity='0'/></radialGradient></defs><circle cx='128' cy='128' r='128' fill='url(#g)'/></svg>");
    }
    private static Texture2D Svg(string source)
    {
        using var image = new Image(); image.LoadSvgFromString(source); return ImageTexture.CreateFromImage(image);
    }
    public static Texture2D Get(PingKind kind)
    {
        string name = kind switch
        {
            PingKind.Heal => "heal", PingKind.Cards => "cards", PingKind.Energy => "energy",
            PingKind.EnemyCaution or PingKind.MapCaution => "caution",
            PingKind.MapMove => "move", PingKind.EnemyFocus or PingKind.MapFight => "fight", _ => "like"
        };
        if (textures.TryGetValue(name, out var texture)) return texture;
        string shape = name switch
        {
            "caution" => "<path d='M29 9h6l-1 29h-4Z' fill='white'/><circle cx='32' cy='48' r='4' fill='white'/>",
            "heal" => "<path d='M32 54 9 31C-5 12 18-1 32 16 46-1 69 12 55 31Z' fill='white'/><path d='M28 22h8v9h9v8h-9v9h-8v-9h-9v-8h9Z' fill='#444'/>",
            "cards" => "<rect x='19' y='8' width='31' height='43' rx='3' fill='none' stroke='white' stroke-width='5'/><path d='M11 17v39h31' fill='none' stroke='white' stroke-width='5'/>",
            "energy" => "<circle cx='32' cy='32' r='24' fill='none' stroke='white' stroke-width='4'/><path d='m32 8 7 17 17 7-17 7-7 17-7-17-17-7 17-7Z' fill='white'/>",
            "move" => "<circle cx='37' cy='10' r='6' fill='white'/><path d='m18 27 12-10 13 8 9 1M30 20l-6 19-12 13m12-13 14 3 5 12M25 37l9-14' fill='none' stroke='white' stroke-width='6' stroke-linecap='round' stroke-linejoin='round'/>",
            "fight" => "<path d='m10 7 10 6 30 35-5 5L12 18Zm44 0-3 13-32 33-5-5 30-35Z' fill='white'/><path d='m9 43 13 12m21 0 12-12M11 57l6-7m35 7-6-7' stroke='white' stroke-width='5' stroke-linecap='round'/>",
            _ => "<path d='M9 29h10v25H9Zm15 23V29l10-13 2-10c9-1 11 5 8 15l-2 5h10c7 0 8 4 6 10l-5 15c-1 4-5 5-11 5Z' fill='white'/>"
        };
        using var image = new Image(); image.LoadSvgFromString($"<svg xmlns='http://www.w3.org/2000/svg' width='64' height='64' viewBox='0 0 64 64'>{shape}</svg>");
        return textures[name] = ImageTexture.CreateFromImage(image);
    }
}
