using Godot;
#if !UI_QA
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
#endif
namespace AstralEmotes;

public static class NativeFonts
{
    public static string Language
    {
        get
        {
#if UI_QA
            return LocalText.Language;
#else
            return LocManager.Instance.Language;
#endif
        }
    }
    public static Font ForLanguage(string language)
    {
#if UI_QA
        string path = language == "zh" ? "res://themes/fonts/zhs/noto_sans_mono_cjksc_regular_shared.tres" : "res://themes/kreon_regular_glyph_space_one.tres";
        return ResourceLoader.Exists(path) ? ResourceLoader.Load<Font>(path) : ThemeDB.FallbackFont;
#else
        return FontManager.GetSubstituteFont(language, FontType.Regular)
            ?? ResourceLoader.Load<Font>("res://themes/kreon_regular_glyph_space_one.tres");
#endif
    }
    public static Font Current => ForLanguage(Language);
    public static void Apply(Control control)
    {
        var font = Current;
        control.AddThemeFontOverride("font", font);
        if (control is RichTextLabel)
            foreach (string slot in new[] { "normal_font", "bold_font", "italics_font", "bold_italics_font", "mono_font" })
                control.AddThemeFontOverride(slot, font);
    }
}
