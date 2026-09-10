using Godot;
namespace AstralEmotes;

// Composite the complete animated body before sampling alpha. Never replace slot materials.
public partial class SilhouetteOutline : CanvasGroup
{
    private const string Source = """
        shader_type canvas_item;
        render_mode unshaded;
        uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_nearest;
        uniform vec4 outline_color : source_color = vec4(1.0, 0.16, 0.57, 1.0);
        void fragment() {
            vec4 base = textureLod(screen_texture, SCREEN_UV, 0.0);
            float surrounding = 0.0;
            for (int i = 0; i < 24; i++) {
                float angle = float(i) * 6.2831853 / 24.0;
                vec2 offset = vec2(cos(angle), sin(angle)) * SCREEN_PIXEL_SIZE * 3.0;
                surrounding = max(surrounding, textureLod(screen_texture, SCREEN_UV + offset, 0.0).a);
            }
            float outer = surrounding * (1.0 - base.a);
            float alpha = base.a + outer;
            vec3 premultiplied = base.rgb + outline_color.rgb * outer;
            COLOR *= vec4(premultiplied / max(alpha, 0.0001), alpha);
        }
        """;
    public SilhouetteOutline()
    {
        FitMargin = 8; ClearMargin = 8;
        Material = new ShaderMaterial { Shader = new Shader { Code = Source } };
    }
}
