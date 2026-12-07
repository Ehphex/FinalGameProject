using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Shading of the recoloured regions. Every tone keeps the colour ratios of the original art ("NEW CHARACTER"),
    /// so the default colours give back the original picture exactly and any other colour is shaded the same way.
    /// The art builder (EditorTools.Art.ArtFrames.Shade) uses the same constants.
    /// </summary>
    public static class CharacterShading
    {
        public static readonly Color32 Black = new Color32(0, 0, 0, 255);
        public static readonly Color32 White = new Color32(255, 255, 255, 255);
        public static readonly Color32 FlashRed = new Color32(180, 32, 42, 255);

        /// <summary>Colour the cheeks are pulled towards for the Flush tones.</summary>
        public static readonly Vector3 FlushTarget = new Vector3(226, 90, 90);
        // double: the art builder computes in double and must round exactly like before
        /// <summary>How far the Flush tones move towards <see cref="FlushTarget"/>.</summary>
        public const double FlushAmount = 0.3;
        /// <summary>How far a Light tone without a ratio in the art moves towards white.</summary>
        public const double LightenAmount = 0.3;
        /// <summary>A Deep tone without a ratio in the art = the Dark ratio times this.</summary>
        public const double DeepFactor = 0.8;

        // original base colour + tone colours of the regions (the same table as ArtFrames.Original in the art builder)
        static readonly Color32 SkinLight = new Color32(235, 200, 167, 255), SkinDark = new Color32(211, 160, 132, 255);
        static readonly Color32 WarmLight = new Color32(143, 82, 82, 255), WarmDark = new Color32(106, 57, 72, 255),
            WarmDeep = new Color32(86, 38, 60, 255);
        static readonly Color32 ShoeDark = new Color32(91, 45, 59, 255);
        static readonly Color32 ShirtLight = new Color32(252, 236, 209, 255), ShirtDark = new Color32(219, 201, 180, 255);
        static readonly Color32 PantsLight = new Color32(74, 87, 134, 255), PantsDark = new Color32(62, 59, 102, 255);

        static Vector3 R(Color32 tone, Color32 baseColor) =>
            new Vector3(tone.r / (float)Mathf.Max(1, baseColor.r), tone.g / (float)Mathf.Max(1, baseColor.g),
                tone.b / (float)Mathf.Max(1, baseColor.b));

        static readonly Vector3 GenericDark = R(WarmDark, WarmLight);

        /// <summary>Ratio of a tone to the base colour from the original art; false if the art has no such tone.</summary>
        static bool Ratio(CharacterRegion region, CharacterTone tone, out Vector3 r)
        {
            r = Vector3.one;
            switch (region)
            {
                case CharacterRegion.Skin when tone == CharacterTone.Dark: r = R(SkinDark, SkinLight); return true;
                case CharacterRegion.Hair:
                case CharacterRegion.Top:
                    if (tone == CharacterTone.Dark) { r = R(WarmDark, WarmLight); return true; }
                    if (tone == CharacterTone.Deep) { r = R(WarmDeep, WarmLight); return true; }
                    return false;
                case CharacterRegion.Shirt when tone == CharacterTone.Dark: r = R(ShirtDark, ShirtLight); return true;
                case CharacterRegion.Pants when tone == CharacterTone.Dark: r = R(PantsDark, PantsLight); return true;
                case CharacterRegion.Shoes:
                    if (tone == CharacterTone.Dark) { r = R(ShoeDark, WarmDark); return true; }
                    if (tone == CharacterTone.Light) { r = R(WarmLight, WarmDark); return true; }
                    return false;
            }
            return false;
        }

        /// <summary>The colour of a tone of a region painted with <paramref name="c"/> (same maths as ArtFrames.Shade in the art builder).</summary>
        public static Color32 Shade(Color32 c, CharacterRegion region, CharacterTone tone)
        {
            var v = new Vector3(c.r, c.g, c.b);
            switch (tone)
            {
                case CharacterTone.Base:
                    return new Color32(c.r, c.g, c.b, 255);
                case CharacterTone.Flush:
                case CharacterTone.FlushDark:
                {
                    Color32 s = Shade(c, region, tone == CharacterTone.Flush ? CharacterTone.Base : CharacterTone.Dark);
                    var sv = new Vector3(s.r, s.g, s.b);
                    return ToColor(sv + (FlushTarget - sv) * (float)FlushAmount);
                }
            }

            if (!Ratio(region, tone, out Vector3 r))
            {
                // no such tone in the art: lighten towards white / darken with the region's (or the generic) dark ratio
                if (tone == CharacterTone.Light)
                    return ToColor(v + (new Vector3(255, 255, 255) - v) * (float)LightenAmount);
                if (!Ratio(region, CharacterTone.Dark, out r)) r = GenericDark;
                if (tone == CharacterTone.Deep) r *= (float)DeepFactor;
            }
            return ToColor(Vector3.Scale(v, r));
        }

        static Color32 ToColor(Vector3 v) =>
            new Color32((byte)Mathf.Clamp(Mathf.Round(v.x), 0, 255), (byte)Mathf.Clamp(Mathf.Round(v.y), 0, 255),
                (byte)Mathf.Clamp(Mathf.Round(v.z), 0, 255), 255);
    }
}
