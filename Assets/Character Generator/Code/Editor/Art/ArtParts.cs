using System;
using System.Collections.Generic;
using System.Linq;
using static PixelCharacterGenerator.EditorTools.Art.ArtFrames;

namespace PixelCharacterGenerator.EditorTools.Art
{
    /// <summary>Anchors of a frame: head box and the side the character faces.</summary>
    public sealed class Geo
    {
        public readonly Frame F;
        public readonly int Top, HeadBottom;
        public readonly int? L, R, Cx;
        public readonly int Front;

        public Geo(Frame f)
        {
            F = f;
            (Top, HeadBottom) = HeadRows(f);
            var span = Span(f, Top + 4);
            if (span.HasValue)
            {
                L = span.Value.lo;
                R = span.Value.hi;
                Cx = (span.Value.lo + span.Value.hi) / 2;
            }
            Front = f.Dir == "right" ? 1 : f.Dir == "left" ? -1 : 0;
        }

        public IEnumerable<KeyValuePair<(int x, int y), Px>> Head() =>
            F.Px.Where(kv => kv.Key.y >= Top && kv.Key.y <= HeadBottom && kv.Value.Region != Art.R.Fixed).ToList();

        public int At((int x, int y) k) => F.RegionAt(k);
    }

    /// <summary>
    /// The built-in parts (hats, hairstyles, eyes, tops, pants): each one turns a labelled frame into the mask pixels it
    /// draws over the base character, so it follows every frame (hops, bobbing, side views, hurt flashes).
    /// </summary>
    public static class ArtParts
    {
        const int O = Art.R.Outline, SKIN = Art.R.Skin, EYES = Art.R.Eyes, HAIR = Art.R.Hair, TOP = Art.R.Top, SHIRT = Art.R.Shirt,
            PANTS = Art.R.Pants, HAT = Art.R.Hat, HA = Art.R.HatAccent, ACCENT = Art.R.Accent, WHITE = Art.R.White,
            NONE = Art.R.None, FIXED = Art.R.Fixed;
        const int DARK = Art.R.Dark, BASE = Art.R.Base, LIGHT = Art.R.Light, DEEP = Art.R.Deep;
        const int BEHIND = Art.R.Behind;

        /// <summary>Slot folder -> part id -> generator (the order of the generated files).</summary>
        public static readonly (string slot, (string id, Func<Frame, Mask> fn)[] parts)[] BuiltIn =
        {
            ("Hat", new (string, Func<Frame, Mask>)[]
            {
                ("beanie", HatBeanie), ("cap", HatCap), ("sunhat", HatSunhat), ("catears", HatCatears), ("headband", HatHeadband),
            }),
            ("Hair", new (string, Func<Frame, Mask>)[]
            {
                // over the original hair (the body is bald, see ArtHair)
                ("ponytail", WithOriginal(HairPonytail)), ("pigtails", WithOriginal(HairPigtails)), ("bun", WithOriginal(HairBun)),
                ("long", WithOriginal(HairLong)), ("ears", WithOriginal(HairEars)), ("fluffy", WithOriginal(HairFluffy)),
                // short haircuts, on the bald skull
                ("bald", HairBald), ("crew", HairCrew), ("buzz", HairBuzz), ("quiff", HairQuiff), ("sidepart", HairSidepart),
            }),
            ("Eyes", new (string, Func<Frame, Mask>)[]
            {
                ("big", EyesBig), ("lashes", EyesLashes), ("sleepy", EyesSleepy), ("tall", EyesTall),
            }),
            ("Top", new (string, Func<Frame, Mask>)[]
            {
                ("tshirt", TopTshirt), ("overalls", TopOveralls), ("striped", TopStriped), ("hoodie", TopHoodie),
            }),
            ("Pants", new (string, Func<Frame, Mask>)[]
            {
                ("shorts", PantsShorts), ("skirt", PantsSkirt), ("cuffed", PantsCuffed),
            }),
        };

        static MaskPx M(int region, int tone = BASE, int flags = 0) => new MaskPx(region, tone, flags);

        // ================================================================== helpers

        public static bool Drawable(Frame f, bool emoteFree = false)
        {
            if (f.Kind == FrameKind.Ghost) return false;
            if (emoteFree && (f.Kind != FrameKind.Normal || (f.Anim == "happy" && f.Index >= 1 && f.Index <= 4) || f.Anim == "angry"))
                return false;
            return true;
        }

        /// <summary>Flash frames: everything but the outline is drawn in the flat flash colour.</summary>
        public static Mask Finish(Frame f, Mask outMask)
        {
            int flat = f.Kind == FrameKind.FlashRed ? Art.R.FlashRed : f.Kind == FrameKind.FlashWhite ? Art.R.FlashWhite : -1;
            if (flat < 0) return outMask;
            var res = new Mask();
            foreach (var kv in outMask)
                res[kv.Key] = kv.Value.Region == O ? M(O, BASE, kv.Value.Flags) : M(flat, BASE, kv.Value.Flags);
            return res;
        }

        /// <summary>Adds a 1 px black outline around the drawn pixels where the base is empty.</summary>
        public static Mask OutlineAround(Mask outMask, Frame f, bool behind = false)
        {
            var add = new Mask();
            foreach (var kv in outMask)
            {
                if (kv.Value.Region == O) continue;
                var (x, y) = kv.Key;
                foreach (var q in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                {
                    if (outMask.ContainsKey(q) || add.ContainsKey(q)) continue;
                    if (!f.Px.TryGetValue(q, out Px p) || p.IsShadow) add[q] = M(O, BASE, behind ? BEHIND : 0);
                }
            }
            foreach (var kv in add) outMask[kv.Key] = kv.Value;
            return outMask;
        }

        static Mask Dome(Geo g, int rows, int region = HAT)
        {
            var res = new Mask();
            foreach (var kv in g.Head())
            {
                if (kv.Key.y > g.Top + rows) continue;
                int t = kv.Value.Tone;
                int tone = t == BASE ? BASE : t == DARK ? DARK : t == DEEP ? DARK : t == LIGHT ? LIGHT : BASE;
                res[kv.Key] = kv.Value.Region == O ? M(O) : M(region, tone);
            }
            return res;
        }

        // ================================================================== hats

        static Mask HatBeanie(Frame f)
        {
            if (!Drawable(f)) return new Mask();
            var g = new Geo(f);
            if (g.Cx == null) return new Mask();
            int cx = g.Cx.Value;
            Mask res = Dome(g, 4);
            foreach (var kv in res.ToList())
                if (kv.Key.y == g.Top + 4 && kv.Value.Region != O)
                    res[kv.Key] = M(HA, kv.Key.x % 2 != 0 ? BASE : DARK); // ribbed cuff
            foreach (var kv in g.Head())
                if (kv.Key.y == g.Top + 5 && kv.Value.Region == HAIR) res[kv.Key] = M(O);
            var pompom = new (int dx, int dy, int r)[]
            {
                (-1, -3, O), (0, -3, O), (1, -3, O), (-2, -2, O), (-1, -2, HA), (0, -2, HA), (1, -2, HA), (2, -2, O),
                (-2, -1, O), (-1, -1, HA), (0, -1, HA), (1, -1, HA), (2, -1, O),
            };
            foreach (var (dx, dy, r) in pompom)
                res[(cx + dx, g.Top + dy)] = M(r, (dx, dy) == (-1, -2) ? LIGHT : BASE);
            return Finish(f, res);
        }

        static Mask HatCap(Frame f)
        {
            if (!Drawable(f)) return new Mask();
            var g = new Geo(f);
            if (g.Cx == null) return new Mask();
            Mask res = Dome(g, 3);
            int y = g.Top + 4;
            var (lo, hi) = Span(f, y).Value;
            if (f.Dir == "down")
            {
                for (int x = lo + 1; x < hi; x++)
                {
                    res[(x, y)] = M(HAT, DARK); // the brim seen from the front
                    if (g.At((x, y + 1)) == HAIR) res[(x, y + 1)] = M(O);
                }
                res[(g.Cx.Value, g.Top + 2)] = M(HA); // logo
            }
            else if (f.Dir == "left" || f.Dir == "right")
            {
                int edge = g.Front > 0 ? hi : lo;
                for (int i = 1; i < 4; i++)
                {
                    res[(edge + g.Front * i, y)] = M(HAT, i < 3 ? BASE : DARK);
                    res[(edge + g.Front * i, y + 1)] = M(O);
                    res[(edge + g.Front * i, y - 1)] = M(O);
                }
                res[(edge + g.Front * 4, y)] = M(O);
                for (int x = lo + 1; x < hi; x++)
                    if (g.At((x, y)) == HAIR) res[(x, y)] = M(HAT, DARK);
            }
            return Finish(f, res);
        }

        static Mask HatSunhat(Frame f)
        {
            if (!Drawable(f)) return new Mask();
            var g = new Geo(f);
            if (g.Cx == null) return new Mask();
            Mask res = Dome(g, 3);
            foreach (var kv in res.ToList())
                if (kv.Key.y == g.Top + 3 && kv.Value.Region != O) res[kv.Key] = M(HA); // ribbon
            int y = g.Top + 4;
            var (lo, hi) = Span(f, y).Value;
            for (int x = lo - 2; x < hi + 3; x++)
            {
                res[(x, y)] = M(HAT, lo + 1 <= x && x <= hi - 1 ? LIGHT : BASE);
                if (!(lo <= x && x <= hi)) res[(x, y - 1)] = M(O);
                int below = g.At((x, y + 1));
                if (below == HAIR || below == NONE || below == O) res[(x, y + 1)] = M(O);
            }
            res[(lo - 3, y)] = M(O);
            res[(hi + 3, y)] = M(O);
            return Finish(f, res);
        }

        // A LEFT cat ear (the right one is mirrored). The second-to-last row lies on the top row of the head, with column
        // CatEarRootCol + 1 on the left end of that row: the outer edge goes straight up from the head's rounded corner,
        // the inner edge runs diagonally down into the hair, and the two bottom rows replace the head outline with fur so
        // the ear grows out of the head instead of sitting on it.
        // O outline (only where the head has nothing / its outline), F fur, D dark fur, L light fur, p pink inside.
        static readonly string[] CatEarFront =
        {
            "OO...",
            "OpO..",
            "OppO.",
            "OppFO",
            ".OFF.",
        };
        // Seen from behind (and the far ear in the side views): the back of the ear, all fur.
        static readonly string[] CatEarBack =
        {
            "OO...",
            "OLO..",
            "OFDO.",
            "OFFDO",
            ".OFF.",
        };
        const int CatEarRootCol = 3;

        static Mask HatCatears(Frame f)
        {
            if (!Drawable(f)) return new Mask();
            var g = new Geo(f);
            if (g.Cx == null) return new Mask();
            // rooted on the bald skull (one row under the top of the original hair): on a short haircut the ears sit on the
            // head, on longer hair they grow out of it
            int rootY = ArtHair.SkullTop(f);
            var top = Span(ArtHair.Bald(f), rootY);
            if (top == null) return new Mask();
            int lo = top.Value.lo, hi = top.Value.hi;
            var res = new Mask();

            switch (f.Dir)
            {
                case "down":
                    StampEar(f, res, CatEarFront, lo, rootY, false);
                    StampEar(f, res, CatEarFront, hi, rootY, true);
                    break;
                case "up":
                    StampEar(f, res, CatEarBack, lo, rootY, false);
                    StampEar(f, res, CatEarBack, hi, rootY, true);
                    break;
                default:
                {
                    // side view: the ear at the back of the head shows its fur, the one towards the face its pink inside
                    bool right = f.Dir == "right";
                    StampEar(f, res, right ? CatEarBack : CatEarFront, lo, rootY, false);
                    StampEar(f, res, right ? CatEarFront : CatEarBack, hi, rootY, true);
                    break;
                }
            }
            return Finish(f, res);
        }

        /// <summary>
        /// Draws an ear template with its root (second-to-last row, column <see cref="CatEarRootCol"/> + 1) on
        /// (<paramref name="rootX"/>, <paramref name="rootY"/>); mirrored for a right ear.
        /// </summary>
        static void StampEar(Frame f, Mask res, string[] ear, int rootX, int rootY, bool mirror)
        {
            int rootRow = ear.Length - 2;
            for (int r = 0; r < ear.Length; r++)
            for (int c = 0; c < ear[r].Length; c++)
            {
                char ch = ear[r][c];
                if (ch == '.') continue;
                int dx = c - CatEarRootCol - 1;
                var k = (rootX + (mirror ? -dx : dx), rootY + r - rootRow);
                if (ch == 'O')
                {
                    int at = f.RegionAt(k);
                    if (at != NONE && at != O && at != FIXED) continue; // never a black line through the hair
                    if (res.TryGetValue(k, out MaskPx old) && old.Region != O) continue; // the other ear's fur wins
                    res[k] = M(O);
                }
                else if (ch == 'p') res[k] = M(HA);
                else res[k] = M(HAT, ch == 'D' ? DARK : ch == 'L' ? LIGHT : BASE);
            }
        }

        static Mask HatHeadband(Frame f)
        {
            if (!Drawable(f)) return new Mask();
            var g = new Geo(f);
            if (g.Cx == null) return new Mask();
            var res = new Mask();
            int y = g.Top + 3;
            foreach (var kv in g.Head())
            {
                if (kv.Key.y == y && kv.Value.Region == HAIR) res[kv.Key] = M(HAT);
                if (kv.Key.y == y + 1 && kv.Value.Region == HAIR) res[kv.Key] = M(HAT, DARK);
            }
            if (f.Dir != "up")
            {
                int side = f.Dir != "left" ? 1 : -1;
                int bx = (side > 0 ? g.R.Value : g.L.Value) - 2 * side;
                var bow = new (int dx, int dy, int r)[]
                {
                    (-2, -1, O), (-1, -1, O), (1, -1, O), (2, -1, O), (-3, 0, O), (-2, 0, HAT), (-1, 0, HA), (0, 0, O),
                    (1, 0, HA), (2, 0, HAT), (3, 0, O), (-2, 1, O), (-1, 1, O), (1, 1, O), (2, 1, O),
                };
                foreach (var (dx, dy, r) in bow) res[(bx + dx, g.Top + 1 + dy)] = M(r);
            }
            return Finish(f, res);
        }

        // ================================================================== hairstyles

        /// <summary>A hairstyle that adds to the original hair (tails, buns, volume): the original hair + its own pixels on top.</summary>
        static Func<Frame, Mask> WithOriginal(Func<Frame, Mask> style) => f => ArtHair.Over(ArtHair.Original(f), style(f));

        static void Tail(Mask res, int x0, int y0, int length, int width, int step, int flags)
        {
            for (int j = 0; j < length; j++)
            {
                int w = j < length - 2 ? width : Math.Max(1, width - 1);
                for (int i = 0; i < w; i++) res[(x0 + step * i, y0 + j)] = M(HAIR, i == w - 1 ? DARK : BASE, flags);
            }
        }

        static Mask HairPonytail(Frame f)
        {
            if (!Drawable(f)) return new Mask();
            var g = new Geo(f);
            if (g.Cx == null) return new Mask();
            var res = new Mask();
            if (f.Dir == "left" || f.Dir == "right")
            {
                int back = g.Front > 0 ? g.L.Value : g.R.Value;
                int step = -g.Front;
                Tail(res, back + step, g.Top + 4, 7, 3, step, 0);
                res[(back + step, g.Top + 4)] = M(ACCENT); // hair tie
                res[(back + step, g.Top + 5)] = M(ACCENT, DARK);
            }
            else if (f.Dir == "up")
            {
                for (int j = 0; j < 6; j++)
                    foreach (int dx in new[] { -1, 0, 1 })
                        res[(g.Cx.Value + dx, g.HeadBottom - 1 + j)] = M(HAIR, dx == 1 ? DARK : BASE);
                res[(g.Cx.Value, g.HeadBottom - 2)] = M(ACCENT);
            }
            else return new Mask(); // from the front the tail is hidden behind the head
            return Finish(f, OutlineAround(res, f));
        }

        static Mask HairPigtails(Frame f)
        {
            if (!Drawable(f)) return new Mask();
            var g = new Geo(f);
            if (g.Cx == null) return new Mask();
            var res = new Mask();
            int y0 = g.Top + 5;
            if (f.Dir == "down" || f.Dir == "up")
            {
                Tail(res, g.L.Value - 1, y0, 7, 2, -1, BEHIND);
                Tail(res, g.R.Value + 1, y0, 7, 2, 1, BEHIND);
                foreach (int x in new[] { g.L.Value - 1, g.R.Value + 1 }) res[(x, y0)] = M(ACCENT);
            }
            else
            {
                int back = g.Front > 0 ? g.L.Value : g.R.Value;
                Tail(res, back - g.Front, y0, 7, 2, -g.Front, BEHIND);
                res[(back - g.Front, y0)] = M(ACCENT);
            }
            return Finish(f, OutlineAround(res, f, true));
        }

        static Mask HairBun(Frame f)
        {
            if (!Drawable(f)) return new Mask();
            var g = new Geo(f);
            if (g.Cx == null) return new Mask();
            var res = new Mask();
            int cx = f.Dir == "down" || f.Dir == "up" ? g.Cx.Value : g.Cx.Value - 2 * g.Front;
            var shape = new[] { (-1, -3), (0, -3), (1, -3), (-2, -2), (-1, -2), (0, -2), (1, -2), (2, -2),
                                (-2, -1), (-1, -1), (0, -1), (1, -1), (2, -1) };
            foreach (var (dx, dy) in shape)
                res[(cx + dx, g.Top + dy)] = M(HAIR, (dx, dy) == (-1, -2) ? LIGHT : dy == -1 ? DARK : BASE);
            foreach (int dx in new[] { -1, 0, 1 }) res[(cx + dx, g.Top - 1)] = M(ACCENT); // hair tie
            return Finish(f, OutlineAround(res, f));
        }

        static Mask HairLong(Frame f)
        {
            if (!Drawable(f)) return new Mask();
            var g = new Geo(f);
            if (g.Cx == null) return new Mask();
            var res = new Mask();
            int y0 = g.Top + 6, y1 = g.HeadBottom + 4;
            int L = g.L.Value, Rr = g.R.Value, cx = g.Cx.Value;
            if (f.Dir == "down")
            {
                for (int y = y0; y <= y1; y++)
                    foreach (var (x, tone) in new[] { (L - 1, DARK), (L, BASE), (Rr, BASE), (Rr + 1, DARK) })
                    {
                        int here = g.At((x, y));
                        if (y <= g.HeadBottom)
                        {
                            if (here == NONE || here == O) res[(x, y)] = M(HAIR, tone);
                        }
                        else if (here == NONE || here == O || here == TOP || here == SKIN)
                            res[(x, y)] = M(HAIR, tone); // strands over the shoulders
                    }
            }
            else if (f.Dir == "up")
            {
                for (int y = g.HeadBottom - 1; y <= y1; y++)
                for (int x = L; x <= Rr; x++)
                    if (y <= g.HeadBottom + 1 || (L + 1 <= x && x <= Rr - 1))
                        res[(x, y)] = M(HAIR, (x - cx) % 3 == 0 ? DARK : BASE);
            }
            else
            {
                int back = g.Front > 0 ? L : Rr;
                for (int y = y0; y <= y1; y++)
                for (int i = 0; i < 3; i++)
                {
                    int x = back + i * g.Front;
                    int here = g.At((x, y));
                    if (here == NONE || here == O || here == TOP || here == HAIR || here == FIXED)
                        res[(x, y)] = M(HAIR, i == 0 ? DARK : BASE);
                }
            }
            return Finish(f, OutlineAround(res, f));
        }

        /// <summary>
        /// Fluffy animal ears made of hair (hair colour, a skin-pink inside) lying at an angle on the top corners of the
        /// head: outward in the front / back views, backward in the side views. Unlike the "Cat Ears" hat they are part
        /// of the hairstyle.
        /// </summary>
        static Mask HairEars(Frame f)
        {
            if (!Drawable(f)) return new Mask();
            var g = new Geo(f);
            if (g.Cx == null) return new Mask();
            var res = new Mask();
            int cx = g.Cx.Value;
            // One ear leaning to the LEFT (x grows to the right, the bottom row is rooted in the head, rows top-4 .. top+1).
            // O outline (only where the head has nothing), h hair, p pink inside, l light.
            string[] ear =
            {
                "OO.......",
                "OlhOO....",
                ".OhhhO...",
                ".OhpphO..",
                "..OhpphO.",
                "...hhhhh.",
            };
            bool front = f.Dir == "down" || f.Dir == "up";
            // (x of the root column, direction of the lean, row offset)
            var ears = front
                ? new[] { (cx - 3, -1, 0), (cx + 3, 1, 0) }
                : new[] { (cx - g.Front, -g.Front, 0) }; // sides: one ear (the other one hides behind the head)
            foreach (var (anchor, d, dy) in ears)
            {
                for (int r = 0; r < ear.Length; r++)
                for (int i = 0; i < ear[r].Length; i++)
                {
                    char c = ear[r][i];
                    if (c == '.') continue;
                    var k = (anchor + d * (6 - i), g.Top - 4 + r + dy);
                    int at = g.At(k);
                    if (c == 'O')
                    {
                        if (at != NONE && at != FIXED) continue;              // the head already has an outline here
                        if (res.TryGetValue(k, out MaskPx old) && old.Region != O) continue;
                        res[k] = M(O);
                    }
                    else if (c == 'p') res[k] = f.Dir == "up" ? M(HAIR, DARK) : M(SKIN, BASE);
                    else res[k] = M(HAIR, c == 'l' ? LIGHT : BASE);
                }
            }
            return Finish(f, res);
        }

        static Mask HairFluffy(Frame f)
        {
            if (!Drawable(f)) return new Mask();
            var g = new Geo(f);
            if (g.Cx == null) return new Mask();
            var res = new Mask();
            int limit = g.Top + 7;
            foreach (var kv in g.Head())
            {
                if (kv.Value.Region != O || kv.Key.y > limit) continue;
                var (x, y) = kv.Key;
                // push the outline one pixel out, the old outline becomes hair (more volume)
                bool moved = false;
                foreach (var q in new[] { (x + 1, y), (x - 1, y), (x, y - 1) })
                {
                    if (!f.Px.ContainsKey(q) && !res.ContainsKey(q))
                    {
                        res[q] = M(O);
                        moved = true;
                    }
                }
                if (moved && new[] { (x + 1, y), (x - 1, y), (x, y + 1) }.All(n => g.At(n) != SKIN)) res[(x, y)] = M(HAIR);
            }
            return Finish(f, res);
        }

        // ------------------------------------------------------------------ short haircuts
        // The body is bald (see ArtHair): a short cut paints its hair on the skull, above its cut line - no hair volume, so
        // the head is visibly smaller than with the original hair. The ear of the side views is on the bald body already.

        /// <summary>No hair at all: the bald body shows (an empty mask, unlike "no part" which is the original hair).</summary>
        static Mask HairBald(Frame f) => new Mask();

        static Mask HairCrew(Frame f) => f.Kind != FrameKind.Normal ? new Mask() : ArtHair.OnSkull(f, 6, 7);

        static Mask HairBuzz(Frame f)
        {
            if (f.Kind != FrameKind.Normal) return new Mask();
            // stubble: dark, the deepest tone along the top outline of the skull
            return ArtHair.OnSkull(f, 5, 6, (k, _) => ArtHair.BaldRegionAt(f, (k.x, k.y - 1)) == O ? DEEP : DARK);
        }

        static Mask HairQuiff(Frame f)
        {
            if (f.Kind != FrameKind.Normal) return new Mask();
            var g = new Geo(f);
            if (g.Cx == null) return new Mask();
            Mask res = ArtHair.OnSkull(f, 6, 7);
            if (f.Dir == "up") return res;
            int top = ArtHair.SkullTop(f);
            int fr = g.Front != 0 ? g.Front : 1;
            int fx = g.Cx.Value + 2 * g.Front; // the wave sits over the forehead (towards the facing side)
            var wave = new (int dx, int dy, int r)[]
                { (-2, -1, O), (-1, -2, O), (0, -2, O), (1, -2, O), (2, -1, O), (-1, -1, HAIR), (0, -1, HAIR), (1, -1, HAIR), (3, 0, O) };
            foreach (var (dx, dy, r) in wave)
                res[(fx + dx * fr, top + dy)] = M(r, r == HAIR && dx == 0 ? LIGHT : BASE);
            foreach (int dx in new[] { -1, 0, 1, 2 })
            {
                int x = fx + dx * fr;
                if (ArtHair.BaldRegionAt(f, (x, top)) == O) res[(x, top)] = M(HAIR); // the wave grows out of the skull
            }
            return res;
        }

        static Mask HairSidepart(Frame f)
        {
            if (f.Kind != FrameKind.Normal) return new Mask();
            var g = new Geo(f);
            if (g.Cx == null) return new Mask();
            Mask res = ArtHair.OnSkull(f, 7, 7);
            int top = ArtHair.SkullTop(f);
            bool IsHair((int, int) k) => res.TryGetValue(k, out MaskPx p) && p.Region == HAIR;
            int partX = f.Dir != "left" ? g.Cx.Value - 2 : g.Cx.Value + 2;
            for (int y = top + 1; y < top + 4; y++)
                if (IsHair((partX, y))) res[(partX, y)] = M(HAIR, DEEP); // the parting
            if (f.Dir == "down" || f.Dir == "left" || f.Dir == "right")
            {
                int sweep = f.Dir != "left" ? 1 : -1; // the swept fringe: a light streak going down to the far side
                for (int i = 0; i < 4; i++)
                {
                    var k = (partX + sweep * (i + 1), top + 2 + i / 2);
                    if (IsHair(k)) res[k] = M(HAIR, LIGHT);
                }
            }
            return res;
        }

        // ================================================================== eyes (not in emotes / flashes)

        static List<(int ex, int ey, int eb, int inner)> EyeParts(Frame f)
        {
            if (!Drawable(f, true)) return null;
            var es = EyesOf(f);
            if (es.Count == 0) return null;
            double centre = es.Sum(e => e.x) / (double)es.Count;
            var res = new List<(int, int, int, int)>();
            foreach (var (ex, ey, eb) in es)
            {
                int inner = ex < centre ? 1 : -1;
                if (es.Count == 1) inner = f.Dir == "right" ? -1 : 1;
                res.Add((ex, ey, eb, inner));
            }
            return res;
        }

        static Mask EyesBig(Frame f)
        {
            var es = EyeParts(f);
            var res = new Mask();
            if (es == null) return res;
            foreach (var (ex, ey, eb, inner) in es)
            {
                for (int y = ey; y <= eb; y++) res[(ex + inner, y)] = M(EYES);
                res[(ex, ey)] = M(WHITE); // sparkle
            }
            return res;
        }

        static Mask EyesLashes(Frame f)
        {
            var es = EyeParts(f);
            var res = new Mask();
            if (es == null) return res;
            foreach (var (ex, ey, _, inner) in es)
            {
                res[(ex - inner, ey - 1)] = M(O);
                res[(ex - inner, ey)] = M(O);
            }
            return res;
        }

        static Mask EyesSleepy(Frame f)
        {
            var es = EyeParts(f);
            var res = new Mask();
            if (es == null) return res;
            foreach (var (ex, ey, eb, inner) in es)
            {
                for (int y = ey; y < eb; y++) res[(ex, y)] = M(SKIN);
                res[(ex - inner, eb)] = M(EYES);
            }
            return res;
        }

        static Mask EyesTall(Frame f)
        {
            var es = EyeParts(f);
            var res = new Mask();
            if (es == null) return res;
            foreach (var (ex, ey, _, _) in es)
            {
                res[(ex, ey - 1)] = M(EYES);
                res[(ex, ey)] = M(WHITE);
            }
            return res;
        }

        // ================================================================== tops

        static Mask Recolour(Frame f, Dictionary<int, int> mapping)
        {
            var res = new Mask();
            if (f.Kind != FrameKind.Normal) return res;
            foreach (var kv in f.Px)
                if (mapping.TryGetValue(kv.Value.Region, out int to)) res[kv.Key] = M(to, kv.Value.Tone);
            return res;
        }

        static Mask TopTshirt(Frame f) => Recolour(f, new Dictionary<int, int> { [TOP] = SHIRT });

        static Mask TopOveralls(Frame f)
        {
            Mask res = Recolour(f, new Dictionary<int, int> { [TOP] = SHIRT, [SHIRT] = PANTS });
            var bib = f.Px.Where(kv => kv.Value.Region == SHIRT).Select(kv => kv.Key).ToList();
            if (res.Count > 0 && bib.Count > 0)
            {
                int ty = bib.Min(k => k.y);
                var row = bib.Where(k => k.y == ty).Select(k => k.x).OrderBy(x => x).ToList();
                foreach (int x in new[] { row[0], row[row.Count - 1] }) res[(x, ty)] = M(ACCENT); // buttons
            }
            return res;
        }

        static Mask TopStriped(Frame f)
        {
            var res = new Mask();
            if (f.Kind != FrameKind.Normal) return res;
            foreach (var kv in f.Px)
                if (kv.Value.Region == SHIRT && kv.Key.y % 2 == 0) res[kv.Key] = M(ACCENT, kv.Value.Tone);
            return res;
        }

        static Mask TopHoodie(Frame f)
        {
            var res = new Mask();
            if (f.Kind != FrameKind.Normal) return res;
            var g = new Geo(f);
            var shirt = f.Px.Where(kv => kv.Value.Region == SHIRT).Select(kv => kv.Key).ToList();
            if (f.Dir == "down" && shirt.Count > 0)
            {
                int ty = shirt.Min(k => k.y);
                var xs = shirt.Where(k => k.y == ty).Select(k => k.x).OrderBy(x => x).ToList();
                int mid = (xs[0] + xs[xs.Count - 1]) / 2;
                foreach (int x in new[] { mid - 1, mid + 1 })
                {
                    res[(x, ty)] = M(ACCENT); // drawstrings
                    res[(x, ty + 1)] = M(ACCENT, DARK);
                }
            }
            if (g.Cx != null && (f.Dir == "up" || f.Dir == "left" || f.Dir == "right"))
            {
                // the hood lies on the shoulders behind the head: anchored to the top row of the jacket (not to the head),
                // so it stays put while the head bobs and always covers the neck - no gap, no floating piece
                var jacket = f.Px.Where(kv => kv.Value.Region == TOP).Select(kv => kv.Key.y).ToList();
                int y = jacket.Count > 0 ? jacket.Min() - 1 : g.HeadBottom + 1;
                IEnumerable<int> xs;
                if (f.Dir == "up") xs = Enumerable.Range(g.Cx.Value - 3, 7);
                else
                {
                    int back = g.Front > 0 ? g.L.Value : g.R.Value;
                    xs = Enumerable.Range(0, 4).Select(i => back + g.Front * i);
                }
                foreach (int x in xs)
                {
                    res[(x, y)] = M(TOP, DARK);
                    res[(x, y - 1)] = M(TOP);
                }
                res = OutlineAround(res, f);
            }
            return res;
        }

        // ================================================================== pants

        static List<KeyValuePair<(int x, int y), Px>> Legs(Frame f) => f.Px.Where(kv => kv.Value.Region == PANTS).ToList();

        static Mask PantsShorts(Frame f)
        {
            var res = new Mask();
            if (f.Kind != FrameKind.Normal) return res;
            var legs = Legs(f);
            if (legs.Count == 0) return res;
            int cut = (legs.Min(kv => kv.Key.y) + legs.Max(kv => kv.Key.y) + 1) / 2;
            foreach (var kv in legs)
                if (kv.Key.y > cut) res[kv.Key] = M(SKIN, kv.Value.Tone == DARK ? DARK : BASE);
            return res;
        }

        static Mask PantsSkirt(Frame f)
        {
            var res = new Mask();
            if (f.Kind != FrameKind.Normal) return res;
            var legs = Legs(f);
            if (legs.Count == 0) return res;
            var legKeys = new HashSet<(int, int)>(legs.Select(kv => kv.Key));
            var ys = legs.Select(kv => kv.Key.y).Distinct().OrderBy(y => y).ToList();
            var flareRows = ys.Take(2).ToList();
            int lastFlare = flareRows[flareRows.Count - 1];
            foreach (int y in flareRows)
            {
                var xs = legs.Where(kv => kv.Key.y == y).Select(kv => kv.Key.x).OrderBy(x => x).ToList();
                int lo = xs[0], hi = xs[xs.Count - 1];
                for (int x = lo - 1; x < hi + 2; x++) res[(x, y)] = M(PANTS, y == lastFlare ? DARK : BASE);
                res[(lo - 2, y)] = M(O);
                res[(hi + 2, y)] = M(O);
            }
            int hem = lastFlare + 1;
            var hx = res.Where(kv => kv.Key.y == lastFlare && kv.Value.Region != O).Select(kv => kv.Key.x).OrderBy(x => x).ToList();
            for (int x = hx[0] - 1; x < hx[hx.Count - 1] + 2; x++)
                if (!legKeys.Contains((x, hem))) res[(x, hem)] = M(O);
            foreach (var kv in legs)
                if (kv.Key.y > lastFlare) res[kv.Key] = M(SKIN, kv.Value.Tone == DARK ? DARK : BASE); // bare legs under the skirt
            return res;
        }

        static Mask PantsCuffed(Frame f)
        {
            var res = new Mask();
            if (f.Kind != FrameKind.Normal) return res;
            var bottom = new Dictionary<int, int>();
            foreach (var kv in Legs(f))
                bottom[kv.Key.x] = Math.Max(bottom.TryGetValue(kv.Key.x, out int b) ? b : -1, kv.Key.y);
            foreach (var kv in bottom) res[(kv.Key, kv.Value)] = M(PANTS, LIGHT);
            return res;
        }
    }
}
