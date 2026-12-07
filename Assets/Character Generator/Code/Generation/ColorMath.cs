using System;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Colour helpers of the generator. Perceived distances are measured in OKLab (a perceptually uniform space), so
    /// "how different do two colours look" means the same thing everywhere: the uniqueness check, the contrast between
    /// neighbouring regions and the editor.
    /// </summary>
    public static class ColorMath
    {
        /// <summary>Scales OKLab distances so black - white = 1.6 (the range the thresholds were tuned with).</summary>
        const float DistanceScale = 1.6f;
        /// <summary>Weights of <see cref="Contrast"/>: colour distance + lightness difference.</summary>
        const float ContrastDistanceWeight = 0.6f, ContrastLightnessWeight = 0.8f;

        /// <summary>sRGB colour -> OKLab (L 0..1, a / b roughly -0.4..0.4).</summary>
        public static Vector3 ToOklab(Color c)
        {
            float r = ToLinear(c.r), g = ToLinear(c.g), b = ToLinear(c.b);
            float l = Cbrt(0.4122214708f * r + 0.5363325363f * g + 0.0514459929f * b);
            float m = Cbrt(0.2119034982f * r + 0.6806995451f * g + 0.1073969566f * b);
            float s = Cbrt(0.0883024619f * r + 0.2817188376f * g + 0.6299787005f * b);
            return new Vector3(
                0.2104542553f * l + 0.7936177850f * m - 0.0040720468f * s,
                1.9779984951f * l - 2.4285922050f * m + 0.4505937099f * s,
                0.0259040371f * l + 0.7827717662f * m - 0.8086757660f * s);
        }

        /// <summary>sRGB transfer function (pure maths, no engine call).</summary>
        static float ToLinear(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);

        static float Cbrt(float x) => x < 0f ? -Mathf.Pow(-x, 1f / 3f) : Mathf.Pow(x, 1f / 3f);

        /// <summary>Perceived lightness 0..1 (OKLab L).</summary>
        public static float Lightness(Color c) => ToOklab(c).x;

        /// <summary>Perceived colour difference (scaled OKLab distance), 0 = identical.</summary>
        public static float Distance(Color a, Color b) => Vector3.Distance(ToOklab(a), ToOklab(b)) * DistanceScale;

        /// <summary>How well two colours read next to each other: colour distance + lightness difference.</summary>
        public static float Contrast(Color a, Color b)
        {
            Vector3 la = ToOklab(a), lb = ToOklab(b);
            return Vector3.Distance(la, lb) * DistanceScale * ContrastDistanceWeight + Mathf.Abs(la.x - lb.x) * ContrastLightnessWeight;
        }

        public static Color32 HSV(float h, float s, float v) =>
            Color.HSVToRGB(Mathf.Repeat(h, 1f), Mathf.Clamp01(s), Mathf.Clamp01(v));

        public static float Hue(Color c)
        {
            Color.RGBToHSV(c, out float h, out _, out _);
            return h;
        }

        /// <summary>
        /// "#RRGGBB" / "RRGGBB" / "#RRGGBBAA" -> colour. Pure C# (unlike ColorUtility), so it is safe in field initializers
        /// of serialized classes. Invalid input gives magenta.
        /// </summary>
        public static Color32 Hex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return new Color32(255, 0, 255, 255);
            int start = hex[0] == '#' ? 1 : 0;
            int len = hex.Length - start;
            if (len != 6 && len != 8) return new Color32(255, 0, 255, 255);
            try
            {
                byte P(int i) => Convert.ToByte(hex.Substring(start + i * 2, 2), 16);
                return new Color32(P(0), P(1), P(2), len == 8 ? P(3) : (byte)255);
            }
            catch (FormatException)
            {
                return new Color32(255, 0, 255, 255);
            }
        }
    }
}
