using System;
using System.Collections.Generic;

namespace PixelCharacterGenerator.EditorTools.Art
{
    /// <summary>Colours of the ground art (grass and dirt path), shared by <see cref="ArtGrass"/> and <see cref="ArtPath"/>.</summary>
    public static class GroundColors
    {
        // grass: a bright, warm green with a dark green outline (the outline also rims the dirt path)
        public static readonly Rgba Base = new Rgba(98, 172, 66);
        public static readonly Rgba Light = new Rgba(130, 200, 84);
        public static readonly Rgba Hi = new Rgba(176, 228, 112);
        public static readonly Rgba Dark = new Rgba(72, 142, 58);
        public static readonly Rgba Deep = new Rgba(46, 104, 52);
        public static readonly Rgba Outline = new Rgba(34, 80, 46);
        public static readonly Rgba Stem = new Rgba(56, 122, 58);

        // dirt
        public static readonly Rgba DirtBase = new Rgba(214, 140, 72);
        public static readonly Rgba DirtLight = new Rgba(234, 168, 96);
        public static readonly Rgba DirtDark = new Rgba(188, 114, 60);
        public static readonly Rgba DirtDeep = new Rgba(150, 88, 52);
        public static readonly Rgba Pebble = new Rgba(246, 214, 168);

        // flowers
        public static readonly Rgba White = new Rgba(252, 250, 240);
        public static readonly Rgba Yellow = new Rgba(252, 216, 80);
        public static readonly Rgba Pink = new Rgba(246, 144, 178);
        public static readonly Rgba PinkDark = new Rgba(216, 98, 140);
        public static readonly Rgba Orange = new Rgba(240, 152, 62);
    }

    /// <summary>Drawing surface of one 16x16 tile inside an atlas: every pixel is clipped to the tile.</summary>
    public readonly struct TileCanvas
    {
        public const int Size = 16;
        readonly ArtImage _img;
        readonly int _ox, _oy;

        public TileCanvas(ArtImage img, int index, int columns)
        {
            _img = img;
            _ox = index % columns * Size;
            _oy = index / columns * Size;
        }

        public void Put(int x, int y, Rgba c)
        {
            if (x < 0 || y < 0 || x >= Size || y >= Size) return;
            _img[_ox + x, _oy + y] = c;
        }

        public Rgba Get(int x, int y)
        {
            x = Math.Max(0, Math.Min(Size - 1, x));
            y = Math.Max(0, Math.Min(Size - 1, y));
            return _img[_ox + x, _oy + y];
        }

        public void Fill(Rgba c)
        {
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++) _img[_ox + x, _oy + y] = c;
        }
    }

    /// <summary>
    /// The grass of the demo ground, drawn in code (independent of Unity): a 16x16 tile atlas and the layout of a field.
    /// Every tile has the same base colour and keeps its drawing inside the tile, so any tile fits next to any other - the
    /// ground has no seams. Tiles: plain grass (normal, lighter, darker speckles), outlined tufts of blades, flower
    /// clusters and a patch of clover. The pixel size matches the character (32 pixels per unit).
    /// </summary>
    public static class ArtGrass
    {
        public const int TileSize = TileCanvas.Size;
        public const int Columns = 5, Rows = 4, Count = Columns * Rows;

        public const int PlainFirst = 0, PlainCount = 6;
        public const int LightFirst = 6, LightCount = 3;
        public const int DarkFirst = 9, DarkCount = 3;
        public const int TuftFirst = 12, TuftCount = 4;
        public const int FlowerFirst = 16, FlowerCount = 3;
        public const int Clover = 19;

        /// <summary>Share of the plain ground that is the flat tile 0.</summary>
        const double FlatShare = 0.6;

        // ================================================================== tiles

        /// <summary>The whole atlas: <see cref="Columns"/> x <see cref="Rows"/> tiles, index = row * Columns + column (top row first).</summary>
        public static ArtImage Atlas()
        {
            var img = new ArtImage(Columns * TileSize, Rows * TileSize);
            for (int i = 0; i < Count; i++) DrawTile(img, i);
            return img;
        }

        /// <summary>Grass speckles (clusters of 1-3 pixels) - also used for the grass part of the path tiles.</summary>
        public static void Speckle(TileCanvas t, Random r, int light, int dark, int hi = 0, int deep = 0)
        {
            Dabs(t, r, GroundColors.Light, light);
            Dabs(t, r, GroundColors.Dark, dark);
            Dabs(t, r, GroundColors.Hi, hi);
            Dabs(t, r, GroundColors.Deep, deep);
        }

        static void DrawTile(ArtImage img, int index)
        {
            var t = new TileCanvas(img, index, Columns);
            t.Fill(GroundColors.Base);
            var r = new Random(4101 + index * 977);

            if (index == PlainFirst) { }                                         // tile 0: flat green, no details
            else if (index < LightFirst) Speckle(t, r, 6, 5);                    // plain with speckles
            else if (index < DarkFirst) Speckle(t, r, 12, 1, hi: 4);             // lighter patch
            else if (index < TuftFirst) Speckle(t, r, 2, 11, deep: 4);           // darker patch
            else if (index < FlowerFirst)                                        // outlined tufts of blades
            {
                Speckle(t, r, 3, 3);
                Clump(t, Tufts[index - TuftFirst]);
            }
            else if (index < Clover)                                             // flower clusters
            {
                Speckle(t, r, 3, 3);
                DrawFlowers(t, index - FlowerFirst);
            }
            else                                                                 // clover
            {
                Speckle(t, r, 3, 3);
                Leaf(t, 4, 5); Leaf(t, 8, 7); Leaf(t, 5, 10); Leaf(t, 11, 11); Leaf(t, 11, 4);
            }
        }

        static readonly int[][] DabShapes =
        {
            new[] { 0, 0 },
            new[] { 0, 0, 1, 0 },
            new[] { 0, 0, 0, 1 },
            new[] { 0, 0, 1, 0, 0, 1 },
        };

        static void Dabs(TileCanvas t, Random r, Rgba c, int count)
        {
            for (int i = 0; i < count; i++)
            {
                int x = r.Next(1, TileSize - 2), y = r.Next(1, TileSize - 2);
                int[] shape = DabShapes[r.Next(DabShapes.Length)];
                for (int k = 0; k < shape.Length; k += 2) t.Put(x + shape[k], y + shape[k + 1], c);
            }
        }

        // blades per tuft tile: x, base row, height, lean
        static readonly int[][][] Tufts =
        {
            new[] { new[] { 4, 12, 5, -1 }, new[] { 7, 12, 8, 0 }, new[] { 10, 12, 5, 1 } },
            new[] { new[] { 2, 12, 4, -1 }, new[] { 5, 12, 6, -1 }, new[] { 8, 12, 9, 0 }, new[] { 11, 12, 6, 1 } },
            new[] { new[] { 1, 8, 4, -1 }, new[] { 4, 8, 6, 0 }, new[] { 8, 13, 5, 0 }, new[] { 11, 13, 7, 1 } },
            new[] { new[] { 2, 10, 5, 0 }, new[] { 5, 10, 7, 1 }, new[] { 10, 13, 5, 0 }, new[] { 13, 13, 3, 0 } },
        };

        /// <summary>
        /// A clump of blades, each two pixels wide with a pointed bright tip (light on the left, dark on the right), drawn
        /// with a dark green outline all around - the outlined tufts that make the grass readable.
        /// </summary>
        static void Clump(TileCanvas t, int[][] blades)
        {
            var body = new Dictionary<(int x, int y), Rgba>();
            foreach (int[] b in blades)
            {
                int x = b[0], baseY = b[1], h = b[2], lean = b[3];
                for (int i = 0; i < h; i++)
                {
                    int xx = i >= h / 2 ? x + lean : x;
                    int y = baseY - i;
                    if (i == h - 1) { body[(xx, y)] = GroundColors.Hi; continue; }
                    body[(xx, y)] = i == h - 2 ? GroundColors.Hi : GroundColors.Light;
                    body[(xx + 1, y)] = i < 2 ? GroundColors.Deep : GroundColors.Dark;
                }
            }
            var outline = new HashSet<(int, int)>();
            foreach (var p in body.Keys)
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                if (!body.ContainsKey((p.x + dx, p.y + dy))) outline.Add((p.x + dx, p.y + dy));
            foreach (var (x, y) in outline) t.Put(x, y, GroundColors.Outline);
            foreach (var kv in body) t.Put(kv.Key.x, kv.Key.y, kv.Value);
        }

        /// <summary>Little flowers (a plus of petals around a centre) on short stems with a leaf, plus a small tuft.</summary>
        static void DrawFlowers(TileCanvas t, int kind)
        {
            switch (kind)
            {
                case 0:
                    Flower(t, 5, 5, GroundColors.White, GroundColors.Yellow);
                    Flower(t, 10, 8, GroundColors.White, GroundColors.Yellow);
                    Clump(t, new[] { new[] { 2, 14, 3, 0 }, new[] { 12, 14, 4, 1 } });
                    break;
                case 1:
                    Flower(t, 9, 5, GroundColors.Yellow, GroundColors.Orange);
                    Flower(t, 4, 8, GroundColors.White, GroundColors.Yellow);
                    Clump(t, new[] { new[] { 11, 14, 3, 0 }, new[] { 13, 14, 4, 1 } });
                    break;
                default:
                    Flower(t, 5, 5, GroundColors.Pink, GroundColors.PinkDark);
                    Flower(t, 10, 9, GroundColors.White, GroundColors.Yellow);
                    Clump(t, new[] { new[] { 2, 14, 4, -1 }, new[] { 4, 14, 3, 0 } });
                    break;
            }
        }

        static void Flower(TileCanvas t, int cx, int cy, Rgba petal, Rgba centre)
        {
            for (int y = cy + 2; y <= cy + 5; y++) t.Put(cx, y, GroundColors.Stem);
            t.Put(cx - 1, cy + 4, GroundColors.Dark); t.Put(cx - 2, cy + 3, GroundColors.Light);
            t.Put(cx + 1, cy + 3, GroundColors.Dark); t.Put(cx + 2, cy + 2, GroundColors.Light);
            t.Put(cx, cy + 6, GroundColors.Deep);
            foreach (var (dx, dy) in new[] { (0, -1), (-1, 0), (1, 0), (0, 1) }) t.Put(cx + dx, cy + dy, petal);
            t.Put(cx, cy, centre);
        }

        /// <summary>Clover leaf: a light top-left highlight, the rest in two greens, a dark foot.</summary>
        static void Leaf(TileCanvas t, int x, int y)
        {
            t.Put(x, y, GroundColors.Hi); t.Put(x + 1, y, GroundColors.Light);
            t.Put(x, y + 1, GroundColors.Light); t.Put(x + 1, y + 1, GroundColors.Dark);
            t.Put(x + 1, y + 2, GroundColors.Deep);
        }

        // ================================================================== layout

        /// <summary>
        /// A field of tile indices (<paramref name="width"/> x <paramref name="height"/>, index into the atlas). Large soft
        /// patches decide where the grass is lighter or darker; a second noise decides where it is lush (more tufts and
        /// flowers). Fully determined by <paramref name="seed"/>.
        /// </summary>
        public static int[,] Layout(int width, int height, int seed)
        {
            var r = new Random(seed);
            var tiles = new int[width, height];
            for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                double patch = Noise(x * 0.07, y * 0.07, seed);
                double lush = Noise(x * 0.15 + 50, y * 0.15 + 50, seed + 1);

                // most of the ground is flat green (tile 0); the speckled tiles and the patches break it up
                int tile = r.NextDouble() < FlatShare ? PlainFirst : PlainFirst + 1 + r.Next(PlainCount - 1);
                if (patch < 0.42 && r.NextDouble() < 0.55) tile = DarkFirst + r.Next(DarkCount);
                else if (patch > 0.58 && r.NextDouble() < 0.55) tile = LightFirst + r.Next(LightCount);

                double roll = r.NextDouble();
                double tuft = 0.06 + 0.24 * lush * lush;
                double flower = lush > 0.55 ? 0.07 : 0.012;
                if (roll < tuft) tile = TuftFirst + r.Next(TuftCount);
                else if (roll < tuft + flower) tile = FlowerFirst + r.Next(FlowerCount);
                else if (roll < tuft + flower + 0.012) tile = Clover;

                tiles[x, y] = tile;
            }
            return tiles;
        }

        /// <summary>Smooth value noise in 0..1 (bilinear over a hashed lattice).</summary>
        public static double Noise(double x, double y, int seed)
        {
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            double fx = Smooth(x - x0), fy = Smooth(y - y0);
            double a = Hash(x0, y0, seed), b = Hash(x0 + 1, y0, seed);
            double c = Hash(x0, y0 + 1, seed), d = Hash(x0 + 1, y0 + 1, seed);
            return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy;
        }

        static double Smooth(double t) => t * t * (3 - 2 * t);

        public static double Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (double)0x1000000;
            }
        }
    }
}
