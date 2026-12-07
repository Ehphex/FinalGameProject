namespace PixelCharacterGenerator
{
    /// <summary>
    /// Kinds of parts the generator puts on the character. Values must stay contiguous from 0 (they index arrays).
    /// To add a slot: add a value here, put the art into Art/Parts/&lt;Slot&gt; and (optionally) place it in
    /// <see cref="CharacterSchema.DrawOrder"/> - everything else (library, look, generator, views) follows automatically.
    /// </summary>
    public enum PartSlot { Hat = 0, Hair = 1, Eyes = 2, Top = 3, Pants = 4 }

    /// <summary>Colour scheme (colour-wheel harmony) for the clothes and the hat.</summary>
    public enum PaletteHarmony
    {
        Auto = 0, Monochrome = 1, Analogous = 2, Complementary = 3, SplitComplementary = 4, Triadic = 5, Neutral = 6,
    }
}
