using System;
using UnityEngine;
using Random = System.Random;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// The colours of a look: natural body colours (skin, hair, eyes) and clothes from a colour-wheel harmony, with
    /// enough contrast between neighbouring regions. Swatches come from the profile; the numbers below are the
    /// tuning of the algorithm itself.
    /// </summary>
    public static class PaletteGenerator
    {
        // contrast needed between neighbours (ColorMath.Contrast)
        const float TopVsSkin = 0.18f, PantsVsTop = 0.2f, HairVsSkin = 0.2f, HatVsHair = 0.2f;
        // how often a part of the outfit uses a "safe" swatch instead of a scheme colour
        const float CreamShirtChance = 0.6f, DenimChance = 0.45f, NeutralPantsChance = 0.7f, TrimHatAccentChance = 0.55f;
        const int ContrastTries = 10;

        // ================================================================= body

        public static void RollBody(GenerationContext ctx)
        {
            Random r = ctx.Random;
            CharacterLook look = ctx.Look;
            CharacterGenerationProfile p = ctx.Profile;
            if (ctx.Library != null && ctx.Library.varySkin)
                ctx.SetColor(CharacterRegion.Skin, GenRandom.Pick(r, p.skins, 0.008f, 0.03f, 0.03f));

            bool fantasy = ctx.Library != null && GenRandom.Chance(r, ctx.Library.fantasyHairChance) && p.fantasyHair.Count > 0;
            var hairSource = fantasy ? p.fantasyHair : p.hairColors;
            ctx.SetColor(CharacterRegion.Hair, PickContrasting(r, look.GetColor(CharacterRegion.Skin), HairVsSkin,
                () => GenRandom.Pick(r, hairSource, 0.01f, 0.05f, 0.05f)));
            ctx.SetColor(CharacterRegion.Eyes, GenRandom.PickExact(r, p.eyeColors));
        }

        // ================================================================= clothes

        /// <summary>New clothes / hat colours from a colour scheme. Returns the scheme used (Auto resolved).</summary>
        /// <param name="newBaseHue">True = a fresh main colour; false = keep the current top colour as the base.</param>
        public static PaletteHarmony ApplyHarmony(GenerationContext ctx, PaletteHarmony harmony, bool newBaseHue)
        {
            Random r = ctx.Random;
            CharacterLook look = ctx.Look;
            CharacterGenerationProfile p = ctx.Profile;
            if (harmony == PaletteHarmony.Auto)
                harmony = p.autoHarmonies != null && p.autoHarmonies.Length > 0
                    ? p.autoHarmonies[r.Next(p.autoHarmonies.Length)]
                    : PaletteHarmony.Analogous;
            if (harmony == PaletteHarmony.Auto) harmony = PaletteHarmony.Analogous; // Auto listed in the profile
            bool neutral = harmony == PaletteHarmony.Neutral;
            if (ctx.IsLocked(CharacterRegion.Top)) newBaseHue = false; // a locked main colour is the base of the scheme

            float hue = ColorMath.Hue(newBaseHue ? GenRandom.PickExact(r, p.fabrics) : look.GetColor(CharacterRegion.Top));
            float[] h = SchemeHues(harmony, hue);

            // top: the main colour (a neutral one for the Neutral scheme), readable against the skin
            if (newBaseHue || neutral)
            {
                ctx.SetColor(CharacterRegion.Top, neutral
                    ? GenRandom.Pick(r, p.neutrals)
                    : Standout(r, h[0], GenRandom.Range(r, 0.4f, 0.68f), look.GetColor(CharacterRegion.Skin), TopVsSkin, 0.45f, 0.82f));
            }
            Color32 top = look.GetColor(CharacterRegion.Top);

            // shirt under the jacket: light, in a creamy neutral or a pale tint of the scheme
            ctx.SetColor(CharacterRegion.Shirt, GenRandom.Chance(r, CreamShirtChance)
                ? GenRandom.Pick(r, p.shirts, 0.01f, 0.03f, 0.02f)
                : ColorMath.HSV(h[2], GenRandom.Range(r, 0.12f, 0.28f), GenRandom.Range(r, 0.9f, 0.98f)));

            // pants: denim / neutral or the second colour of the scheme, darker - always readable against the top
            ctx.SetColor(CharacterRegion.Pants, PickContrasting(r, top, PantsVsTop, () =>
            {
                double roll = r.NextDouble();
                if (roll < DenimChance) return GenRandom.Pick(r, p.denim, 0.01f, 0.04f, 0.04f);
                if (roll < NeutralPantsChance || neutral) return GenRandom.Pick(r, p.neutrals);
                return ColorMath.HSV(h[1], GenRandom.Range(r, 0.35f, 0.6f), GenRandom.Range(r, 0.32f, 0.55f));
            }));

            ctx.SetColor(CharacterRegion.Shoes, GenRandom.Pick(r, p.shoes, 0.01f, 0.04f, 0.04f));

            // the "pop" colour: small details
            ctx.SetColor(CharacterRegion.Accent, ColorMath.HSV(h[2], GenRandom.Range(r, 0.55f, 0.8f), GenRandom.Range(r, 0.82f, 0.95f)));

            look.harmony = harmony;
            RollHatColors(ctx, h);
            return harmony;
        }

        /// <summary>Hat colours from the look's scheme (<paramref name="scheme"/> = its hues if already known).</summary>
        public static void RollHatColors(GenerationContext ctx, float[] scheme = null)
        {
            Random r = ctx.Random;
            CharacterLook look = ctx.Look;
            scheme ??= SchemeHues(EffectiveHarmony(look.harmony), ColorMath.Hue(look.GetColor(CharacterRegion.Top)));

            float hatHue = GenRandom.Chance(r, 0.5f) ? scheme[1] : scheme[2];
            ctx.SetColor(CharacterRegion.Hat,
                Standout(r, hatHue, GenRandom.Range(r, 0.45f, 0.72f), look.GetColor(CharacterRegion.Hair), HatVsHair, 0.5f, 0.88f));
            ctx.SetColor(CharacterRegion.HatAccent, GenRandom.Chance(r, TrimHatAccentChance)
                ? GenRandom.Jitter(r, ctx.Profile.hatTrimColor, 0.01f, 0.04f, 0.03f)
                : ColorMath.HSV(scheme[0], GenRandom.Range(r, 0.2f, 0.4f), GenRandom.Range(r, 0.88f, 0.97f)));
        }

        // ================================================================= schemes

        /// <summary>
        /// The scheme to use for a stored harmony: a look that was never generated (Auto) is treated as Analogous.
        /// </summary>
        public static PaletteHarmony EffectiveHarmony(PaletteHarmony harmony) =>
            harmony == PaletteHarmony.Auto ? PaletteHarmony.Analogous : harmony;

        /// <summary>The three hues of a scheme: main (top), second (pants / hat), pop (details).</summary>
        public static float[] SchemeHues(PaletteHarmony harmony, float hue)
        {
            float[] h = harmony switch
            {
                PaletteHarmony.Analogous => new[] { hue, hue + 0.08f, hue - 0.08f },
                PaletteHarmony.Complementary => new[] { hue, hue + 0.5f, hue + 0.5f },
                PaletteHarmony.SplitComplementary => new[] { hue, hue + 0.42f, hue + 0.58f },
                PaletteHarmony.Triadic => new[] { hue, hue + 1f / 3f, hue + 2f / 3f },
                _ => new[] { hue, hue, hue }, // monochrome / neutral
            };
            for (int i = 0; i < h.Length; i++) h[i] = Mathf.Repeat(h[i], 1f);
            return h;
        }

        /// <summary>Swatches of a scheme around a colour (for the editor).</summary>
        public static Color[] SchemePreview(PaletteHarmony harmony, Color main)
        {
            float[] h = SchemeHues(EffectiveHarmony(harmony), ColorMath.Hue(main));
            return new Color[] { ColorMath.HSV(h[0], 0.6f, 0.7f), ColorMath.HSV(h[1], 0.5f, 0.5f), ColorMath.HSV(h[2], 0.7f, 0.92f) };
        }

        // ================================================================= contrast

        /// <summary>A colour of this hue that stands out from <paramref name="against"/>.</summary>
        static Color32 Standout(Random r, float hue, float sat, Color32 against, float minContrast, float vMin, float vMax)
        {
            Color32 best = ColorMath.HSV(hue, sat, GenRandom.Range(r, vMin, vMax));
            float bestD = ColorMath.Contrast(best, against);
            for (int i = 0; i < ContrastTries && bestD < minContrast; i++)
            {
                Color32 c = ColorMath.HSV(hue, sat, GenRandom.Range(r, 0.25f, 0.95f));
                float d = ColorMath.Contrast(c, against);
                if (d > bestD) { bestD = d; best = c; }
            }
            return best;
        }

        static Color32 PickContrasting(Random r, Color32 against, float minContrast, Func<Color32> source)
        {
            Color32 best = source();
            float bestD = ColorMath.Contrast(best, against);
            for (int i = 0; i < ContrastTries && bestD < minContrast; i++)
            {
                Color32 c = source();
                float d = ColorMath.Contrast(c, against);
                if (d > bestD) { bestD = d; best = c; }
            }
            return best;
        }
    }
}
