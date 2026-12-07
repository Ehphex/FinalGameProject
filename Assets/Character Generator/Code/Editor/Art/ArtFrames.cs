using System;
using System.Collections.Generic;
using System.Linq;

namespace PixelCharacterGenerator.EditorTools.Art
{
    /// <summary>Region / tone / flag codes of the mask sheets (same numbers as CharacterRegion / CharacterTone).</summary>
    public static class R
    {
        // the codes are those of the runtime (CharacterRegion / CharacterTone / CharacterMaskFormat): one source of truth
        public const int None = (int)CharacterRegion.None, Outline = (int)CharacterRegion.Outline, Skin = (int)CharacterRegion.Skin,
            Eyes = (int)CharacterRegion.Eyes, Hair = (int)CharacterRegion.Hair, Top = (int)CharacterRegion.Top,
            Shirt = (int)CharacterRegion.Shirt, Pants = (int)CharacterRegion.Pants, Shoes = (int)CharacterRegion.Shoes,
            Hat = (int)CharacterRegion.Hat, HatAccent = (int)CharacterRegion.HatAccent, Accent = (int)CharacterRegion.Accent,
            White = (int)CharacterRegion.White, FlashRed = (int)CharacterRegion.FlashRed,
            FlashWhite = (int)CharacterRegion.FlashWhite, Fixed = (int)CharacterRegion.Fixed;

        public const int Dark = (int)CharacterTone.Dark, Base = (int)CharacterTone.Base, Light = (int)CharacterTone.Light,
            Deep = (int)CharacterTone.Deep, Flush = (int)CharacterTone.Flush, FlushDark = (int)CharacterTone.FlushDark;

        /// <summary>Flag: drawn only where nothing is drawn yet (behind the body).</summary>
        public const int Behind = CharacterMaskFormat.BehindFlag;
    }

    /// <summary>One labelled pixel of a frame: its original colour, region, tone and flags.</summary>
    public struct Px
    {
        public Rgba C;
        public int Region, Tone, Flags;

        public Px(Rgba c, int region, int tone = R.Base, int flags = 0)
        {
            C = c;
            Region = region;
            Tone = tone;
            Flags = flags;
        }

        public bool IsShadow => Region == R.Fixed && C.A < 255;
    }

    /// <summary>A mask pixel produced by a part: region, tone, flags.</summary>
    public readonly struct MaskPx
    {
        public readonly int Region, Tone, Flags;

        public MaskPx(int region, int tone = R.Base, int flags = 0)
        {
            Region = region;
            Tone = tone;
            Flags = flags;
        }
    }

    /// <summary>What a part draws on one frame: cell position -> mask pixel (keeps the insertion order).</summary>
    public sealed class Mask : Dictionary<(int x, int y), MaskPx>
    {
    }

    public enum FrameKind { Normal, FlashRed, FlashWhite, Ghost }

    /// <summary>
    /// A labelled frame (48x32 cell coordinates, top-left origin): which pixel is hair, jacket, shirt... The dictionary
    /// keeps the insertion order (nothing is ever removed), which some part shapes rely on.
    /// </summary>
    public sealed class Frame
    {
        public Dictionary<(int x, int y), Px> Px = new Dictionary<(int, int), Px>();
        public FrameKind Kind = FrameKind.Normal;
        public string Dir = "down";
        public string Anim = "idle";
        public int Index;

        public Frame Copy() => new Frame
        {
            Px = new Dictionary<(int, int), Px>(Px), Kind = Kind, Dir = Dir, Anim = Anim, Index = Index,
        };

        public int RegionAt((int x, int y) k) => Px.TryGetValue(k, out Px p) ? p.Region : R.None;
    }

    /// <summary>
    /// Turns the hand-drawn "NEW CHARACTER.png" into labelled frames in the CharacterSheet layout and writes the sheets
    /// used by the game: Character.png (reference colours), CharacterMask.png (R = region, G = tone, B = flags) and
    /// CharacterFixed.png (fixed-colour pixels). Also draws the Happy / Angry emotes.
    /// </summary>
    public static class ArtFrames
    {
        public const int CW = 48, CH = 32, Cols = 6;
        public static readonly string[] Dirs = { "down", "up", "left", "right" };
        public static readonly (string anim, int frames)[] Anims =
            { ("idle", 6), ("walk", 6), ("hurt", 4), ("death", 6), ("happy", 6), ("angry", 6) };

        static readonly Dictionary<string, int> WalkRow = new Dictionary<string, int> { ["down"] = 3, ["up"] = 4, ["left"] = 2, ["right"] = 1 };
        static readonly Dictionary<string, int> HurtRow = new Dictionary<string, int> { ["down"] = 5, ["up"] = 8, ["left"] = 7, ["right"] = 6 };
        const int IdleRow = 0, DeathRow = 9;

        /// <summary>
        /// The standing pose per direction (row, column of the source): the base of Idle, Happy and Angry. The source idle
        /// only faces down; for the sides the first walk frame is a standing pose, but the first walk-up frame is mid-step
        /// (one leg forward, an arm swung out), so "up" uses the last hurt-up frame - the plain back view, arms at the
        /// sides, feet together, same height and ground line as the idle.
        /// </summary>
        static readonly Dictionary<string, (int row, int col)> StandingCell = new Dictionary<string, (int, int)>
        {
            ["down"] = (IdleRow, 0), ["up"] = (HurtRow["up"], 3), ["left"] = (WalkRow["left"], 0), ["right"] = (WalkRow["right"], 0),
        };

        // ------------------------------------------------------------------ the palette of the source art
        public static readonly Rgba Black = new Rgba(0, 0, 0);
        public static readonly Rgba SkinLight = new Rgba(235, 200, 167), SkinDark = new Rgba(211, 160, 132);
        public static readonly Rgba Eye = new Rgba(89, 45, 54);
        public static readonly Rgba WarmLight = new Rgba(143, 82, 82), WarmDark = new Rgba(106, 57, 72), WarmDeep = new Rgba(86, 38, 60);
        public static readonly Rgba ShoeDark = new Rgba(91, 45, 59);
        public static readonly Rgba ShirtLight = new Rgba(252, 236, 209), ShirtDark = new Rgba(219, 201, 180);
        public static readonly Rgba PantsLight = new Rgba(74, 87, 134), PantsDark = new Rgba(62, 59, 102);
        public static readonly Rgba Red = new Rgba(180, 32, 42);
        public static readonly Rgba White = new Rgba(255, 255, 255);
        public static readonly Rgba Blush = new Rgba(232, 128, 128);
        static readonly Rgba GhostEye = new Rgba(34, 28, 26);

        /// <summary>Base colour + original tone colours per region: the shading ratios of the art.</summary>
        static readonly Dictionary<int, Dictionary<int, Rgba>> Original = new Dictionary<int, Dictionary<int, Rgba>>
        {
            [R.Skin] = new Dictionary<int, Rgba> { [R.Base] = SkinLight, [R.Dark] = SkinDark },
            [R.Eyes] = new Dictionary<int, Rgba> { [R.Base] = Eye },
            [R.Hair] = new Dictionary<int, Rgba> { [R.Base] = WarmLight, [R.Dark] = WarmDark, [R.Deep] = WarmDeep },
            [R.Top] = new Dictionary<int, Rgba> { [R.Base] = WarmLight, [R.Dark] = WarmDark, [R.Deep] = WarmDeep },
            [R.Shirt] = new Dictionary<int, Rgba> { [R.Base] = ShirtLight, [R.Dark] = ShirtDark },
            [R.Pants] = new Dictionary<int, Rgba> { [R.Base] = PantsLight, [R.Dark] = PantsDark },
            [R.Shoes] = new Dictionary<int, Rgba> { [R.Base] = WarmDark, [R.Dark] = ShoeDark, [R.Light] = WarmLight },
        };

        /// <summary>The default colour of every region (the original look).</summary>
        public static readonly Dictionary<int, Rgba> DefaultColours = new Dictionary<int, Rgba>
        {
            [R.Skin] = SkinLight, [R.Eyes] = Eye, [R.Hair] = WarmLight, [R.Top] = WarmLight, [R.Shirt] = ShirtLight,
            [R.Pants] = PantsLight, [R.Shoes] = WarmDark, [R.Hat] = new Rgba(196, 72, 84),
            [R.HatAccent] = new Rgba(240, 228, 200), [R.Accent] = new Rgba(232, 184, 72),
        };

        static double[] Ratio(int region, int tone)
        {
            if (!Original.TryGetValue(region, out var o) || !o.TryGetValue(tone, out Rgba t)) return null;
            Rgba b = o[R.Base];
            return new[] { t.R / (double)Math.Max(1, (int)b.R), t.G / (double)Math.Max(1, (int)b.G), t.B / (double)Math.Max(1, (int)b.B) };
        }

        static readonly double[] GenericDark = { WarmDark.R / (double)WarmLight.R, WarmDark.G / (double)WarmLight.G, WarmDark.B / (double)WarmLight.B };

        static byte Clamp(double v) => (byte)Math.Max(0, Math.Min(255, Math.Round(v, MidpointRounding.ToEven)));

        /// <summary>The colour of a tone of a region painted with <paramref name="c"/> (same maths as CharacterShading).</summary>
        public static Rgba Shade(Rgba c, int region, int tone)
        {
            double[] v = { c.R, c.G, c.B };
            double[] o;
            if (tone == R.Base)
            {
                o = v;
            }
            else if (tone == R.Flush || tone == R.FlushDark)
            {
                Rgba s = Shade(c, region, tone == R.Flush ? R.Base : R.Dark);
                double[] sv = { s.R, s.G, s.B };
                double[] target = { CharacterShading.FlushTarget.x, CharacterShading.FlushTarget.y, CharacterShading.FlushTarget.z };
                o = new double[3];
                for (int i = 0; i < 3; i++) o[i] = sv[i] + (target[i] - sv[i]) * CharacterShading.FlushAmount;
            }
            else
            {
                double[] r = Ratio(region, tone);
                if (r == null)
                {
                    const double lighten = CharacterShading.LightenAmount;
                    if (tone == R.Light)
                        return new Rgba(Clamp(v[0] + (255 - v[0]) * lighten), Clamp(v[1] + (255 - v[1]) * lighten),
                            Clamp(v[2] + (255 - v[2]) * lighten));
                    r = Ratio(region, R.Dark) ?? GenericDark;
                    if (tone == R.Deep) r = r.Select(x => x * CharacterShading.DeepFactor).ToArray();
                }
                o = new[] { v[0] * r[0], v[1] * r[1], v[2] * r[2] };
            }
            return new Rgba(Clamp(o[0]), Clamp(o[1]), Clamp(o[2]));
        }

        // ================================================================== classification

        /// <summary>Turns a source cell into a labelled frame (which pixel is hair, jacket, shirt...).</summary>
        public static Frame Classify(ArtImage cell, string dir)
        {
            var raw = new Dictionary<(int, int), Rgba>();
            for (int y = 0; y < CH; y++)
            for (int x = 0; x < CW; x++)
            {
                Rgba c = cell[x, y];
                if (c.A != 0) raw[(x, y)] = c;
            }
            var cols = new HashSet<Rgba>(raw.Values);
            if (!cols.Contains(SkinLight) && !cols.Contains(SkinDark))
            {
                FrameKind kind = cols.Contains(GhostEye) ? FrameKind.Ghost : cols.Contains(Red) ? FrameKind.FlashRed : FrameKind.FlashWhite;
                var f0 = new Frame { Kind = kind, Dir = dir };
                foreach (var kv in raw) f0.Px[kv.Key] = new Px(kv.Value, kv.Value == Black ? R.Outline : R.Fixed);
                return f0;
            }

            var f = new Frame { Kind = FrameKind.Normal, Dir = dir };
            int top = raw.Where(kv => kv.Value.A == 255).Min(kv => kv.Key.Item2);
            int headBottom = top + 10;
            var pantsY = raw.Where(kv => kv.Value == PantsLight || kv.Value == PantsDark).Select(kv => kv.Key.Item2).ToList();
            int pantsTop = pantsY.Count > 0 ? pantsY.Min() : CH;
            var warm = new Dictionary<Rgba, int> { [WarmLight] = R.Base, [WarmDark] = R.Dark, [WarmDeep] = R.Deep };

            // below the head the jacket and the shoes share the hair colours: split them into connected pieces
            var bodyWarm = new HashSet<(int, int)>(raw.Where(kv => warm.ContainsKey(kv.Value) && kv.Key.Item2 > headBottom).Select(kv => kv.Key));
            var regionOf = new Dictionary<(int, int), int>();
            var seen = new HashSet<(int, int)>();
            foreach (var start in bodyWarm)
            {
                if (seen.Contains(start)) continue;
                var comp = new List<(int x, int y)>();
                var stack = new Stack<(int x, int y)>();
                stack.Push(start);
                seen.Add(start);
                while (stack.Count > 0)
                {
                    var p = stack.Pop();
                    comp.Add(p);
                    foreach (var q in new[] { (p.x + 1, p.y), (p.x - 1, p.y), (p.x, p.y + 1), (p.x, p.y - 1) })
                        if (bodyWarm.Contains(q) && seen.Add(q))
                            stack.Push(q);
                }
                double meanY = comp.Average(p => p.y);
                // seen from the back the hair hangs a row past the head box: a small piece sitting right under the hair
                // is the hair tip, not the jacket (else a Top part paints it and it floats above the neck)
                bool hairTip = comp.Count <= 6 && comp.Any(p => p.y - 1 == headBottom && warm.ContainsKey(raw.TryGetValue((p.x, p.y - 1), out Rgba up) ? up : Black));
                foreach (var p in comp) regionOf[p] = hairTip ? R.Hair : meanY > pantsTop ? R.Shoes : R.Top;
            }

            foreach (var kv in raw)
            {
                var k = kv.Key;
                Rgba c = kv.Value;
                if (c.A < 255) f.Px[k] = new Px(c, R.Fixed); // ground shadow
                else if (c == Black) f.Px[k] = new Px(c, R.Outline);
                else if (c == SkinLight) f.Px[k] = new Px(c, R.Skin);
                else if (c == SkinDark) f.Px[k] = new Px(c, R.Skin, R.Dark);
                else if (c == Eye) f.Px[k] = k.Item2 <= headBottom ? new Px(c, R.Eyes) : new Px(c, R.Shoes, R.Dark);
                else if (c == ShirtLight) f.Px[k] = new Px(c, R.Shirt);
                else if (c == ShirtDark) f.Px[k] = new Px(c, R.Shirt, R.Dark);
                else if (c == PantsLight) f.Px[k] = new Px(c, R.Pants);
                else if (c == PantsDark) f.Px[k] = new Px(c, R.Pants, R.Dark);
                else if (c == ShoeDark) f.Px[k] = new Px(c, R.Shoes, R.Dark);
                else if (warm.TryGetValue(c, out int tone))
                {
                    if (k.Item2 <= headBottom) f.Px[k] = new Px(c, R.Hair, tone);
                    else
                    {
                        int r = regionOf.TryGetValue(k, out int rr) ? rr : R.Top;
                        if (r == R.Hair) { f.Px[k] = new Px(c, R.Hair, tone); continue; }
                        if (r == R.Shoes) tone = tone == R.Base ? R.Light : tone == R.Dark ? R.Base : R.Dark;
                        f.Px[k] = new Px(c, r, tone);
                    }
                }
                else f.Px[k] = new Px(c, R.Fixed);
            }
            return f;
        }

        static Frame SourceFrame(ArtImage src, int row, int col, string dir, string anim, int i)
        {
            Frame f = Classify(src.Crop(col * CW, row * CH, CW, CH), dir);
            f.Anim = anim;
            f.Index = i;
            return f;
        }

        // ================================================================== geometry

        public static int TopOf(Frame f)
        {
            int best = int.MaxValue;
            foreach (var kv in f.Px)
                if (kv.Value.Region != R.Fixed && kv.Key.y < best) best = kv.Key.y;
            return best == int.MaxValue ? 0 : best;
        }

        public static (int top, int bottom) HeadRows(Frame f)
        {
            int t = TopOf(f);
            return (t, t + 10);
        }

        public static (int lo, int hi)? Span(Frame f, int y)
        {
            int lo = int.MaxValue, hi = int.MinValue;
            foreach (var kv in f.Px)
            {
                if (kv.Key.y != y || kv.Value.Region == R.Fixed) continue;
                lo = Math.Min(lo, kv.Key.x);
                hi = Math.Max(hi, kv.Key.x);
            }
            return lo == int.MaxValue ? ((int, int)?)null : (lo, hi);
        }

        /// <summary>Eye columns: (x, top y, bottom y), sorted.</summary>
        public static List<(int x, int y, int b)> EyesOf(Frame f)
        {
            var (t, b) = HeadRows(f);
            var cols = new Dictionary<int, List<int>>();
            foreach (var kv in f.Px)
            {
                if (kv.Value.Region != R.Eyes || kv.Key.y < t || kv.Key.y > b) continue;
                if (!cols.TryGetValue(kv.Key.x, out var ys)) cols[kv.Key.x] = ys = new List<int>();
                ys.Add(kv.Key.y);
            }
            return cols.Select(kv => (kv.Key, kv.Value.Min(), kv.Value.Max())).OrderBy(e => e.Item1).ThenBy(e => e.Item2).ThenBy(e => e.Item3).ToList();
        }

        public static Frame Shift(Frame f, int dx, int dy)
        {
            Frame g = f.Copy();
            g.Px = new Dictionary<(int, int), Px>();
            foreach (var kv in f.Px) g.Px[(kv.Key.x + dx, kv.Key.y + dy)] = kv.Value;
            return g;
        }

        /// <summary>Moves the head (not the body) down by dy pixels - the breathing / squash of the source idle.</summary>
        public static Frame BobHead(Frame f, int dy)
        {
            if (dy == 0) return f.Copy();
            Frame g = f.Copy();
            var (t, b) = HeadRows(f);
            g.Px = new Dictionary<(int, int), Px>();
            foreach (var kv in f.Px)
                if (kv.Key.y > b || kv.Value.IsShadow) g.Px[kv.Key] = kv.Value;
            foreach (var kv in f.Px)
                if (kv.Key.y <= b && !kv.Value.IsShadow) g.Px[(kv.Key.x, kv.Key.y + dy)] = kv.Value;
            return g;
        }

        /// <summary>
        /// Breathing of the back view: the upper body (head, shoulders, the jacket, the arms) dips by dy pixels together,
        /// so the clothes move with the head instead of the head sliding over a still jacket. Like the source front idle,
        /// the torso squashes: the last dy jacket rows above the waist are covered, while the waist, the legs and the
        /// shadow stay on the ground (pants, shorts and skirts look the same in every frame).
        /// </summary>
        public static Frame BobUpperBody(Frame f, int dy)
        {
            if (dy == 0) return f.Copy();
            var pants = f.Px.Where(kv => kv.Value.Region == R.Pants).Select(kv => kv.Key.y).ToList();
            if (pants.Count == 0) return BobHead(f, dy);
            int waist = pants.Min();
            // the torso (the columns of the waist, with their outline) squashes: rows above waist - dy move and cover the
            // last jacket rows; the arms beside it move whole (the hands keep their size and land on the waist line)
            var waistCols = f.Px.Where(kv => kv.Key.y == waist && kv.Value.Region != R.Outline && !kv.Value.IsShadow)
                .Select(kv => kv.Key.x).ToList();
            int lo = waistCols.Min() - 1, hi = waistCols.Max() + 1;
            int Cut(int x) => x >= lo && x <= hi ? waist - dy : waist; // rows above this move

            Frame g = f.Copy();
            g.Px = new Dictionary<(int, int), Px>();
            foreach (var kv in f.Px)
                if (kv.Key.y >= Cut(kv.Key.x) || kv.Value.IsShadow) g.Px[kv.Key] = kv.Value;
            var moved = new List<(int x, int y)>();
            foreach (var kv in f.Px)
            {
                if (kv.Key.y >= Cut(kv.Key.x) || kv.Value.IsShadow) continue;
                var k = (kv.Key.x, kv.Key.y + dy);
                g.Px[k] = kv.Value;
                moved.Add(k);
            }
            // close the outline under what moved down past the waist line (the hands at the sides)
            foreach (var (x, y) in moved)
            {
                if (g.Px[(x, y)].Region == R.Outline) continue;
                var below = (x, y + 1);
                if (!g.Px.TryGetValue(below, out Px p) || p.IsShadow) g.Px[below] = new Px(Black, R.Outline);
            }
            return g;
        }

        /// <summary>The breathing / squash of a standing frame: the whole upper body from the back, the head otherwise.</summary>
        static Frame Breathe(Frame f, int dy) => f.Dir == "up" ? BobUpperBody(f, dy) : BobHead(f, dy);

        static void Put(Frame f, (int, int) k, Rgba c, int region, int tone = R.Base, int flags = 0) =>
            f.Px[k] = new Px(c, region, tone, flags);

        static int PyRound(double v) => (int)Math.Round(v, MidpointRounding.ToEven);

        static void Stamp(Frame f, double cx, double cy, string[] rows, Dictionary<char, Rgba> colours)
        {
            int h = rows.Length, w = rows[0].Length;
            int x0 = PyRound(cx - w / 2.0), y0 = PyRound(cy - h / 2.0);
            for (int ty = 0; ty < h; ty++)
            for (int tx = 0; tx < w; tx++)
            {
                char ch = rows[ty][tx];
                if (ch != '.') Put(f, (x0 + tx, y0 + ty), colours[ch], R.Fixed);
            }
        }

        static readonly Dictionary<char, Rgba> HeartCols = new Dictionary<char, Rgba>
            { ['O'] = Black, ['h'] = new Rgba(255, 178, 196), ['1'] = new Rgba(238, 92, 128) };
        static readonly string[] HeartBig = { ".OO.OO.", "Oh1O11O", "O11111O", ".O111O.", "..O1O..", "...O..." };
        static readonly string[] HeartSmall = { ".O.O.", "OhO1O", "O111O", ".O1O.", "..O.." };
        static readonly Dictionary<char, Rgba> AngerCols = new Dictionary<char, Rgba> { ['1'] = new Rgba(226, 52, 66) };
        static readonly string[] AngerBig = { "11.11", "1...1", ".....", "1...1", "11.11" };
        static readonly string[] AngerSmall = { "1.1", "...", "1.1" };
        static readonly Dictionary<char, Rgba> SteamCols = new Dictionary<char, Rgba> { ['1'] = new Rgba(244, 244, 248), ['2'] = new Rgba(204, 208, 218) };
        static readonly string[] PuffBig = { ".11.", "1112", ".22." };
        static readonly string[] PuffSmall = { "11", "22" };

        // ================================================================== emotes

        static Frame HappyFace(Frame f)
        {
            Frame g = f.Copy();
            if (f.Dir == "up") return g;
            var es = EyesOf(f);
            foreach (var (ex, ey, _) in es)
            {
                Put(g, (ex, ey), SkinLight, R.Skin);
                Put(g, (ex, ey + 1), SkinLight, R.Skin);
                foreach (var k in new[] { (ex - 1, ey + 1), (ex, ey), (ex + 1, ey + 1) }) // ^
                {
                    int r = f.RegionAt(k);
                    if (f.Px.ContainsKey(k) && (r == R.Skin || r == R.Eyes)) Put(g, k, Eye, R.Eyes);
                }
            }
            if (es.Count > 0)
            {
                int y = es[0].y + 2;
                int[] cheeks = f.Dir == "down" ? new[] { es[0].x - 1, es[es.Count - 1].x + 1 }
                    : f.Dir == "right" ? new[] { es[es.Count - 1].x + 1 } : new[] { es[0].x - 1 };
                foreach (int x in cheeks)
                    if (f.Px.ContainsKey((x, y)) && f.Px[(x, y)].Region == R.Skin) Put(g, (x, y), Blush, R.Fixed);
            }
            return g;
        }

        static Frame AngryFace(Frame f, bool flushed)
        {
            Frame g = f.Copy();
            var (t, b) = HeadRows(f);
            if (flushed)
                foreach (var kv in f.Px)
                    if (kv.Key.y >= t && kv.Key.y <= b && kv.Value.Region == R.Skin)
                        Put(g, kv.Key, kv.Value.C, R.Skin, kv.Value.Tone == R.Base ? R.Flush : R.FlushDark);
            if (f.Dir == "up") return g;
            var es = EyesOf(f);
            if (es.Count > 0)
            {
                double centre = es.Sum(e => e.x) / (double)es.Count;
                foreach (var (ex, ey, _) in es)
                {
                    int inner = ex < centre ? 1 : -1;
                    if (es.Count == 1) inner = f.Dir == "right" ? -1 : 1;
                    // V brows: 3 px slanting down towards the nose, the eye narrowed to its lower pixel
                    Put(g, (ex, ey), SkinLight, R.Skin, flushed ? R.Flush : R.Base);
                    Put(g, (ex, ey + 1), Eye, R.Eyes);
                    foreach (var k in new[] { (ex - inner, ey - 1), (ex, ey - 1), (ex + inner, ey) })
                        if (f.Px.TryGetValue(k, out Px p) && p.Region != R.Outline) Put(g, k, Eye, R.Eyes);
                }
            }
            return g;
        }

        static List<Frame> HappyFrames(Frame baseFrame)
        {
            var (t, _) = HeadRows(baseFrame);
            var (lo, hi) = Span(baseFrame, t + 3).Value;
            var frames = new List<Frame>();
            var plan = new (int squash, int hop, string heart)[]
                { (1, 0, null), (0, 2, "small"), (0, 4, "big"), (0, 2, "big"), (1, 0, "small"), (0, 0, null) };
            for (int i = 0; i < plan.Length; i++)
            {
                var (squash, hop, heart) = plan[i];
                Frame g = Breathe(baseFrame, squash);
                if (i >= 1 && i <= 4) g = HappyFace(g);
                var shadow = g.Px.Where(kv => kv.Value.IsShadow).ToList();
                var body = g.Px.Where(kv => !kv.Value.IsShadow).ToList();
                g.Px = new Dictionary<(int, int), Px>();
                foreach (var kv in shadow) g.Px[kv.Key] = kv.Value;
                foreach (var kv in body) g.Px[(kv.Key.x, kv.Key.y - hop)] = kv.Value; // the shadow stays on the ground
                if (heart != null)
                {
                    string d = baseFrame.Dir;
                    int hx = d != "left" ? hi + 3 : lo - 3;
                    Stamp(g, hx, t + 3 - hop - (i - 1), heart == "big" ? HeartBig : HeartSmall, HeartCols);
                    if (i == 3) Stamp(g, d != "left" ? lo - 3 : hi + 3, t + 4 - hop, HeartSmall, HeartCols);
                }
                g.Anim = "happy";
                g.Index = i;
                frames.Add(g);
            }
            return frames;
        }

        static List<Frame> AngryFrames(Frame baseFrame)
        {
            var (t, _) = HeadRows(baseFrame);
            var (lo, hi) = Span(baseFrame, t + 3).Value;
            var frames = new List<Frame>();
            var plan = new (int squash, int dx, bool flushed, string mark, string steam)[]
            {
                (1, 0, false, "small", null), (0, 1, true, "big", null), (0, -1, true, "small", "big"),
                (0, 1, true, "big", "small"), (0, -1, true, "small", "big"), (0, 0, false, null, null),
            };
            for (int i = 0; i < plan.Length; i++)
            {
                var (squash, dx, flushed, mark, steam) = plan[i];
                Frame g = AngryFace(Breathe(baseFrame, squash), flushed);
                g = Shift(g, dx, 0);
                string d = baseFrame.Dir;
                if (mark != null)
                    Stamp(g, d != "left" ? hi + 1 + dx : lo - 1 + dx, t + 1, mark == "big" ? AngerBig : AngerSmall, AngerCols);
                if (steam != null)
                    foreach (int sx in new[] { lo - 2 + dx, hi + 2 + dx })
                        Stamp(g, sx, t - 2, steam == "big" ? PuffBig : PuffSmall, SteamCols);
                g.Anim = "angry";
                g.Index = i;
                frames.Add(g);
            }
            return frames;
        }

        /// <summary>
        /// The source idle redraws the fringe higher in the frames where the head dips: without a hat it reads as a
        /// bounce, under a hat brim the hair seems to vanish and come back. Those frames take the head of the rest
        /// frame, moved down like the source head (the body stays the source one) - the same breathing as the side views.
        /// </summary>
        static Frame StableHead(Frame f, Frame rest)
        {
            int dy = TopOf(f) - TopOf(rest);
            if (dy == 0) return f;
            var (t, b) = HeadRows(f);
            var (rt, rb) = HeadRows(rest);
            var px = new List<KeyValuePair<(int x, int y), Px>>();
            foreach (var kv in f.Px)
                if (kv.Key.y < t || kv.Key.y > b || kv.Value.IsShadow) px.Add(kv);
            foreach (var kv in rest.Px)
                if (kv.Key.y >= rt && kv.Key.y <= rb && !kv.Value.IsShadow)
                    px.Add(new KeyValuePair<(int x, int y), Px>((kv.Key.x, kv.Key.y + dy), kv.Value));
            Frame g = f.Copy();
            g.Px = new Dictionary<(int, int), Px>();
            foreach (var kv in px.OrderBy(kv => kv.Key.y).ThenBy(kv => kv.Key.x)) g.Px[kv.Key] = kv.Value; // source order: rows top-down
            return g;
        }

        static List<Frame> IdleFrames(ArtImage src, string d)
        {
            if (d == "down")
            {
                var source = Enumerable.Range(0, 6).Select(i => SourceFrame(src, IdleRow, i, d, "idle", i)).ToList();
                return source.Select(f => StableHead(f, source[0])).ToList();
            }
            // the source idle only faces down: breathe like it (the head dips one pixel) on the standing pose
            var down = Enumerable.Range(0, 6).Select(i => SourceFrame(src, IdleRow, i, "down", "idle", i)).ToList();
            int t0 = TopOf(down[0]);
            Frame baseFrame = Standing(src, d);
            var res = new List<Frame>();
            for (int i = 0; i < down.Count; i++)
            {
                Frame g = Breathe(baseFrame, TopOf(down[i]) - t0);
                g.Anim = "idle";
                g.Index = i;
                res.Add(g);
            }
            return res;
        }

        static Frame Standing(ArtImage src, string d)
        {
            var (row, col) = StandingCell[d];
            if (d != "up") return SourceFrame(src, row, col, d, "idle", 0);
            ArtImage cell = src.Crop(col * CW, row * CH, CW, CH);
            LevelBackLegs(cell);
            Frame f = Classify(cell, d);
            f.Anim = "idle";
            return f;
        }

        /// <summary>
        /// The back-view stance is borrowed from the hurt flinch, where one foot is still lifted. Repaints the legs level:
        /// jacket hem with the pants top, two legs split by a dark seam, both shoes on the same row - the back-view twin of
        /// the front idle (bottom 4 rows, 9 px around the body centre). '_' = ground shadow.
        /// </summary>
        static readonly string[] BackLegs =
        {
            "#wwpppwW#",
            "#PppPppP#",
            "#ppP#Ppp#",
            "#oo#_#oo#",
        };

        static void LevelBackLegs(ArtImage cell)
        {
            int bottom = -1, left = CW, right = -1;
            for (int y = 0; y < CH; y++)
            for (int x = 0; x < CW; x++)
            {
                if (cell[x, y].A != 255) continue;
                bottom = Math.Max(bottom, y);
                left = Math.Min(left, x);
                right = Math.Max(right, x);
            }
            if (bottom < 0) return;
            int cx = (left + right) / 2, half = BackLegs[0].Length / 2;
            Rgba shadow = cell[cx - half - 1, bottom]; // the ground shadow just outside the feet
            if (shadow.A == 0 || shadow.A == 255) shadow = new Rgba(0, 0, 0, 64);
            var colours = new Dictionary<char, Rgba>
            {
                ['#'] = Black, ['w'] = WarmLight, ['W'] = WarmDark, ['p'] = PantsLight, ['P'] = PantsDark,
                ['o'] = ShoeDark, ['_'] = shadow,
            };
            for (int r = 0; r < BackLegs.Length; r++)
            {
                int y = bottom - (BackLegs.Length - 1) + r;
                for (int i = 0; i < BackLegs[r].Length; i++)
                    cell[cx - half + i, y] = colours[BackLegs[r][i]];
            }
        }

        /// <summary>All frames of the game sheet: rows = [anims x dirs], each row the frames of that animation.</summary>
        public static List<List<Frame>> BuildFrames(ArtImage src)
        {
            var rows = new List<List<Frame>>();
            foreach (var (anim, n) in Anims)
            foreach (string d in Dirs)
            {
                List<Frame> frames = anim switch
                {
                    "idle" => IdleFrames(src, d),
                    "walk" => Enumerable.Range(0, 6).Select(i => SourceFrame(src, WalkRow[d], i, d, anim, i)).ToList(),
                    "hurt" => Enumerable.Range(0, 4).Select(i => SourceFrame(src, HurtRow[d], i, d, anim, i)).ToList(),
                    "death" => Enumerable.Range(0, 6).Select(i => SourceFrame(src, DeathRow, i, d, anim, i)).ToList(),
                    "happy" => HappyFrames(Standing(src, d)),
                    _ => AngryFrames(Standing(src, d)),
                };
                foreach (Frame f in frames) f.Dir = d;
                if (frames.Count != n) throw new InvalidOperationException($"{anim} {d}: {frames.Count} frames instead of {n}");
                rows.Add(frames);
            }
            return rows;
        }

        // ================================================================== writing

        public static int SheetWidth => Cols * CW;

        /// <summary>
        /// The reference colours, the mask, the fixed-colour sheet (hearts, flashes, ghost: opaque) and the shadow sheet (the
        /// translucent ground shadow) - the shadow has its own layer so a view can switch it off. The body is bald
        /// (<see cref="ArtHair.Bald"/>): the original hair is a sheet of its own (<see cref="ArtHair.Original"/>).
        /// <paramref name="bald"/> = false keeps the hair (the reference picture of the part guide).
        /// </summary>
        public static (ArtImage colour, ArtImage mask, ArtImage fixedSheet, ArtImage shadowSheet) WriteSheets(List<List<Frame>> rows,
            bool bald = true)
        {
            int w = SheetWidth, h = rows.Count * CH;
            var colour = new ArtImage(w, h);
            var mask = new ArtImage(w, h);
            for (int r = 0; r < rows.Count; r++)
            for (int i = 0; i < rows[r].Count; i++)
                foreach (var kv in (bald ? ArtHair.Bald(rows[r][i]) : rows[r][i]).Px)
                {
                    var (x, y) = kv.Key;
                    if (x < 0 || y < 0 || x >= CW || y >= CH) continue;
                    Px p = kv.Value;
                    int X = i * CW + x, Y = r * CH + y;
                    colour[X, Y] = p.Region == R.Fixed || p.Region == R.Outline ? p.C : Shade(DefaultColours[p.Region], p.Region, p.Tone);
                    mask[X, Y] = new Rgba(p.Region, p.Tone, p.Flags, 255);
                }
            var fixedSheet = new ArtImage(w, h);
            var shadowSheet = new ArtImage(w, h);
            for (int i = 0; i < mask.Pixels.Length; i++)
            {
                if (mask.Pixels[i].A == 0 || mask.Pixels[i].R != R.Fixed) continue;
                if (colour.Pixels[i].A < 255) shadowSheet.Pixels[i] = colour.Pixels[i]; // see Px.IsShadow
                else fixedSheet.Pixels[i] = colour.Pixels[i];
            }
            return (colour, mask, fixedSheet, shadowSheet);
        }

        /// <summary>A part drawn into a mask sheet: <paramref name="part"/> gives the mask pixels of every frame.</summary>
        public static ArtImage WritePart(List<List<Frame>> rows, Func<Frame, Mask> part)
        {
            var img = new ArtImage(SheetWidth, rows.Count * CH);
            for (int r = 0; r < rows.Count; r++)
            for (int i = 0; i < rows[r].Count; i++)
                foreach (var kv in part(rows[r][i]))
                {
                    var (x, y) = kv.Key;
                    if (x < 0 || y < 0 || x >= CW || y >= CH) continue;
                    img[i * CW + x, r * CH + y] = new Rgba(kv.Value.Region, kv.Value.Tone, kv.Value.Flags, 255);
                }
            return img;
        }
    }
}
