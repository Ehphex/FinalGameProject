namespace PixelCharacterGenerator
{
    /// <summary>
    /// What a pixel of the character is. Stored in the R channel of the mask sheets (CharacterMask.png, Art/Parts/...),
    /// the G channel holds the <see cref="CharacterTone"/>, the B channel the <see cref="CharacterMaskFormat"/> flags.
    /// The art builder (EditorTools.Art.R) takes its codes from here.
    /// </summary>
    public enum CharacterRegion : byte
    {
        None = 0, Outline = 1, Skin = 2, Eyes = 3, Hair = 4, Top = 5, Shirt = 6, Pants = 7, Shoes = 8,
        Hat = 9, HatAccent = 10, Accent = 11, White = 12, FlashRed = 14, FlashWhite = 15,
        /// <summary>Keeps the colour of Character.png (hearts, flashes, ghost, ground shadow...).</summary>
        Fixed = 255,
    }

    /// <summary>Shade of a region (G channel of the masks).</summary>
    public enum CharacterTone : byte { Dark = 0, Base = 1, Light = 2, Deep = 3, Flush = 4, FlushDark = 5 }

    /// <summary>How the mask sheets are encoded: R = <see cref="CharacterRegion"/>, G = <see cref="CharacterTone"/>, B = flags.</summary>
    public static class CharacterMaskFormat
    {
        /// <summary>B flag: the pixel is drawn behind the body (only where nothing is drawn yet).</summary>
        public const byte BehindFlag = 1;

        /// <summary>Number of <see cref="CharacterTone"/> values.</summary>
        public const int ToneCount = 6;

        /// <summary>
        /// True if the palette shader can draw a pixel with this R code: a region inside the palette
        /// (0..<see cref="CharacterPalette.Regions"/>-1) or <see cref="CharacterRegion.Fixed"/>.
        /// </summary>
        public static bool IsDrawableRegion(byte code) => code < CharacterPalette.Regions || code == (byte)CharacterRegion.Fixed;
    }
}
