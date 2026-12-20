// CoffeeLake (C) 2026-*
// 
// The MonospaceFontExtension.cs represents <what?>
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

namespace Sunflower.Client.Service;
using System;
using Avalonia.Media;

public static class MonospaceFontExtension
{
    public static string Get()
    {
        var fontManager = FontManager.Current;

        foreach (var family in fontManager.SystemFonts)
        {
            var typeface = new Typeface(family);

            bool loaded;
            IGlyphTypeface? glyphTypeface;
            try
            {
                loaded = fontManager.TryGetGlyphTypeface(typeface, out glyphTypeface);
            }
            catch (FormatException)
            {
                // Typeface.Normalize / FormatException failsafe
                continue;
            }

            if (!loaded || glyphTypeface is null)
                continue;

            if (IsMonospace(glyphTypeface))
                return family.Name;
        }

        return FontFamily.Default.Name;
    }

    [Obsolete("I didn't found new way to measure monoscape font")]
    private static bool IsMonospace(IGlyphTypeface glyphTypeface)
    {
        var gI = glyphTypeface.GetGlyph('i');
        var gM = glyphTypeface.GetGlyph('M');
        var gW = glyphTypeface.GetGlyph('W');
        var gZero = glyphTypeface.GetGlyph('0');

        if (gI == 0 || gM == 0 || gW == 0 || gZero == 0)
            return false;

        var advance = glyphTypeface.GetGlyphAdvance(gI);
        return advance > 0
               && glyphTypeface.GetGlyphAdvance(gM) == advance
               && glyphTypeface.GetGlyphAdvance(gW) == advance
               && glyphTypeface.GetGlyphAdvance(gZero) == advance;
    }
}
