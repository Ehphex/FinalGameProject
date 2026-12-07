using System;
using System.Collections.Generic;
using System.Linq;
using static PixelCharacterGenerator.EditorTools.Art.ArtFrames;

namespace PixelCharacterGenerator.EditorTools.Art
{
    /// <summary>Where a drawn part is attached: it follows that point through every frame (bobbing, hops, kneeling).</summary>
    public enum ArtAnchor { Head = 0, Feet = 1 }

    /// <summary>Which rows of a region a recolour rule touches (split in the middle of the region, per frame).</summary>
    public enum ArtRows { All = 0, UpperHalf = 1, LowerHalf = 2 }

    /// <summary>
    /// The colours artists paint parts with. Every colour is one region + tone of the mask, so a drawing can be painted in
    /// any editor (Aseprite, Photoshop...) and is recoloured in the game like the rest of the character.
    /// </summary>
    public static class ArtPalette
    {
        public readonly struct Key
        {
            public readonly int Region, Tone;
            public readonly string Name;
            public readonly Rgba Colour;

            public Key(int region, int tone, string name, Rgba colour)
            {
                Region = region;
                Tone = tone;
                Name = name;
                Colour = colour;
            }
        }

        public static readonly Key[] Keys =
        {
            new Key(R.Outline, R.Base, "Outline", new Rgba(0, 0, 0)),
            new Key(R.White, R.Base, "White (fixed)", new Rgba(255, 255, 255)),
            new Key(R.Skin, R.Base, "Skin", new Rgba(235, 200, 167)),
            new Key(R.Skin, R.Dark, "Skin shadow", new Rgba(211, 160, 132)),
            new Key(R.Eyes, R.Base, "Eyes", new Rgba(89, 45, 54)),
            new Key(R.Hair, R.Base, "Hair", new Rgba(143, 82, 82)),
            new Key(R.Hair, R.Dark, "Hair shadow", new Rgba(106, 57, 72)),
            new Key(R.Hair, R.Deep, "Hair deep shadow", new Rgba(86, 38, 60)),
            new Key(R.Hair, R.Light, "Hair light", new Rgba(186, 120, 110)),
            new Key(R.Top, R.Base, "Jacket / top", new Rgba(72, 128, 184)),
            new Key(R.Top, R.Dark, "Jacket shadow", new Rgba(48, 92, 140)),
            new Key(R.Top, R.Light, "Jacket light", new Rgba(120, 170, 215)),
            new Key(R.Shirt, R.Base, "Shirt", new Rgba(252, 236, 209)),
            new Key(R.Shirt, R.Dark, "Shirt shadow", new Rgba(219, 201, 180)),
            new Key(R.Pants, R.Base, "Pants", new Rgba(74, 87, 134)),
            new Key(R.Pants, R.Dark, "Pants shadow", new Rgba(62, 59, 102)),
            new Key(R.Pants, R.Light, "Pants light", new Rgba(118, 132, 180)),
            new Key(R.Shoes, R.Base, "Shoes", new Rgba(128, 80, 48)),
            new Key(R.Shoes, R.Dark, "Shoes shadow", new Rgba(96, 58, 34)),
            new Key(R.Hat, R.Base, "Hat", new Rgba(196, 72, 84)),
            new Key(R.Hat, R.Dark, "Hat shadow", new Rgba(150, 48, 62)),
            new Key(R.Hat, R.Light, "Hat light", new Rgba(232, 124, 132)),
            new Key(R.HatAccent, R.Base, "Hat accent", new Rgba(240, 228, 200)),
            new Key(R.HatAccent, R.Dark, "Hat accent shadow", new Rgba(204, 188, 156)),
            new Key(R.Accent, R.Base, "Details", new Rgba(232, 184, 72)),
            new Key(R.Accent, R.Dark, "Details shadow", new Rgba(184, 136, 40)),
            new Key(R.Accent, R.Light, "Details light", new Rgba(250, 218, 128)),
        };

        /// <summary>The key of a painted colour: exact match, or the nearest one (<paramref name="exact"/> = false).</summary>
        public static Key Match(Rgba c, out bool exact)
        {
            Key best = Keys[0];
            int bestD = int.MaxValue;
            foreach (Key k in Keys)
            {
                int dr = k.Colour.R - c.R, dg = k.Colour.G - c.G, db = k.Colour.B - c.B;
                int d = dr * dr + dg * dg + db * db;
                if (d < bestD)
                {
                    bestD = d;
                    best = k;
                }
            }
            exact = bestD == 0;
            return best;
        }

        /// <summary>A swatch image of the palette (one row of 16x16 squares per region) for the painting app.</summary>
        public static ArtImage PaletteImage()
        {
            var regions = Keys.Select(k => k.Region).Distinct().ToList();
            const int s = 16;
            var img = new ArtImage(4 * s, regions.Count * s);
            for (int ri = 0; ri < regions.Count; ri++)
            {
                var keys = Keys.Where(k => k.Region == regions[ri]).ToList();
                for (int ki = 0; ki < keys.Count; ki++)
                for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                    img[ki * s + x, ri * s + y] = keys[ki].Colour;
            }
            return img;
        }
    }

    /// <summary>One recolour rule of a recipe: pixels of region <see cref="From"/> are drawn as <see cref="To"/>.</summary>
    public readonly struct ArtRemap
    {
        public readonly int From, To;
        public readonly ArtRows Rows;

        public ArtRemap(int from, int to, ArtRows rows)
        {
            From = from;
            To = to;
            Rows = rows;
        }
    }

    /// <summary>
    /// A part made without code: a drawing (one 48x32 picture per direction, painted with <see cref="ArtPalette"/>)
    /// attached to the head or the feet, and / or recolour rules. <see cref="Build"/> turns it into the mask of a frame.
    /// </summary>
    public sealed class ArtRecipe
    {
        /// <summary>Order of the pictures in a drawing (left to right).</summary>
        public static readonly string[] DrawingDirs = { "down", "up", "left", "right" };

        public readonly Dictionary<string, Mask> Drawing = new Dictionary<string, Mask>();
        public ArtAnchor Anchor = ArtAnchor.Head;
        public bool SkipInEmotes;
        public readonly List<ArtRemap> Remaps = new List<ArtRemap>();

        /// <summary>Anchor point of the standing frame of every direction (the frame the drawing is painted over).</summary>
        readonly Dictionary<string, (int x, int y)> _reference = new Dictionary<string, (int, int)>();

        /// <summary>Problems found while reading the drawing (unknown colours, wrong size...).</summary>
        public readonly List<string> Warnings = new List<string>();

        /// <summary>The standing frame of every direction: idle frame 0 (what the guide shows and artists paint over).</summary>
        public static Frame ReferenceFrame(List<List<Frame>> rows, string dir) => rows[Array.IndexOf(Dirs, dir)][0];

        /// <summary>Reads a drawing: 4 pictures of 48x32 side by side (down, up, left, right); semi-transparent = behind.</summary>
        public void ReadDrawing(ArtImage drawing, bool mirrorMissingLeft = true)
        {
            Drawing.Clear();
            if (drawing == null) return;
            if (drawing.Height != CH || drawing.Width % CW != 0 || drawing.Width / CW < 1)
            {
                Warnings.Add($"The drawing must be {DrawingDirs.Length * CW}x{CH} px (4 pictures of {CW}x{CH}), it is {drawing.Width}x{drawing.Height}.");
                return;
            }
            int unknown = 0;
            var unknownColours = new HashSet<Rgba>();
            for (int d = 0; d < Math.Min(DrawingDirs.Length, drawing.Width / CW); d++)
            {
                var cell = new Mask();
                for (int y = 0; y < CH; y++)
                for (int x = 0; x < CW; x++)
                {
                    Rgba c = drawing[d * CW + x, y];
                    if (c.A == 0) continue;
                    ArtPalette.Key key = ArtPalette.Match(c, out bool exact);
                    if (!exact)
                    {
                        unknown++;
                        unknownColours.Add(new Rgba(c.R, c.G, c.B));
                    }
                    cell[(x, y)] = new MaskPx(key.Region, key.Tone, c.A < 250 ? R.Behind : 0);
                }
                if (cell.Count > 0) Drawing[DrawingDirs[d]] = cell;
            }
            if (mirrorMissingLeft && !Drawing.ContainsKey("left") && Drawing.TryGetValue("right", out Mask right))
            {
                var left = new Mask();
                foreach (var kv in right) left[(CW - 1 - kv.Key.x, kv.Key.y)] = kv.Value;
                Drawing["left"] = left;
            }
            if (unknown > 0)
                Warnings.Add($"{unknown} px are not palette colours ({string.Join(", ", unknownColours.Take(4))}" +
                             $"{(unknownColours.Count > 4 ? "..." : "")}) - the nearest palette colour is used.");
        }

        /// <summary>Remembers where the anchor is in the standing frames (call once per build).</summary>
        public void SetReferences(List<List<Frame>> rows)
        {
            _reference.Clear();
            foreach (string d in Dirs)
            {
                (int, int)? a = AnchorOf(ReferenceFrame(rows, d));
                if (a.HasValue) _reference[d] = a.Value;
            }
        }

        (int x, int y)? AnchorOf(Frame f)
        {
            if (Anchor == ArtAnchor.Head)
            {
                var g = new Geo(f);
                return g.Cx.HasValue ? (g.Cx.Value, g.Top) : ((int, int)?)null;
            }
            // feet: the lowest body pixel row (the ground shadow is not part of the body)
            int bottom = int.MinValue;
            foreach (var kv in f.Px)
                if (kv.Value.Region != R.Fixed && kv.Key.y > bottom) bottom = kv.Key.y;
            return bottom == int.MinValue ? ((int, int)?)null : (0, bottom);
        }

        /// <summary>The mask this recipe draws on one frame.</summary>
        public Mask Build(Frame f)
        {
            var res = new Mask();
            if (f.Kind == FrameKind.Ghost) return res;
            bool emote = (f.Anim == "happy" && f.Index >= 1 && f.Index <= 4) || f.Anim == "angry";
            if (SkipInEmotes && (emote || f.Kind != FrameKind.Normal)) return res;

            // recolour rules: only on normal frames (flash frames are a flat silhouette)
            if (f.Kind == FrameKind.Normal)
            {
                foreach (ArtRemap rule in Remaps)
                {
                    var pixels = f.Px.Where(kv => kv.Value.Region == rule.From).ToList();
                    if (pixels.Count == 0) continue;
                    int cut = (pixels.Min(kv => kv.Key.y) + pixels.Max(kv => kv.Key.y) + 1) / 2;
                    foreach (var kv in pixels)
                    {
                        if (rule.Rows == ArtRows.UpperHalf && kv.Key.y > cut) continue;
                        if (rule.Rows == ArtRows.LowerHalf && kv.Key.y <= cut) continue;
                        res[kv.Key] = new MaskPx(rule.To, kv.Value.Tone);
                    }
                }
            }

            // the drawing, moved with the anchor
            if (Drawing.TryGetValue(f.Dir, out Mask cell) && _reference.TryGetValue(f.Dir, out var refPoint))
            {
                (int x, int y)? a = AnchorOf(f);
                if (a.HasValue)
                {
                    int dx = Anchor == ArtAnchor.Head ? a.Value.x - refPoint.x : 0;
                    int dy = a.Value.y - refPoint.y;
                    var drawn = new Mask();
                    foreach (var kv in cell) drawn[(kv.Key.x + dx, kv.Key.y + dy)] = kv.Value;
                    foreach (var kv in ArtParts.Finish(f, drawn)) res[kv.Key] = kv.Value;
                }
            }
            return res;
        }

        // ------------------------------------------------------------------ helper images for artists

        /// <summary>
        /// The guide to paint over: the standing frame of every direction (down, up, left, right) in light grey.
        /// Put it under the drawing in the painting app and paint the part on its own layer.
        /// </summary>
        public static ArtImage GuideImage(List<List<Frame>> rows, ArtImage colourSheet)
        {
            var img = new ArtImage(DrawingDirs.Length * CW, CH);
            for (int d = 0; d < DrawingDirs.Length; d++)
            {
                int row = Array.IndexOf(Dirs, DrawingDirs[d]);
                for (int y = 0; y < CH; y++)
                for (int x = 0; x < CW; x++)
                {
                    Rgba c = colourSheet[x, row * CH + y];
                    if (c.A == 0) continue;
                    int l = (int)(c.R * 0.3 + c.G * 0.59 + c.B * 0.11);
                    l = 150 + l * 90 / 255; // light grey, the outline stays darker
                    img[d * CW + x, y] = new Rgba(l, l, l, 255);
                }
            }
            return img;
        }
    }
}
