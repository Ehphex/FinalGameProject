using System.Collections.Generic;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// CPU painter for single frames: editor thumbnails, the Project window icon and UI portraits (the game itself draws
    /// the characters with the palette shader, see CharacterView). Reads the sheets: base mask with the look's colours,
    /// then the parts on top (tops, pants, eyes, hairstyle, hat), exactly like the shader layers do.
    /// <para>The sheets are NOT imported with Read/Write (that would keep a second, CPU copy of every sheet in the build).
    /// The pixels are read on demand instead: in the editor straight from the source PNG, in a build once through the GPU
    /// (blit + ReadPixels). Call <see cref="ClearCache"/> after making portraits to free the cached pixels.</para>
    /// </summary>
    public static class CharacterBaker
    {
        const int Tones = CharacterMaskFormat.ToneCount;

        /// <summary>Pixels of a sheet + its width (the source size, which may differ from an imported, resized texture).</summary>
        public readonly struct SheetPixels
        {
            public readonly Color32[] Pixels;
            public readonly int Width;
            public SheetPixels(Color32[] pixels, int width) { Pixels = pixels; Width = width; }
            public int Height => Width > 0 && Pixels != null ? Pixels.Length / Width : 0;
            public bool IsValid => Pixels != null && Width > 0;
        }

        static readonly Dictionary<Texture2D, SheetPixels> PixelCache = new Dictionary<Texture2D, SheetPixels>();

        /// <summary>Forget cached pixels (call after the source sheets changed, or after making portraits at runtime).</summary>
        public static void ClearCache() => PixelCache.Clear();

        /// <summary>The pixels of a sheet (cached). Works for textures without Read/Write.</summary>
        public static SheetPixels GetPixels(Texture2D tex)
        {
            if (tex == null) return default;
            if (PixelCache.TryGetValue(tex, out SheetPixels px) && px.IsValid) return px;
            px = Read(tex);
            if (px.IsValid) PixelCache[tex] = px;
            else Debug.LogError($"[Character] Can't read the pixels of '{tex.name}'.", tex);
            return px;
        }

        static SheetPixels Read(Texture2D tex)
        {
#if UNITY_EDITOR
            // the source PNG: exact bytes, no Read/Write needed, no GPU round trip
            string path = UnityEditor.AssetDatabase.GetAssetPath(tex);
            if (!string.IsNullOrEmpty(path) && path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase) &&
                System.IO.File.Exists(path))
            {
                var tmp = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.HideAndDontSave };
                try
                {
                    if (tmp.LoadImage(System.IO.File.ReadAllBytes(path), false))
                        return new SheetPixels(tmp.GetPixels32(), tmp.width);
                }
                finally
                {
                    Object.DestroyImmediate(tmp);
                }
            }
#endif
            if (tex.isReadable) return new SheetPixels(tex.GetPixels32(), tex.width);
            return ReadBack(tex);
        }

        /// <summary>
        /// Copies a non-readable texture through the GPU. The masks are linear and point-sampled at their own size, so the
        /// bytes survive unchanged; the colour sheet goes through an sRGB target (sRGB -> linear -> sRGB, exact for 8 bit).
        /// </summary>
        static SheetPixels ReadBack(Texture2D tex)
        {
            bool linear = !tex.isDataSRGB;
            RenderTexture rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32,
                linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            Texture2D copy = null;
            try
            {
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false, linear);
                copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0, false);
                copy.Apply(false);
                return new SheetPixels(copy.GetPixels32(), tex.width);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                if (copy != null)
                {
                    if (Application.isPlaying) Object.Destroy(copy);
                    else Object.DestroyImmediate(copy);
                }
            }
        }

        /// <summary>
        /// Checks the codes of a mask sheet against what the palette shader can draw: regions 0..<see cref="CharacterPalette.Regions"/>-1
        /// or <see cref="CharacterRegion.Fixed"/>, tones below <see cref="CharacterMaskFormat.ToneCount"/>.
        /// Returns a description of the problems, null if the mask is fine.
        /// </summary>
        public static string ValidateMask(SheetPixels sheet)
        {
            if (!sheet.IsValid) return null;
            int badRegion = 0, badTone = 0;
            var regions = new SortedSet<int>();
            foreach (Color32 c in sheet.Pixels)
            {
                if (c.a == 0) continue;
                if (!CharacterMaskFormat.IsDrawableRegion(c.r)) { badRegion++; regions.Add(c.r); }
                else if (c.r != (byte)CharacterRegion.Fixed && c.g >= Tones) badTone++;
            }
            if (badRegion == 0 && badTone == 0) return null;
            var parts = new List<string>();
            if (badRegion > 0)
                parts.Add($"{badRegion} pixel(s) use region code(s) {string.Join(", ", regions)} - the palette holds only " +
                          $"0..{CharacterPalette.Regions - 1} (+ {(int)CharacterRegion.Fixed} = fixed colour); they are not drawn");
            if (badTone > 0)
                parts.Add($"{badTone} pixel(s) use a tone >= {Tones} (drawn with the last tone)");
            return string.Join("; ", parts) + ".";
        }

        /// <summary>
        /// Paints cells of one library, prepared once: the sheets are looked up a single time and the colour table (LUT) is
        /// only rebuilt when the colours of the look change. Use one instance to bake many variants (the part picker).
        /// </summary>
        public sealed class CellBaker
        {
            readonly Color32[] _colors, _mask;
            readonly Color32[] _baseHair; // the original hair over the bald body (null if the library has no hair sheet)
            readonly int _width, _height;
            readonly Color32[] _lut = new Color32[256 * Tones]; // any byte in the mask is a valid index
            readonly Color32[] _lutColors = new Color32[CharacterSchema.ColorCount];
            readonly List<Color32[]> _parts = new List<Color32[]>();
            readonly List<int> _partLift = new List<int>(); // rows a part is drawn higher (the hat on voluminous hair)
            bool _lutBuilt;

            public bool IsValid => _mask != null;

            public CellBaker(CharacterLibrary library)
            {
                if (library == null) return;
                SheetPixels colors = GetPixels(library.colorSheet);
                SheetPixels mask = GetPixels(library.maskSheet);
                if (!colors.IsValid || !mask.IsValid || colors.Pixels.Length != mask.Pixels.Length) return;
                _colors = colors.Pixels;
                _mask = mask.Pixels;
                _width = mask.Width;
                _height = mask.Height;
                SheetPixels hair = GetPixels(library.hairSheet);
                if (hair.IsValid && hair.Pixels.Length == _mask.Length) _baseHair = hair.Pixels;

                for (int t = 0; t < Tones; t++)
                {
                    _lut[(int)CharacterRegion.Outline * Tones + t] = CharacterShading.Black;
                    _lut[(int)CharacterRegion.White * Tones + t] = CharacterShading.White;
                    _lut[(int)CharacterRegion.FlashRed * Tones + t] = CharacterShading.FlashRed;
                    _lut[(int)CharacterRegion.FlashWhite * Tones + t] = CharacterShading.White;
                }
            }

            /// <summary>One frame (CellWidth x CellHeight pixels, bottom row first); null if the library can't be read.</summary>
            public Color32[] Bake(CharacterLook look, CharacterAnim anim, CharacterDirection dir, int frame, Color32[] into = null)
            {
                if (!IsValid || look == null) return null;
                UpdateLut(look);

                _parts.Clear();
                _partLift.Clear();
                int hatLift = look.HatLift;
                foreach (PartSlot slot in look.DrawOrder)
                {
                    if (slot == PartSlot.Hair && look.HairCoveredByHat) continue; // a closed helmet: no hair at all
                    CharacterPart part = look.GetVisiblePart(slot);
                    if (part == null && slot == PartSlot.Hair && _baseHair != null)
                    {
                        _parts.Add(_baseHair); // the body is bald: no hairstyle = the original hair
                        _partLift.Add(0);
                        continue;
                    }
                    if (part == null || part.mask == null) continue;
                    SheetPixels pm = GetPixels(part.mask);
                    if (!pm.IsValid || pm.Pixels.Length != _mask.Length) continue;
                    _parts.Add(pm.Pixels);
                    _partLift.Add(slot == PartSlot.Hat ? hatLift : 0);
                }

                RectInt r = CharacterSheet.CellRect(anim, dir, frame, _height);
                Color32[] cell = into != null && into.Length == r.width * r.height ? into : new Color32[r.width * r.height];
                for (int y = 0; y < r.height; y++)
                for (int x = 0; x < r.width; x++)
                    cell[y * r.width + x] = PixelAt(r, x, y);
                return cell;
            }

            /// <summary>The shades of every region / tone - rebuilt only for colours that changed since the last bake.</summary>
            void UpdateLut(CharacterLook look)
            {
                CharacterRegion[] regions = CharacterSchema.ColorRegions;
                for (int i = 0; i < regions.Length; i++)
                {
                    Color32 c = look.GetColor(regions[i]);
                    if (_lutBuilt && Same(c, _lutColors[i])) continue;
                    _lutColors[i] = c;
                    if ((int)regions[i] >= CharacterPalette.Regions) continue;
                    for (int t = 0; t < Tones; t++)
                        _lut[(int)regions[i] * Tones + t] = CharacterShading.Shade(c, regions[i], (CharacterTone)t);
                }
                _lutBuilt = true;
            }

            static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;

            /// <summary>The pixel (x, y) of a cell (bottom row first); a lifted part is read that many rows lower.</summary>
            Color32 PixelAt(RectInt cell, int x, int y)
            {
                int i = (cell.y + y) * _width + cell.x + x;
                Color32 result = default;
                Color32 m = _mask[i];
                if (m.a != 0) result = Resolve(m, _colors[i]);
                for (int p = 0; p < _parts.Count; p++)
                {
                    int lift = _partLift[p];
                    // nothing of this part reaches that row (it would come from the next frame up or down the sheet)
                    if (y - lift < 0 || y - lift >= cell.height) continue;
                    int j = i - lift * _width;
                    Color32 pm = _parts[p][j];
                    if (pm.a == 0) continue;
                    if ((pm.b & CharacterMaskFormat.BehindFlag) != 0 && result.a != 0) continue;
                    result = Resolve(pm, _colors[j]);
                }
                return result;
            }

            Color32 Resolve(Color32 m, Color32 original)
            {
                if (m.r == (byte)CharacterRegion.Fixed) return original;
                if (m.r >= CharacterPalette.Regions) return default; // the shader does not draw it either
                return _lut[m.r * Tones + Mathf.Min(m.g, (byte)(Tones - 1))];
            }
        }

        /// <summary>
        /// Only one frame (CellWidth x CellHeight pixels, bottom row first) - fast, for thumbnails / previews.
        /// To bake many looks of the same library, keep one <see cref="CellBaker"/> instead.
        /// </summary>
        public static Color32[] BakeCell(CharacterLook look, CharacterLibrary library, CharacterAnim anim,
            CharacterDirection dir, int frame)
        {
            if (look == null || library == null) return null;
            return new CellBaker(library).Bake(look, anim, dir, frame);
        }

        /// <summary>One frame as a new point-filtered texture (CellWidth x CellHeight) - editor thumbnails, UI portraits.</summary>
        public static Texture2D BakeCellTexture(CharacterLook look, CharacterLibrary library, CharacterAnim anim,
            CharacterDirection dir, int frame, Texture2D reuse = null)
        {
            Color32[] px = BakeCell(look, library, anim, dir, frame);
            if (px == null) return reuse;
            Texture2D tex = reuse != null && reuse.width == CharacterSheet.CellWidth && reuse.height == CharacterSheet.CellHeight
                ? reuse
                : NewCellTexture();
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>An empty point-filtered CellWidth x CellHeight texture (not saved with the scene).</summary>
        public static Texture2D NewCellTexture() =>
            new Texture2D(CharacterSheet.CellWidth, CharacterSheet.CellHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };

        /// <summary>The front idle frame as a sprite (pivot at the feet) for UI. Creates a new texture.</summary>
        public static Sprite CreatePortrait(CharacterData data)
        {
            if (data == null) return null;
            Texture2D tex = BakeCellTexture(data.look, data.library, CharacterAnim.Idle, CharacterDirection.Down, 0);
            if (tex == null) return null;
            tex.name = data.characterName + " Portrait";
            var pivot = new Vector2(0.5f, CharacterSheet.GroundY / (float)CharacterSheet.CellHeight);
            Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, CharacterSheet.PixelsPerUnit, 0,
                SpriteMeshType.FullRect);
            s.name = tex.name;
            return s;
        }
    }
}
