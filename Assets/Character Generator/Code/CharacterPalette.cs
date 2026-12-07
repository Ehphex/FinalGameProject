using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// The palette of a character for the "Character Generator/Character Palette" shader: 16 regions x 6 tones,
    /// shaded on the CPU with <see cref="CharacterShading"/> (the same maths as the original art), passed per renderer
    /// through a MaterialPropertyBlock. Building it costs ~100 colour operations, so changing a colour is instant;
    /// <see cref="Cache"/> skips even that while the look did not change.
    /// </summary>
    public static class CharacterPalette
    {
        /// <summary>
        /// Regions the palette holds (CharacterRegion values 0..Regions-1). Must match CharacterPalette.shader
        /// (<c>_Palette[Regions * Tones]</c> and <c>region &lt; Regions</c>); CharacterSchema checks the enums against it.
        /// </summary>
        public const int Regions = 16;
        public const int Tones = CharacterMaskFormat.ToneCount;
        public const int Size = Regions * Tones;

        public const string ShaderName = "Character Generator/Character Palette";
        public static readonly int PaletteId = Shader.PropertyToID("_Palette");
        public static readonly int BehindModeId = Shader.PropertyToID("_BehindMode");

        /// <summary>Fills <paramref name="palette"/> (length <see cref="Size"/>) with the shaded colours of a look.</summary>
        public static void Build(CharacterLook look, Vector4[] palette)
        {
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (int i = 0; i < palette.Length; i++) palette[i] = Vector4.zero;

            void Put(CharacterRegion region, int tone, Color32 c)
            {
                if ((int)region >= Regions) return; // reported by CharacterSchema; never write past the palette
                Color col = c;
                if (linear) col = col.linear;
                palette[(int)region * Tones + tone] = new Vector4(col.r, col.g, col.b, 1f);
            }

            for (int t = 0; t < Tones; t++)
            {
                Put(CharacterRegion.Outline, t, CharacterShading.Black);
                Put(CharacterRegion.White, t, CharacterShading.White);
                Put(CharacterRegion.FlashRed, t, CharacterShading.FlashRed);
                Put(CharacterRegion.FlashWhite, t, CharacterShading.White);
            }
            if (look == null) return;
            foreach (CharacterRegion region in CharacterSchema.ColorRegions)
            {
                Color32 baseColor = look.GetColor(region);
                for (int t = 0; t < Tones; t++)
                    Put(region, t, CharacterShading.Shade(baseColor, region, (CharacterTone)t));
            }
        }

        /// <summary>A palette that is rebuilt only when the look (or the colour space) changed.</summary>
        public sealed class Cache
        {
            public readonly Vector4[] Palette = new Vector4[Size];
            CharacterLook _look;
            int _revision = int.MinValue;
            ColorSpace _space;
            bool _built;

            /// <summary>True if the look changed since the last <see cref="Update"/>.</summary>
            public bool IsStale(CharacterLook look) =>
                !_built || look != _look || (look != null && look.Revision != _revision) ||
                QualitySettings.activeColorSpace != _space;

            /// <summary>Rebuilds the palette if needed. Returns true if it was rebuilt.</summary>
            public bool Update(CharacterLook look)
            {
                if (!IsStale(look)) return false;
                Build(look, Palette);
                _look = look;
                _revision = look != null ? look.Revision : 0;
                _space = QualitySettings.activeColorSpace;
                _built = true;
                return true;
            }

            public void Invalidate() => _built = false;
        }

        /// <summary>Mutable static state, kept in one readonly holder and cleared on every Play Mode start.</summary>
        sealed class StaticState { public Material sharedMaterial; }

        static readonly StaticState State = new StaticState();

        /// <summary>Works with "Enter Play Mode Options" (no domain reload): never reuse a material from the last session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStaticState() => State.sharedMaterial = null;

        /// <summary>The shared palette material: the project asset if the library has one, a runtime instance otherwise.</summary>
        public static Material SharedMaterial(CharacterLibrary library)
        {
            if (library != null && library.paletteMaterial != null) return library.paletteMaterial;
            if (State.sharedMaterial != null) return State.sharedMaterial;
            Shader shader = Shader.Find(ShaderName);
            if (shader != null) State.sharedMaterial = new Material(shader) { name = "Character Palette (runtime)" };
            return State.sharedMaterial;
        }
    }
}
