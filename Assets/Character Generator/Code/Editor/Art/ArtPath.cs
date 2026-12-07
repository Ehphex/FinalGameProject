using System;
using System.Collections.Generic;
using System.Linq;

namespace PixelCharacterGenerator.EditorTools.Art
{
    /// <summary>
    /// The dirt path of the demo ground (independent of Unity): the 47 "blob" tiles of an autotile - one per combination of
    /// path / no path in the 8 neighbours - and the layout of the paths.
    /// Every path tile is opaque and holds its own grass margin: where a neighbour is not path, the tile draws 3 pixels of
    /// grass along that side (corners rounded), outlined in dark green like the tufts, so the path sits inside its cells
    /// and plain grass tiles can stand right next to it. Pieces of the same path fit because the margins are the same
    /// width everywhere and the corner shapes are quarter circles that meet on the tile borders.
    /// </summary>
    public static class ArtPath
    {
        public const int TileSize = TileCanvas.Size;
        public const int Columns = 7, Rows = 7;

        // neighbour bits
        public const int N = 1, E = 2, S = 4, W = 8, NE = 16, SE = 32, SW = 64, NW = 128;
        const int Margin = 3;      // pixels of grass beside a side without path
        const int FullVariants = 3; // the all-path tile exists in several pebble variants

        /// <summary>Corner bits only count when both neighbours beside them are path.</summary>
        public static int Canonical(int mask)
        {
            if ((mask & (N | E)) != (N | E)) mask &= ~NE;
            if ((mask & (S | E)) != (S | E)) mask &= ~SE;
            if ((mask & (S | W)) != (S | W)) mask &= ~SW;
            if ((mask & (N | W)) != (N | W)) mask &= ~NW;
            return mask;
        }

        // atlas order: the full tile variants first, then the other 46 canonical masks (ascending)
        static readonly int[] Masks = BuildMasks();
        static readonly Dictionary<int, int> IndexOfMask = Masks.Select((m, i) => (m, i)).Where(p => p.m != 255).ToDictionary(p => p.m, p => p.i);

        static int[] BuildMasks()
        {
            var distinct = new SortedSet<int>();
            for (int m = 0; m < 256; m++) distinct.Add(Canonical(m));
            var list = new List<int>();
            for (int v = 0; v < FullVariants; v++) list.Add(255);
            list.AddRange(distinct.Where(m => m != 255));
            return list.ToArray();
        }

        /// <summary>Number of tiles in the atlas (47 shapes + extra variants of the full tile).</summary>
        public static int Count => Masks.Length;

        /// <summary>Atlas index of the tile for these neighbours; <paramref name="variant"/> (any int) picks a pebble variant of the full tile.</summary>
        public static int TileIndex(int mask, int variant)
        {
            mask = Canonical(mask);
            return mask == 255 ? Math.Abs(variant) % FullVariants : IndexOfMask[mask];
        }

        // ================================================================== tiles

        public static ArtImage Atlas()
        {
            var img = new ArtImage(Columns * TileSize, Rows * TileSize);
            for (int i = 0; i < Masks.Length; i++) DrawTile(img, i, Masks[i], i < FullVariants ? i : 0);
            return img;
        }

        // the margin is wider by one pixel at a few places along an edge; 0 near the corners so rounded corners meet
        static readonly int[] Wobble = { 0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0 };

        static bool IsDirt(int x, int y, int mask)
        {
            bool n = (mask & N) != 0, e = (mask & E) != 0, s = (mask & S) != 0, w = (mask & W) != 0;
            if (!w && x < Margin + Wobble[y]) return false;
            if (!e && 15 - x < Margin + Wobble[y]) return false;
            if (!n && y < Margin + Wobble[x]) return false;
            if (!s && 15 - y < Margin + Wobble[x]) return false;

            const double r = 5.0;   // radius of the rounded corners of the dirt
            double fx = x + 0.5, fy = y + 0.5;
            // outer corners: both sides without path - cut the dirt corner with a circle
            if (!w && !n && fx < Margin + r && fy < Margin + r && Dist(fx, fy, Margin + r, Margin + r) > r) return false;
            if (!e && !n && fx > 16 - Margin - r && fy < Margin + r && Dist(fx, fy, 16 - Margin - r, Margin + r) > r) return false;
            if (!w && !s && fx < Margin + r && fy > 16 - Margin - r && Dist(fx, fy, Margin + r, 16 - Margin - r) > r) return false;
            if (!e && !s && fx > 16 - Margin - r && fy > 16 - Margin - r && Dist(fx, fy, 16 - Margin - r, 16 - Margin - r) > r) return false;
            // inner corners: both sides path but the diagonal cell is not - a quarter disc of grass in the tile corner
            if (n && w && (mask & NW) == 0 && Dist(fx, fy, 0, 0) < Margin) return false;
            if (n && e && (mask & NE) == 0 && Dist(fx, fy, 16, 0) < Margin) return false;
            if (s && w && (mask & SW) == 0 && Dist(fx, fy, 0, 16) < Margin) return false;
            if (s && e && (mask & SE) == 0 && Dist(fx, fy, 16, 16) < Margin) return false;
            return true;
        }

        static double Dist(double ax, double ay, double bx, double by) => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));

        static void DrawTile(ArtImage img, int index, int mask, int variant)
        {
            var t = new TileCanvas(img, index, Columns);
            var r = new Random(7001 + index * 613);

            var dirt = new bool[16, 16];
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++) dirt[x, y] = IsDirt(x, y, mask);
            bool Dirt(int x, int y) => dirt[Math.Max(0, Math.Min(15, x)), Math.Max(0, Math.Min(15, y))];
            bool NextToDirt(int x, int y) => Dirt(x + 1, y) || Dirt(x - 1, y) || Dirt(x, y + 1) || Dirt(x, y - 1);

            // grass part first (speckled like the grass tiles), then the dirt on top
            t.Fill(GroundColors.Base);
            ArtGrass.Speckle(t, r, 4, 3);
            var grass = new Rgba[16, 16];
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++) grass[x, y] = t.Get(x, y);

            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                if (dirt[x, y]) t.Put(x, y, GroundColors.DirtBase);

            // dirt speckles, only on dirt pixels
            Speckles(t, r, dirt, GroundColors.DirtLight, 9);
            Speckles(t, r, dirt, GroundColors.DirtDark, 8);
            if (variant > 0) Pebbles(t, r, dirt, variant == 1 ? 2 : 3);

            // outline: the grass pixel next to dirt is dark green; the pixel behind it gets a light lip; the dirt pixel
            // next to the outline is shaded
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                if (dirt[x, y]) { if (NextToGrass(dirt, x, y)) t.Put(x, y, GroundColors.DirtDark); continue; }
                if (NextToDirt(x, y)) t.Put(x, y, GroundColors.Outline);
                else if (NextToOutline(dirt, x, y)) t.Put(x, y, GroundColors.Light);
                else t.Put(x, y, grass[x, y]);
            }
        }

        static bool NextToGrass(bool[,] dirt, int x, int y)
        {
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int xx = x + dx, yy = y + dy;
                if (xx >= 0 && yy >= 0 && xx < 16 && yy < 16 && !dirt[xx, yy]) return true;
            }
            return false;
        }

        /// <summary>A grass pixel two steps from dirt (right behind the outline).</summary>
        static bool NextToOutline(bool[,] dirt, int x, int y)
        {
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int xx = x + dx, yy = y + dy;
                if (xx < 0 || yy < 0 || xx > 15 || yy > 15 || dirt[xx, yy]) continue;
                foreach (var (ex, ey) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int ax = xx + ex, ay = yy + ey;
                    if (ax >= 0 && ay >= 0 && ax < 16 && ay < 16 && dirt[ax, ay]) return true;
                }
            }
            return false;
        }

        static void Speckles(TileCanvas t, Random r, bool[,] dirt, Rgba c, int count)
        {
            for (int i = 0; i < count; i++)
            {
                int x = r.Next(16), y = r.Next(16);
                if (dirt[x, y]) t.Put(x, y, c);
                if (r.Next(3) == 0 && x < 15 && dirt[x + 1, y]) t.Put(x + 1, y, c);
            }
        }

        /// <summary>Small stones: a light pixel with a dark one under it.</summary>
        static void Pebbles(TileCanvas t, Random r, bool[,] dirt, int count)
        {
            for (int i = 0; i < count; i++)
            {
                int x = r.Next(3, 12), y = r.Next(3, 12);
                if (!dirt[x, y] || !dirt[x + 1, y] || !dirt[x, y + 1] || !dirt[x + 1, y + 1]) continue;
                t.Put(x, y, GroundColors.Pebble); t.Put(x + 1, y, GroundColors.DirtLight);
                t.Put(x, y + 1, GroundColors.DirtDeep); t.Put(x + 1, y + 1, GroundColors.DirtDeep);
            }
        }

        // ================================================================== layout

        /// <summary>
        /// The cells of the paths: a winding main path across the field, a narrower path branching up from it and a small
        /// round clearing at the end of the branch. <paramref name="width"/> x <paramref name="height"/> tiles, the middle
        /// of the field at (width / 2, height / 2). Isolated cells are removed.
        /// </summary>
        public static bool[,] Layout(int width, int height, int seed)
        {
            var path = new bool[width, height];
            double phase = ArtGrass.Hash(1, 2, seed) * 6.28;
            int cx = width / 2, cy = height / 2;
            double branchX = cx + 10;

            for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                double dx = x - cx, dy = y - cy;

                // main path: wavy band along x, slowly changing width
                double centre = -4 + 2.6 * Math.Sin(dx * 0.065 + phase);
                double half = 2.2 + 0.3 * Math.Sin(dx * 0.19 + phase * 2);
                bool main = Math.Abs(dy - centre) < half;

                // branch going north from the main path
                double bx = branchX + 2.5 * Math.Sin(dy * 0.13 + phase);
                bool branch = dy > centre && dy < 15 && Math.Abs(x - bx) < 1.7;

                // clearing at the end of the branch
                double clearingX = branchX + 2.5 * Math.Sin(15 * 0.13 + phase), clearingY = 15;
                bool clearing = Math.Sqrt((x - cx - (clearingX - cx)) * (x - cx - (clearingX - cx)) + (dy - clearingY) * (dy - clearingY)) < 4.6;

                path[x, y] = main || branch || clearing;
            }

            // remove cells that touch less than two others (they would draw as small blobs)
            for (int pass = 0; pass < 2; pass++)
            {
                var copy = (bool[,])path.Clone();
                for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    if (!copy[x, y]) continue;
                    int n = 0;
                    if (x > 0 && copy[x - 1, y]) n++;
                    if (x < width - 1 && copy[x + 1, y]) n++;
                    if (y > 0 && copy[x, y - 1]) n++;
                    if (y < height - 1 && copy[x, y + 1]) n++;
                    if (n < 2) path[x, y] = false;
                }
            }
            return path;
        }

        /// <summary>The neighbour mask of a cell (cells outside the field count as no path).</summary>
        public static int MaskAt(bool[,] path, int x, int y)
        {
            int w = path.GetLength(0), h = path.GetLength(1);
            bool P(int xx, int yy) => xx >= 0 && yy >= 0 && xx < w && yy < h && path[xx, yy];
            // the field is indexed like the tilemap, y grows upwards: "north" (the top of a tile picture) is y + 1
            int m = 0;
            if (P(x, y + 1)) m |= N;
            if (P(x + 1, y)) m |= E;
            if (P(x, y - 1)) m |= S;
            if (P(x - 1, y)) m |= W;
            if (P(x + 1, y + 1)) m |= NE;
            if (P(x + 1, y - 1)) m |= SE;
            if (P(x - 1, y - 1)) m |= SW;
            if (P(x - 1, y + 1)) m |= NW;
            return m;
        }
    }
}
