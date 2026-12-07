using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Deterministic random helpers of the generator (System.Random with an explicit seed, never UnityEngine.Random,
    /// so the same seed always gives the same character).
    /// </summary>
    public static class GenRandom
    {
        public static float Range(Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);

        public static bool Chance(Random r, float probability) => r.NextDouble() < probability;

        public static T PickWeighted<T>(Random r, IReadOnlyList<T> items, Func<T, float> weight)
        {
            if (items == null || items.Count == 0) return default;
            float total = 0f;
            for (int i = 0; i < items.Count; i++) total += Mathf.Max(0f, weight(items[i]));
            if (total <= 0f) return items[r.Next(items.Count)];
            double roll = r.NextDouble() * total;
            for (int i = 0; i < items.Count; i++)
            {
                roll -= Mathf.Max(0f, weight(items[i]));
                if (roll < 0) return items[i];
            }
            return items[items.Count - 1];
        }

        /// <summary>A weighted swatch, its colour slightly varied.</summary>
        public static Color32 Pick(Random r, IReadOnlyList<Swatch> swatches, float hue = 0.02f, float sat = 0.06f, float val = 0.05f) =>
            Jitter(r, PickWeighted(r, swatches, s => s.weight).color, hue, sat, val);

        /// <summary>A weighted swatch, exactly.</summary>
        public static Color32 PickExact(Random r, IReadOnlyList<Swatch> swatches) =>
            PickWeighted(r, swatches, s => s.weight).color;

        public static Color32 Jitter(Random r, Color32 c, float hue = 0.02f, float sat = 0.06f, float val = 0.05f)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return ColorMath.HSV(h + Range(r, -hue, hue), s + Range(r, -sat, sat), v + Range(r, -val, val));
        }

        /// <summary>Mixes a seed with a salt (a well-spread hash: neighbouring seeds give unrelated results).</summary>
        public static int MixSeed(int seed, int salt)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u ^ (uint)salt * 0x85EBCA77u;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (int)h;
            }
        }

        /// <summary>A fresh random seed (for the Generate button / runtime spawns).</summary>
        public static int NewSeed() => MixSeed(Environment.TickCount, Guid.NewGuid().GetHashCode());
    }
}
