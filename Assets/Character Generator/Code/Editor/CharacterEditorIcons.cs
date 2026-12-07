using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>
    /// The icons of the character tools, drawn here as 16x16 pixel art (emoji in labels show up as empty boxes in some
    /// editor builds on Windows / Linux). The outline follows the editor skin (light on the dark skin, dark on the light
    /// one); the fills are mid-tones that read on both. Textures are made on first use and remade after a skin change.
    /// </summary>
    public static class CharacterEditorIcons
    {
        // '.' = transparent, '#' = outline (skin dependent), other letters = the fills below
        static readonly Dictionary<char, Color32> Fills = new Dictionary<char, Color32>
        {
            ['k'] = new Color32(40, 34, 40, 255),    // pupils, pips, face lines
            ['w'] = new Color32(248, 248, 244, 255), // white
            ['c'] = new Color32(232, 208, 160, 255), // palette wood
            ['r'] = new Color32(222, 72, 72, 255),   // red
            ['y'] = new Color32(244, 192, 64, 255),  // yellow / gold
            ['b'] = new Color32(72, 132, 222, 255),  // blue
            ['g'] = new Color32(88, 184, 96, 255),   // green
            ['p'] = new Color32(240, 140, 170, 255), // pink
            ['h'] = new Color32(150, 88, 64, 255),   // hair brown
            ['s'] = new Color32(240, 200, 168, 255), // skin
            ['t'] = new Color32(214, 84, 84, 255),   // top
            ['j'] = new Color32(84, 116, 184, 255),  // jeans
            ['m'] = new Color32(112, 88, 144, 255),  // hat
            ['q'] = new Color32(168, 168, 168, 255), // grey (unlocked padlock)
            ['f'] = new Color32(250, 210, 80, 255),  // happy face
            ['a'] = new Color32(236, 104, 88, 255),  // angry face
        };

        static readonly string[] HatArt =
        {
            "................",
            "................",
            "................",
            ".....######.....",
            ".....#mmmm#.....",
            ".....#mmmm#.....",
            ".....#mmmm#.....",
            ".....#mmmm#.....",
            ".....#rrrr#.....",
            ".....#rrrr#.....",
            "..############..",
            "..#mmmmmmmmmm#..",
            "..############..",
            "................",
            "................",
            "................",
        };

        static readonly string[] HairArt =
        {
            "................",
            "....########....",
            "..##hhhhhhhh##..",
            ".#hhhhhhhhhhhh#.",
            ".#hhhhhhhhhhhh#.",
            ".#hh#ssssss#hh#.",
            ".#h#ssssssss#h#.",
            ".#h#skssssks#h#.",
            ".#h#ssssssss#h#.",
            ".#h#ssssssss#h#.",
            ".#hh#ssssss#hh#.",
            ".#hhh######hhh#.",
            ".#hhh#....#hhh#.",
            "..###......###..",
            "................",
            "................",
        };

        static readonly string[] EyesArt =
        {
            "................",
            "................",
            "................",
            "................",
            "..####....####..",
            ".#wwww#..#wwww#.",
            "#wwbbww##wwbbww#",
            "#wbkkbw##wbkkbw#",
            "#wbkkbw##wbkkbw#",
            "#wwbbww##wwbbww#",
            ".#wwww#..#wwww#.",
            "..####....####..",
            "................",
            "................",
            "................",
            "................",
        };

        static readonly string[] TopArt =
        {
            "................",
            "................",
            "....##....##....",
            "..##tt####tt##..",
            ".#tttttttttttt#.",
            "#tttttttttttttt#",
            "#tt##tttttt##tt#",
            ".##.#tttttt#.##.",
            "....#tttttt#....",
            "....#tttttt#....",
            "....#tttttt#....",
            "....#tttttt#....",
            "....########....",
            "................",
            "................",
            "................",
        };

        static readonly string[] PantsArt =
        {
            "................",
            "................",
            "...##########...",
            "...#yyyyyyyy#...",
            "...##########...",
            "...#jjjjjjjj#...",
            "...#jjjjjjjj#...",
            "...#jjj##jjj#...",
            "...#jjj##jjj#...",
            "...#jjj##jjj#...",
            "...#jjj##jjj#...",
            "...#jjj##jjj#...",
            "...#jjj##jjj#...",
            "...####..####...",
            "................",
            "................",
        };

        static readonly string[] DiceArt =
        {
            "................",
            "................",
            "..############..",
            ".#wwwwwwwwwwww#.",
            ".#wkkwwwwwwkkw#.",
            ".#wkkwwwwwwkkw#.",
            ".#wwwwwwwwwwww#.",
            ".#wwwwwkkwwwww#.",
            ".#wwwwwkkwwwww#.",
            ".#wwwwwwwwwwww#.",
            ".#wkkwwwwwwkkw#.",
            ".#wkkwwwwwwkkw#.",
            ".#wwwwwwwwwwww#.",
            "..############..",
            "................",
            "................",
        };

        static readonly string[] PaletteArt =
        {
            "................",
            "................",
            ".....######.....",
            "...##ccccccc#...",
            "..#ccrrccyycc#..",
            ".#cccrrccyyccc#.",
            ".#cccccccccccc#.",
            ".#cbbcccc##ccc#.",
            ".#cbbccc#..#cc#.",
            ".#cccccc#..#c#..",
            ".#ccggccc##c#...",
            "..#cggcccccc#...",
            "...##cccccc#....",
            ".....######.....",
            "................",
            "................",
        };

        static readonly string[] LockedArt =
        {
            "................",
            "................",
            "......####......",
            ".....##..##.....",
            ".....#....#.....",
            ".....#....#.....",
            ".....#....#.....",
            "...##########...",
            "...#yyyyyyyy#...",
            "...#yyyyyyyy#...",
            "...#yyy##yyy#...",
            "...#yyy##yyy#...",
            "...#yyyyyyyy#...",
            "...#yyyyyyyy#...",
            "...##########...",
            "................",
        };

        static readonly string[] UnlockedArt =
        {
            "................",
            "......####......",
            ".....##..##.....",
            ".....#....#.....",
            ".....#....#.....",
            ".....#..........",
            ".....#..........",
            "...##########...",
            "...#qqqqqqqq#...",
            "...#qqqqqqqq#...",
            "...#qqq##qqq#...",
            "...#qqq##qqq#...",
            "...#qqqqqqqq#...",
            "...#qqqqqqqq#...",
            "...##########...",
            "................",
        };

        static readonly string[] ArrowLeftArt =
        {
            "................",
            "................",
            "..........#.....",
            ".........##.....",
            "........###.....",
            ".......####.....",
            "......#####.....",
            ".....######.....",
            ".....######.....",
            "......#####.....",
            ".......####.....",
            "........###.....",
            ".........##.....",
            "..........#.....",
            "................",
            "................",
        };

        // rotated once here, not on every access of the icon
        static readonly string[] PlayArt = Rotate(ArrowLeftArt, 2);
        static readonly string[] ArrowUpArt = Rotate(ArrowLeftArt, 1);
        static readonly string[] ArrowDownArt = Rotate(ArrowLeftArt, 3);

        static readonly string[] PauseArt =
        {
            "................",
            "................",
            "................",
            "....###..###....",
            "....###..###....",
            "....###..###....",
            "....###..###....",
            "....###..###....",
            "....###..###....",
            "....###..###....",
            "....###..###....",
            "....###..###....",
            "....###..###....",
            "................",
            "................",
            "................",
        };

        static readonly string[] HappyArt =
        {
            "................",
            ".....######.....",
            "...##ffffff##...",
            "..#ffffffffff#..",
            ".#ffffffffffff#.",
            ".#ffkffffffkff#.",
            ".#fkfkffffkfkf#.",
            ".#ffffffffffff#.",
            ".#fppffffffppf#.",
            ".#ffkffffffkff#.",
            ".#fffkkkkkkfff#.",
            "..#ffffffffff#..",
            "...##ffffff##...",
            ".....######.....",
            "................",
            "................",
        };

        static readonly string[] AngryArt =
        {
            "................",
            ".....######.....",
            "...##aaaaaa##...",
            "..#aaaaaaaaaa#..",
            ".#aaaaaaaaaaaa#.",
            ".#akaaaaaaaaka#.",
            ".#aakkaaaakkaa#.",
            ".#aakaaaaaakaa#.",
            ".#aaaaaaaaaaaa#.",
            ".#aaaakkkkaaaa#.",
            ".#aaakaaaakaaa#.",
            "..#aaaaaaaaaa#..",
            "...##aaaaaa##...",
            ".....######.....",
            "................",
            "................",
        };

        static readonly string[] CheckArt =
        {
            "................",
            "................",
            "................",
            "............##..",
            "...........#gg#.",
            "..........#gg#..",
            ".##......#gg#...",
            "#gg#....#gg#....",
            ".#gg#..#gg#.....",
            "..#gg##gg#......",
            "...#gggg#.......",
            "....#gg#........",
            ".....##.........",
            "................",
            "................",
            "................",
        };

        static readonly string[] WarningArt =
        {
            ".......##.......",
            "......#yy#......",
            "......#yy#......",
            ".....#yyyy#.....",
            ".....#ykky#.....",
            "....#yykkyy#....",
            "....#yykkyy#....",
            "...#yyykkyyy#...",
            "...#yyykkyyy#...",
            "..#yyyyyyyyyy#..",
            "..#yyyykkyyyy#..",
            ".#yyyyykkyyyyy#.",
            ".#yyyyyyyyyyyy#.",
            "################",
            "................",
            "................",
        };

        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        /// <summary>Mutable static state in one readonly holder: survives "Enter Play Mode Options" safely (editor-only caches).</summary>
        sealed class StaticState { public bool cachedForProSkin; }

        static readonly StaticState State = new StaticState();

        public static Texture2D Hat => Get(nameof(Hat), HatArt);
        public static Texture2D Hair => Get(nameof(Hair), HairArt);
        public static Texture2D Eyes => Get(nameof(Eyes), EyesArt);
        public static Texture2D Top => Get(nameof(Top), TopArt);
        public static Texture2D Pants => Get(nameof(Pants), PantsArt);
        public static Texture2D Dice => Get(nameof(Dice), DiceArt);
        public static Texture2D Palette => Get(nameof(Palette), PaletteArt);
        public static Texture2D Locked => Get(nameof(Locked), LockedArt);
        public static Texture2D Unlocked => Get(nameof(Unlocked), UnlockedArt);
        public static Texture2D ArrowLeft => Get(nameof(ArrowLeft), ArrowLeftArt);
        public static Texture2D ArrowRight => Get(nameof(ArrowRight), PlayArt);
        public static Texture2D ArrowUp => Get(nameof(ArrowUp), ArrowUpArt);
        public static Texture2D ArrowDown => Get(nameof(ArrowDown), ArrowDownArt);
        public static Texture2D Play => Get(nameof(Play), PlayArt);
        public static Texture2D Pause => Get(nameof(Pause), PauseArt);
        public static Texture2D Happy => Get(nameof(Happy), HappyArt);
        public static Texture2D Angry => Get(nameof(Angry), AngryArt);
        public static Texture2D Check => Get(nameof(Check), CheckArt);
        public static Texture2D Warning => Get(nameof(Warning), WarningArt);

        /// <summary>The icon of a part slot (null for slots without one).</summary>
        public static Texture2D ForSlot(PartSlot slot) => slot switch
        {
            PartSlot.Hat => Hat,
            PartSlot.Hair => Hair,
            PartSlot.Eyes => Eyes,
            PartSlot.Top => Top,
            PartSlot.Pants => Pants,
            _ => null,
        };

        public static Texture2D Lock(bool locked) => locked ? Locked : Unlocked;

        static Texture2D Get(string key, string[] art)
        {
            if (State.cachedForProSkin != EditorGUIUtility.isProSkin)
            {
                foreach (Texture2D t in Cache.Values) if (t != null) Object.DestroyImmediate(t);
                Cache.Clear();
                State.cachedForProSkin = EditorGUIUtility.isProSkin;
            }
            if (Cache.TryGetValue(key, out Texture2D tex) && tex != null) return tex;
            tex = Draw(art, key);
            Cache[key] = tex;
            return tex;
        }

        static Texture2D Draw(string[] art, string name)
        {
            const int size = 16;
            Color32 outline = CharacterEditorTheme.IconOutline;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                string row = y < art.Length ? art[y] : "";
                for (int x = 0; x < size; x++)
                {
                    char c = x < row.Length ? row[x] : '.';
                    Color32 col = c == '#' ? outline : Fills.TryGetValue(c, out Color32 f) ? f : default;
                    px[(size - 1 - y) * size + x] = col; // art rows go top-down, textures bottom-up
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Character Icon " + name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>The art turned clockwise by quarter turns (1 = 90°).</summary>
        static string[] Rotate(string[] art, int quarterTurns)
        {
            const int size = 16;
            string[] result = art;
            for (int q = 0; q < (quarterTurns % 4 + 4) % 4; q++)
            {
                var rows = new char[size][];
                for (int y = 0; y < size; y++)
                {
                    rows[y] = new char[size];
                    for (int x = 0; x < size; x++)
                    {
                        // clockwise: new (x, y) = old (y, size - 1 - x)
                        string src = result[size - 1 - x];
                        rows[y][x] = y < src.Length ? src[y] : '.';
                    }
                }
                result = new string[size];
                for (int y = 0; y < size; y++) result[y] = new string(rows[y]);
            }
            return result;
        }
    }

    /// <summary>Colours of the character tools for the dark (Pro) and the light editor skin.</summary>
    public static class CharacterEditorTheme
    {
        static bool Dark => EditorGUIUtility.isProSkin;

        public static Color32 IconOutline => Dark ? new Color32(214, 214, 214, 255) : new Color32(48, 48, 52, 255);

        /// <summary>Tint of the main Generate button (GUI.backgroundColor).</summary>
        public static Color GenerateButton => Dark ? new Color(0.45f, 0.95f, 0.45f) : new Color(0.62f, 1f, 0.62f);

        /// <summary>Background behind character thumbnails.</summary>
        public static Color ThumbBackground => Dark ? new Color(0.36f, 0.5f, 0.34f) : new Color(0.66f, 0.8f, 0.62f);

        public static Color HoverOverlay => Dark ? new Color(1f, 1f, 1f, 0.12f) : new Color(0f, 0f, 0f, 0.08f);
        public static Color HoverFrame => Dark ? new Color(1f, 1f, 1f, 0.6f) : new Color(0f, 0f, 0f, 0.45f);
        public static Color SelectedFrame => Dark ? new Color(1f, 0.82f, 0.3f) : new Color(0.9f, 0.55f, 0f);
        public static Color IncompatibleFrame => Dark ? new Color(1f, 0.33f, 0.33f) : new Color(0.85f, 0.08f, 0.08f);
        public static Color IncompatibleOverlay => Dark ? new Color(0.6f, 0f, 0f, 0.28f) : new Color(1f, 0.2f, 0.2f, 0.22f);
        public static Color IncompatibleText => Dark ? new Color(1f, 0.5f, 0.5f) : new Color(0.75f, 0.05f, 0.05f);
    }
}
