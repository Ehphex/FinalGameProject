using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using static PixelCharacterGenerator.EditorTools.Art.ArtFrames;

namespace PixelCharacterGenerator.EditorTools.Art
{
    /// <summary>
    /// The hair of the source art is part of the body: a full head of hair whose outline IS the outline of the head. The
    /// body sheets are drawn bald instead (<see cref="Bald"/>) and the original hair becomes a layer of its own
    /// (<see cref="Original"/>, Art/CharacterHair.png), so every hairstyle - the original one too - is drawn over the same
    /// bald head. Short haircuts paint their hair on the skull (<see cref="OnSkull"/>) and really look short.
    ///
    /// The bald head: the crown and the upper corners of the hair are one pixel thinner than the hair (the outline moves
    /// one pixel in), the rest of the hair becomes skin, and the side views get an ear. The face is never touched, so
    /// the eyes, the proportions and every part anchored on the face stay where they are.
    /// </summary>
    public static class ArtHair
    {
        const int O = R.Outline, SKIN = R.Skin, HAIR = R.Hair, NONE = R.None;

        /// <summary>Rows under the top of the head where the sides of the hair are trimmed too (the rounded crown).</summary>
        const int CrownRows = 3;

        /// <summary>Rows under the top of the head that belong to the head (see ArtFrames.HeadRows).</summary>
        const int HeadRows = 10;

        static readonly ConditionalWeakTable<Frame, Frame> BaldCache = new ConditionalWeakTable<Frame, Frame>();

        static int RegionOf(Frame f, (int x, int y) k) =>
            f.Px.TryGetValue(k, out Px p) && !p.IsShadow && p.Region != R.Fixed ? p.Region : NONE;

        static (int x, int y)[] N4((int x, int y) k) =>
            new[] { (k.x + 1, k.y), (k.x - 1, k.y), (k.x, k.y + 1), (k.x, k.y - 1) };

        /// <summary>The frame without its hair (the body sheets are written from it). Flash / ghost frames are returned as they are.</summary>
        public static Frame Bald(Frame f) => BaldCache.GetValue(f, MakeBald);

        static Frame MakeBald(Frame f)
        {
            if (f.Kind != FrameKind.Normal || !f.Px.Values.Any(p => p.Region == HAIR)) return f;
            int top = TopOf(f);

            // the outline facing the outside, and the hair right under it: the crown loses one row, the upper corners one column
            var outer = new HashSet<(int x, int y)>(f.Px.Where(kv => kv.Value.Region == O && N4(kv.Key).Any(q => RegionOf(f, q) == NONE))
                .Select(kv => kv.Key));
            var rim = new HashSet<(int x, int y)>();
            foreach (var kv in f.Px)
            {
                if (kv.Value.Region != HAIR) continue;
                var (x, y) = kv.Key;
                if (outer.Contains((x, y - 1)) ||
                    (y <= top + CrownRows && (outer.Contains((x - 1, y)) || outer.Contains((x + 1, y)))))
                    rim.Add(kv.Key);
            }
            // the old outline goes where it only borders hair (never the outline of the face, the neck or the clothes)
            var removed = new HashSet<(int x, int y)>(outer.Where(k =>
                N4(k).All(q => { int r = RegionOf(f, q); return r == NONE || r == O || r == HAIR; }) && N4(k).Any(rim.Contains)));

            bool flushed = f.Px.Any(kv => kv.Key.y <= top + HeadRows && kv.Value.Region == SKIN &&
                                          (kv.Value.Tone == R.Flush || kv.Value.Tone == R.FlushDark));
            int skinBase = flushed ? R.Flush : R.Base;
            var hair = new HashSet<(int x, int y)>(f.Px.Where(kv => kv.Value.Region == HAIR).Select(kv => kv.Key));

            Frame g = f.Copy();
            g.Px = new Dictionary<(int, int), Px>();
            foreach (var kv in f.Px)
            {
                if (removed.Contains(kv.Key)) continue;
                Px p = kv.Value;
                if (rim.Contains(kv.Key)) p = new Px(Black, O);
                else if (p.Region == HAIR) p = new Px(Shade(DefaultColours[SKIN], SKIN, skinBase), SKIN, skinBase);
                else if (p.Region == SKIN && kv.Key.y <= top + HeadRows && (p.Tone == R.Dark || p.Tone == R.FlushDark) &&
                         Near(kv.Key, hair, 2))
                    p = new Px(Shade(DefaultColours[SKIN], SKIN, skinBase), SKIN, skinBase); // the shadow of the fringe on the forehead
                g.Px[kv.Key] = p;
            }
            // an outline pixel that no longer touches anything filled is a leftover of the hair
            foreach (var k in g.Px.Where(kv => kv.Value.Region == O).Select(kv => kv.Key).ToList())
                if (!N4(k).Any(q => { int r = RegionOf(g, q); return r != NONE && r != O; }))
                    g.Px.Remove(k);
            AddEar(f, g, skinBase);
            return g;
        }

        static bool Near((int x, int y) k, HashSet<(int x, int y)> set, int distance)
        {
            for (int dy = -distance; dy <= distance; dy++)
            for (int dx = -distance; dx <= distance; dx++)
                if (Math.Abs(dx) + Math.Abs(dy) <= distance && set.Contains((k.x + dx, k.y + dy))) return true;
            return false;
        }

        /// <summary>A little ear in the side views, where the hair used to cover it.</summary>
        static void AddEar(Frame original, Frame bald, int skinBase)
        {
            if (original.Dir != "left" && original.Dir != "right") return;
            var geo = new Geo(original);
            if (geo.Cx == null) return;
            int x = geo.Cx.Value - 2 * geo.Front, y = geo.Top + 7;
            int skinDark = skinBase == R.Flush ? R.FlushDark : R.Dark;
            foreach (var (k, tone) in new[] { ((x, y), skinBase), ((x, y + 1), skinDark), ((x - geo.Front, y), skinDark) })
                if (RegionOf(bald, k) == SKIN) bald.Px[k] = new Px(Shade(DefaultColours[SKIN], SKIN, tone), SKIN, tone);
            var e = (x - 2 * geo.Front, y);
            if (RegionOf(bald, e) == SKIN) bald.Px[e] = new Px(Black, O);
        }

        /// <summary>
        /// The original hairstyle as a mask over the bald body: every pixel where the bald frame differs from the source.
        /// Bald body + this mask = the source art, pixel for pixel.
        /// </summary>
        public static Mask Original(Frame f)
        {
            var res = new Mask();
            Frame bald = Bald(f);
            if (ReferenceEquals(bald, f)) return res;
            foreach (var kv in f.Px)
            {
                if (kv.Value.Region == R.Fixed) continue;
                if (bald.Px.TryGetValue(kv.Key, out Px b) && b.Region == kv.Value.Region && b.Tone == kv.Value.Tone) continue;
                res[kv.Key] = new MaskPx(kv.Value.Region, kv.Value.Tone, kv.Value.Flags);
            }
            return res;
        }

        /// <summary>
        /// Short hair painted on the bald skull: the pixels that were hair and are skin on the bald head become hair again
        /// above the cut line (<paramref name="cutFront"/> rows under the top of the head, <paramref name="cutBack"/> at the
        /// back of the head). <paramref name="tone"/> picks the tone of a pixel from its original tone (null = keep it).
        /// The head keeps the size of the bald head: no hair volume.
        /// </summary>
        public static Mask OnSkull(Frame f, int cutFront, int cutBack, Func<(int x, int y), int, int> tone = null)
        {
            var res = new Mask();
            Frame bald = Bald(f);
            if (ReferenceEquals(bald, f)) return res;
            var geo = new Geo(f);
            if (geo.Cx == null) return res;
            foreach (var kv in f.Px)
            {
                if (kv.Value.Region != HAIR || RegionOf(bald, kv.Key) != SKIN) continue;
                var (x, y) = kv.Key;
                int cut;
                if (f.Dir == "up") cut = cutBack;
                else if (f.Dir == "left" || f.Dir == "right") cut = (x - geo.Cx.Value) * geo.Front < -1 ? cutBack : cutFront;
                else cut = cutFront;
                if (y >= geo.Top + cut) continue;
                res[kv.Key] = new MaskPx(HAIR, tone != null ? tone(kv.Key, kv.Value.Tone) : kv.Value.Tone);
            }
            return res;
        }

        /// <summary>The top row of the bald head (one under the top of the source head when the crown was trimmed).</summary>
        public static int SkullTop(Frame f) => TopOf(Bald(f));

        /// <summary>The region of a pixel on the bald head.</summary>
        public static int BaldRegionAt(Frame f, (int x, int y) k) => Bald(f).RegionAt(k);

        /// <summary><paramref name="b"/> drawn over <paramref name="a"/> (a new mask).</summary>
        public static Mask Over(Mask a, Mask b)
        {
            var res = new Mask();
            foreach (var kv in a) res[kv.Key] = kv.Value;
            foreach (var kv in b) res[kv.Key] = kv.Value;
            return res;
        }
    }
}
